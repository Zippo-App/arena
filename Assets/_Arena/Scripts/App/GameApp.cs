using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using Arena.Lobby;
using Arena.Online;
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
        [SerializeField] private GameplayAssets gameplayAssets;
        [SerializeField] private OrbitCamera menuCamera;

        private EventBus _events;
        private LobbyService _lobby;
        private GameSettingsService _settings;
        private DisplaySettings _display;
        private AudioSettingsApplier _audio;
        private UiRoot _ui;
        private ArenaSceneLoader _arena;
        private MatchAssets _assets;
        private MatchSpawner _spawner;
        private MatchRunner _match;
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
            _lobby = new LobbyService(catalog, _events, new RelayConnector(), new System.Random());
            _arena = new ArenaSceneLoader();
            _assets = new MatchAssets(gameplayAssets);
            _spawner = new MatchSpawner(catalog, gameplayAssets, _assets);
            var training = new TrainingSession(
                catalog.Training, _arena, _assets, _spawner, _events, StartCoroutine, BeginTraining, EndTraining);
            _ui = new UiRoot(uiAssets, catalog, _lobby, training, _settings, _events, Quit);
            _lobbySubscription = _events.Subscribe<LobbyChanged>(OnLobbyChanged);
        }

        private void Start() => ShowBackdrop();

        /// <summary>The menus are drawn over an arena.</summary>
        private void ShowBackdrop()
        {
            ArenaData backdrop = catalog.Arenas.First(arena => arena.Purpose == ArenaPurpose.Match);
            StartCoroutine(_arena.Load(backdrop.SceneName, _ => { }));
        }

        private void Update()
        {
            _lobby.Tick(Time.unscaledDeltaTime);
            _ui.Tick();
        }

        private void OnDestroy()
        {
            _lobbySubscription?.Dispose();
            _ui?.Dispose();
            _lobby?.Dispose();
            _display?.Dispose();
            _audio?.Dispose();
            // Covers closing the game from the settings screen.
            _settings?.Save();
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        private void OnLobbyChanged(LobbyChanged change)
        {
            LobbyPhase phase = change.Snapshot?.Phase ?? LobbyPhase.Gathering;
            if (phase == _phase)
            {
                if (_match != null) _match.KeepOnly(change.Snapshot.Players.Select(player => player.PlayerId).ToList());
                return;
            }
            _phase = phase;

            if (phase == LobbyPhase.Loading)
            {
                StartCoroutine(LoadMatch(change.Snapshot));
            }
            else if (phase == LobbyPhase.InMatch)
            {
                BeginMatch(change.Snapshot);
            }
            else
            {
                EndMatch();
            }
        }

        private void BeginMatch(LobbySnapshot snapshot)
        {
            catalog.TryGetArena(snapshot.ArenaId, out ArenaData arena);
            MatchSetup setup = PrepareMatch(arena, _spawner.Spawn(snapshot, _arena.Current));
            _match = MatchRunner.Begin(setup, snapshot.LocalPlayer.IsHost);
        }

        private void BeginTraining(ArenaData arena, IReadOnlyList<SpawnedPlayer> players) =>
            _match = MatchRunner.Begin<TrainingMatch>(PrepareMatch(arena, players));

        private void EndTraining()
        {
            EndMatch();
            ShowBackdrop();
        }

        private MatchSetup PrepareMatch(ArenaData arena, IReadOnlyList<SpawnedPlayer> players)
        {
            menuCamera.enabled = false;
            return new MatchSetup
            {
                Catalog = catalog,
                Assets = gameplayAssets,
                Arena = arena,
                Players = players,
                CreateEffect = _assets.Take,
                CreateModel = _spawner.CreateModel,
                Camera = menuCamera.GetComponent<Camera>(),
                Settings = _settings,
                Events = _events,
                Channel = _lobby
            };
        }

        private void EndMatch()
        {
            if (_match != null) _match.End();
            _match = null;
            menuCamera.enabled = true;
            _spawner.Clear();
            _assets.Release();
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
