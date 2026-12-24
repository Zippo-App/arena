using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Arena.Core;
using Arena.Data;
using Arena.Lobby;
using Arena.Settings;
using Arena.UI;
using UnityEngine;

namespace Arena.App
{
    /// <summary>
    /// The only place that knows every module. It creates them, connects them through the
    /// event bus and runs the match loading.
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        /// <summary>Part of the loading bar taken by the arena; the rest is models and effects.</summary>
        private const float SceneShare = 0.7f;
        private const string SettingsFile = "settings.json";

        [SerializeField] private GameCatalog catalog;
        [SerializeField] private UiAssets uiAssets;
        [Tooltip("Usato per i personaggi che non hanno ancora un modello.")]
        [SerializeField] private GameObject placeholderModel;

        private EventBus _events;
        private ILobbyService _lobby;
        private GameSettingsService _settings;
        private DisplaySettings _display;
        private AudioSettingsApplier _audio;
        private UiRoot _ui;
        private ArenaSceneLoader _arena;
        private MatchAssets _assets;
        private MatchSpawner _spawner;
        private IDisposable _lobbySubscription;
        private LobbyPhase _phase = LobbyPhase.Gathering;
        private int _loadNumber;

        private void Awake()
        {
            _events = new EventBus();
            _display = new DisplaySettings();
            _settings = new GameSettingsService(
                catalog.Settings, _display,
                new FileSettingsStorage(Path.Combine(Application.persistentDataPath, SettingsFile)), _events);
            _display.Start(_settings, _events);
            _audio = new AudioSettingsApplier(_settings, _events);
            _lobby = new LocalLobbyService(catalog, _events, "Giocatore 1", new System.Random());
            _arena = new ArenaSceneLoader();
            _assets = new MatchAssets(placeholderModel);
            _spawner = new MatchSpawner(catalog, _assets);
            _ui = new UiRoot(uiAssets, catalog, _lobby, _settings, _events);
            _lobbySubscription = _events.Subscribe<LobbyChanged>(OnLobbyChanged);
        }

        private void Start()
        {
            ArenaData backdrop = catalog.Arenas.First(arena => arena.Purpose == ArenaPurpose.Match);
            StartCoroutine(_arena.Load(backdrop.SceneName, _ => { }));
        }

        private void Update() => _lobby.Tick(Time.unscaledDeltaTime);

        private void OnDestroy()
        {
            _lobbySubscription?.Dispose();
            _ui?.Dispose();
            _display?.Dispose();
            _audio?.Dispose();
            // Covers closing the game from the settings screen.
            _settings?.Save();
        }

        private void OnLobbyChanged(LobbyChanged change)
        {
            LobbyPhase phase = change.Snapshot?.Phase ?? LobbyPhase.Gathering;
            if (phase == _phase) return;
            _phase = phase;

            if (phase == LobbyPhase.Loading)
            {
                StartCoroutine(LoadMatch(change.Snapshot));
            }
            else if (phase == LobbyPhase.InMatch)
            {
                IReadOnlyList<MatchPlayer> players = _spawner.Spawn(change.Snapshot, _arena.Current);
                _events.Publish(new MatchStarted(players));
            }
            else
            {
                _spawner.Clear();
                _assets.Release();
            }
        }

        private IEnumerator LoadMatch(LobbySnapshot snapshot)
        {
            catalog.TryGetArena(snapshot.ArenaId, out ArenaData arena);
            catalog.TryGetMode(snapshot.ModeId, out ModeData mode);
            // A load that was abandoned keeps running until its scene is ready: it must not report for the next one.
            int loadNumber = ++_loadNumber;
            bool IsCurrent() => _phase == LobbyPhase.Loading && loadNumber == _loadNumber;
            float startTime = Time.unscaledTime;
            float loaded = 0f;

            void Report()
            {
                float revealed = mode.LoadingRevealSeconds > 0f
                    ? (Time.unscaledTime - startTime) / mode.LoadingRevealSeconds
                    : 1f;
                if (IsCurrent()) _lobby.ReportLoadProgress(Mathf.Min(loaded, revealed));
            }

            yield return _arena.Load(arena.SceneName, progress =>
            {
                loaded = progress * SceneShare;
                Report();
            });
            if (!IsCurrent()) yield break;
            if (!_arena.Current.IsValid())
            {
                _lobby.Leave();
                yield break;
            }

            List<CharacterData> characters = snapshot.Players.Select(player =>
            {
                catalog.TryGetCharacter(player.CharacterId, out CharacterData character);
                return character;
            }).ToList();
            yield return _assets.Load(characters, progress =>
            {
                loaded = SceneShare + progress * (1f - SceneShare);
                Report();
            });

            loaded = 1f;
            while (IsCurrent())
            {
                Report();
                yield return null;
            }
        }
    }
}
