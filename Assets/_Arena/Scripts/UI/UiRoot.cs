using System;
using Arena.Core;
using Arena.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>Creates the interface and shows the screen that matches the current phase.</summary>
    public sealed class UiRoot : IDisposable
    {
        /// <summary>A little longer than the fade of the style sheet.</summary>
        private const long RosterFadeMilliseconds = 400;

        private readonly HomeScreen _home;
        private readonly RosterScreen _roster;
        private readonly SettingsScreen _settingsScreen;
        private readonly LobbyScreen _lobby;
        private readonly LoadingScreen _loading;
        private readonly MatchScreen _match;
        private readonly FriendsPanel _friends;
        private readonly OverlayScreen _overlay;
        private readonly ISettingsService _settings;
        private readonly IFriendsService _friendsService;
        private readonly ILobbyService _lobbyService;
        private readonly KeyCode _menuKey;
        private readonly Camera _camera;
        private readonly int _drawnLayers;
        private readonly PanelSettings _panel;
        private readonly GameObject _document;
        private readonly VisualElement _root;
        private readonly IDisposable[] _subscriptions;
        private UiScreen _visible;
        private UiScreen _openedSettings;
        private UiScreen _openedRoster;

        public UiRoot(
            UiAssets assets, GameCatalog catalog, ILobbyService lobby, ITrainingService training,
            ISettingsService settings, IFriendsService friends, IEventBus events, Camera camera, Action quitGame)
        {
            _menuKey = catalog.Controls.Menu;
            _camera = camera;
            _drawnLayers = camera.cullingMask;
            _settings = settings;
            _friendsService = friends;
            _lobbyService = lobby;
            _panel = ScriptableObject.CreateInstance<PanelSettings>();
            _panel.themeStyleSheet = assets.Theme;
            _panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panel.referenceResolution = assets.ReferenceResolution;
            // Never smaller than the reference, so layouts also fit on ultrawide and 16:10 monitors.
            _panel.screenMatchMode = PanelScreenMatchMode.Expand;

            // Inactive while it is set up: UIDocument creates its panel as soon as it is enabled.
            _document = new GameObject("UI");
            _document.SetActive(false);
            var document = _document.AddComponent<UIDocument>();
            document.panelSettings = _panel;
            _document.SetActive(true);

            VisualElement root = document.rootVisualElement;
            _root = root;
            root.styleSheets.Add(assets.Styles);
            _home = new HomeScreen(assets.Home, root, catalog, lobby, training, () => OpenRoster(), OpenFriends, OpenSettings, quitGame);
            _roster = new RosterScreen(assets.Roster, root, catalog, CloseRoster, TryInTraining);
            _settingsScreen = new SettingsScreen(assets.Settings, root, catalog.Settings, settings, CloseSettings);
            _lobby = new LobbyScreen(assets.Lobby, root, catalog, lobby, OpenFriends);
            _loading = new LoadingScreen(assets.Loading, root, catalog);
            _match = new MatchScreen(assets.Match, root, catalog, lobby, training, settings, events, camera, OpenSettings, OpenRoster);
            // The last ones are drawn over the others.
            _friends = new FriendsPanel(assets.Friends, root, friends, lobby);
            _overlay = new OverlayScreen(assets.Overlay, root, AnswerInvite);
            ShowStatistics();
            ListenToButtons(root, events);

            _subscriptions = new[]
            {
                events.Subscribe<LobbyChanged>(OnLobbyChanged),
                events.Subscribe<LobbyCommandRejected>(OnCommandRejected),
                events.Subscribe<SettingChanged>(OnSettingChanged),
                events.Subscribe<FriendsChanged>(_ => _friends.Refresh()),
                events.Subscribe<FriendsAnswered>(answered => _friends.ShowResult(answered.Result)),
                events.Subscribe<InviteChanged>(change => _overlay.ShowInvite(change.FriendName)),
                events.Subscribe<PcStatisticsMeasured>(_overlay.Refresh),
                events.Subscribe<MatchStarted>(OnMatchStarted),
                events.Subscribe<HitShown>(_match.OnHit),
                events.Subscribe<GestureShown>(_match.OnGesture),
                events.Subscribe<StructureAimed>(_match.OnStructureAimed),
                events.Subscribe<CountdownChanged>(_match.OnCountdown),
                events.Subscribe<LocalFighterChanged>(_match.OnLocalFighterChanged),
                events.Subscribe<ComboStarted>(_match.ComboCheck.OnStarted),
                events.Subscribe<FatigueRecovered>(_match.ComboCheck.OnRecovered),
                events.Subscribe<ComboCompleted>(_match.ComboCheck.OnCompleted),
                events.Subscribe<ComboMissed>(_match.ComboCheck.OnMissed),
                events.Subscribe<SignatureCancelUsed>(_match.ComboCheck.OnCancelled),
                events.Subscribe<TrainingEnded>(OnTrainingEnded),
                events.Subscribe<FatigueRecovered>(_match.OnFatigueRecovered),
                events.Subscribe<ComboCompleted>(_match.OnComboCompleted),
                events.Subscribe<ComboMissed>(_match.OnComboMissed),
                events.Subscribe<FighterEliminated>(_match.OnEliminated),
                events.Subscribe<RoundTimeChanged>(_match.OnRoundTime),
                events.Subscribe<RoundEnded>(_match.OnRoundEnded),
                events.Subscribe<RoundStarted>(_match.OnRoundStarted),
                events.Subscribe<MatchEnded>(_match.OnMatchEnded)
            };
            Show(_home);
        }

        public void Tick()
        {
            if (_visible != _match) return;
            if (Input.GetKeyDown(_menuKey)) _match.ToggleMenu();
            // Real time, because the end of the match is in slow motion.
            _match.Refresh(Time.unscaledDeltaTime);
        }

        public void Dispose()
        {
            foreach (IDisposable subscription in _subscriptions) subscription.Dispose();
            _roster.Dispose();
            UnityEngine.Object.Destroy(_document);
            UnityEngine.Object.Destroy(_panel);
        }

        /// <summary>One place for all the buttons, also the ones created later.</summary>
        private static void ListenToButtons(VisualElement root, IEventBus events)
        {
            root.RegisterCallback<PointerOverEvent>(over =>
            {
                if (IsButton(over.target)) events.Publish(new InterfaceTouched(InterfaceTouch.Hover));
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<ClickEvent>(click =>
            {
                if (IsButton(click.target)) events.Publish(new InterfaceTouched(InterfaceTouch.Click));
            }, TrickleDown.TrickleDown);
        }

        private static bool IsButton(IEventHandler target)
        {
            if (!(target is VisualElement element)) return false;
            Button button = element as Button ?? element.GetFirstAncestorOfType<Button>();
            return button != null && button.enabledInHierarchy;
        }

        private void OpenFriends() => _friends.Open();

        private void AnswerInvite(bool accept)
        {
            _friendsService.AnswerInvite(accept);
            if (!accept) return;
            _friends.Close();
            // Entering takes some seconds, and only the home screen can tell if it fails.
            if (_visible == _roster) _roster.Close();
            Show(_home);
            _home.ShowNotice("Entro nella lobby del tuo amico...");
        }

        private void ShowStatistics() =>
            _overlay.ShowStatistics(_settings.GetOption(SettingIds.Statistics) == SettingOptions.StatisticsOn);

        /// <summary>From the Home, or from the menu of the training area.</summary>
        private void OpenRoster(string characterId = null)
        {
            _openedRoster = _visible;
            _roster.Open(characterId);
            Show(_roster);
        }

        private void CloseRoster()
        {
            _roster.Close();
            Show(_openedRoster);
        }

        private void TryInTraining(string characterId)
        {
            CloseRoster();
            if (_visible == _match) _match.TryCharacter(characterId);
            else _home.EnterTraining(characterId);
        }

        private void OpenSettings()
        {
            _openedSettings = _visible;
            Show(_settingsScreen);
        }

        private void CloseSettings() => Show(_openedSettings);

        private void OnSettingChanged(SettingChanged change)
        {
            _settingsScreen.Refresh(change.SettingId);
            _match.RefreshCrosshair();
            if (change.SettingId == SettingIds.Statistics) ShowStatistics();
        }

        private void OnLobbyChanged(LobbyChanged change)
        {
            LobbySnapshot snapshot = change.Snapshot;
            if (snapshot == null)
            {
                _home.Reset();
                _lobby.Reset();
                Show(_home);
            }
            else if (snapshot.Phase == LobbyPhase.Gathering)
            {
                _lobby.Refresh(snapshot);
                Show(_lobby);
            }
            else if (snapshot.Phase == LobbyPhase.Loading)
            {
                if (_visible != _loading) _loading.Build(snapshot);
                _loading.Refresh(snapshot);
                Show(_loading);
            }
        }

        private void OnCommandRejected(LobbyCommandRejected rejected)
        {
            Debug.Log($"[Arena] Risposta della lobby: {rejected.Reason}.");
            if (_lobbyService.Current != null)
            {
                _lobby.ShowRejection(rejected.Reason);
                return;
            }
            // Entering takes some seconds: meanwhile the player may have opened the Roster, where the reason would not be seen.
            if (_visible == _roster)
            {
                _roster.Close();
                Show(_home);
            }
            _home.ShowRejection(rejected.Reason);
        }

        private void OnMatchStarted(MatchStarted started)
        {
            _match.Begin(started.Fighters, started.Places, started.Training);
            Show(_match);
        }

        private void OnTrainingEnded(TrainingEnded ended)
        {
            _home.Reset();
            if (ended.HasFailed) _home.ShowNotice("L'area di addestramento non si è aperta.");
            Show(_home);
        }

        private void StopDrawingArena()
        {
            if (_visible == _roster) _camera.cullingMask = 0;
        }

        private void Show(UiScreen screen)
        {
            if (_visible == screen) return;
            _friends.Close();
            // A button that keeps the focus would react to keys pressed during the match.
            _root.focusController?.focusedElement?.Blur();
            _visible?.SetVisible(false);
            _visible = screen;
            _visible.SetVisible(true);
            _camera.cullingMask = _drawnLayers;
            // The Roster covers everything: once it has faded in, drawing the arena behind it would be wasted.
            if (_visible == _roster) _root.schedule.Execute(StopDrawingArena).StartingIn(RosterFadeMilliseconds);
        }
    }
}
