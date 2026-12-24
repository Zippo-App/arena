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
        private readonly RosterScreen _roster;
        private readonly SettingsScreen _settingsScreen;
        private readonly LobbyScreen _lobby;
        private readonly LoadingScreen _loading;
        private readonly MatchScreen _match;
        private readonly ISettingsService _settings;
        private readonly PanelSettings _panel;
        private readonly GameObject _document;
        private readonly IDisposable[] _subscriptions;
        private UiScreen _visible;

        public UiRoot(UiAssets assets, GameCatalog catalog, ILobbyService lobby, ISettingsService settings, IEventBus events)
        {
            _settings = settings;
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
            root.styleSheets.Add(assets.Styles);
            _home = new HomeScreen(assets.Home, root, catalog, lobby, OpenRoster, OpenSettings);
            _roster = new RosterScreen(assets.Roster, root, catalog, CloseRoster);
            _settingsScreen = new SettingsScreen(assets.Settings, root, catalog.Settings, settings, CloseSettings);
            _lobby = new LobbyScreen(assets.Lobby, root, catalog, lobby);
            _loading = new LoadingScreen(assets.Loading, root, catalog);
            _match = new MatchScreen(assets.Match, root, catalog, lobby);

            _subscriptions = new[]
            {
                events.Subscribe<LobbyChanged>(OnLobbyChanged),
                events.Subscribe<LobbyCommandRejected>(OnCommandRejected),
                events.Subscribe<SettingChanged>(changed => _settingsScreen.Refresh(changed.SettingId)),
                events.Subscribe<MatchStarted>(OnMatchStarted)
            };
            Show(_home);
        }

        public void Dispose()
        {
            foreach (IDisposable subscription in _subscriptions) subscription.Dispose();
            _roster.Dispose();
            UnityEngine.Object.Destroy(_document);
            UnityEngine.Object.Destroy(_panel);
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

        private void OpenSettings() => Show(_settingsScreen);

        private void CloseSettings()
        {
            _settings.Save();
            Show(_home);
        }

        private void OnLobbyChanged(LobbyChanged change)
        {
            LobbySnapshot snapshot = change.Snapshot;
            if (snapshot == null)
            {
                _home.Reset();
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
            _match.Build(started.Players);
            Show(_match);
        }

        private void Show(UiScreen screen)
        {
            if (_visible == screen) return;
            _visible?.SetVisible(false);
            _visible = screen;
            _visible.SetVisible(true);
        }
    }
}
