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
        private readonly HomeScreen _home;
        private readonly UpdateScreen _update;
        private readonly RosterScreen _roster;
        private readonly SettingsScreen _settingsScreen;
        private readonly LobbyScreen _lobby;
        private readonly LoadingScreen _loading;
        private readonly MatchScreen _match;
        private readonly KeyCode _menuKey;
        private readonly PanelSettings _panel;
        private readonly GameObject _document;
        private readonly VisualElement _root;
        private readonly IDisposable[] _subscriptions;
        private UiScreen _visible;
        private UiScreen _openedSettings;

        /// <param name="updates">Null when the game does not update itself: the home screen opens at once.</param>
        public UiRoot(
            UiAssets assets, GameCatalog catalog, ILobbyService lobby, ITrainingService training,
            ISettingsService settings, IUpdateControls updates, IEventBus events, Camera camera, Action quitGame)
        {
            _menuKey = catalog.Controls.Menu;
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
            _home = new HomeScreen(assets.Home, root, catalog, lobby, training, OpenRoster, OpenSettings, quitGame);
            _roster = new RosterScreen(assets.Roster, root, catalog, CloseRoster);
            _settingsScreen = new SettingsScreen(assets.Settings, root, catalog.Settings, settings, CloseSettings);
            _lobby = new LobbyScreen(assets.Lobby, root, catalog, lobby);
            _loading = new LoadingScreen(assets.Loading, root, catalog);
            _match = new MatchScreen(assets.Match, root, catalog, lobby, training, settings, events, camera, OpenSettings);
            if (updates != null) _update = new UpdateScreen(assets.Update, root, updates.Skip);
            ListenToButtons(root, events);

            _subscriptions = new[]
            {
                events.Subscribe<LobbyChanged>(OnLobbyChanged),
                events.Subscribe<LobbyCommandRejected>(OnCommandRejected),
                events.Subscribe<SettingChanged>(OnSettingChanged),
                events.Subscribe<UpdateProgressed>(progress => _update.Refresh(progress)),
                events.Subscribe<UpdateFinished>(OnUpdateFinished),
                events.Subscribe<MatchStarted>(OnMatchStarted),
                events.Subscribe<HitShown>(_match.OnHit),
                events.Subscribe<GestureShown>(_match.OnGesture),
                events.Subscribe<StructureAimed>(_match.OnStructureAimed),
                events.Subscribe<CountdownChanged>(_match.OnCountdown),
                events.Subscribe<LocalFighterChanged>(_match.OnLocalFighterChanged),
                events.Subscribe<ComboStarted>(_match.ComboCheck.OnStarted),
                events.Subscribe<ComboContinued>(_match.ComboCheck.OnContinued),
                events.Subscribe<ComboCompleted>(_match.ComboCheck.OnCompleted),
                events.Subscribe<ComboMissed>(_match.ComboCheck.OnMissed),
                events.Subscribe<SignatureCancelUsed>(_match.ComboCheck.OnCancelled),
                events.Subscribe<TrainingEnded>(OnTrainingEnded),
                events.Subscribe<ComboContinued>(_match.OnComboContinued),
                events.Subscribe<ComboCompleted>(_match.OnComboCompleted),
                events.Subscribe<ComboMissed>(_match.OnComboMissed),
                events.Subscribe<FighterEliminated>(_match.OnEliminated),
                events.Subscribe<MatchEnded>(_match.OnMatchEnded)
            };
            Show(_update != null ? (UiScreen)_update : _home);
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

        private void OnUpdateFinished(UpdateFinished finished)
        {
            _home.ShowNotice(UpdateScreen.Describe(finished.Outcome, Application.version));
            Show(_home);
        }

        private void OpenRoster()
        {
            _roster.Open();
            Show(_roster);
        }

        private void CloseRoster()
        {
            _roster.Close();
            Show(_home);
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
            if (_visible == _home) _home.ShowRejection(rejected.Reason);
            else _lobby.ShowRejection(rejected.Reason);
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

        private void Show(UiScreen screen)
        {
            if (_visible == screen) return;
            // A button that keeps the focus would react to keys pressed during the match.
            _root.focusController?.focusedElement?.Blur();
            _visible?.SetVisible(false);
            _visible = screen;
            _visible.SetVisible(true);
        }
    }
}
