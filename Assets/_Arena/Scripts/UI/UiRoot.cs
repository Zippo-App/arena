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
        private readonly LobbyScreen _lobby;
        private readonly LoadingScreen _loading;
        private readonly MatchScreen _match;
        private readonly PanelSettings _panel;
        private readonly GameObject _document;
        private readonly IDisposable[] _subscriptions;
        private UiScreen _visible;

        public UiRoot(UiAssets assets, GameCatalog catalog, ILobbyService lobby, IEventBus events)
        {
            _panel = ScriptableObject.CreateInstance<PanelSettings>();
            _panel.themeStyleSheet = assets.Theme;
            _panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panel.referenceResolution = assets.ReferenceResolution;
            _panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panel.match = 0.5f;

            // Inactive while it is set up: UIDocument creates its panel as soon as it is enabled.
            _document = new GameObject("UI");
            _document.SetActive(false);
            var document = _document.AddComponent<UIDocument>();
            document.panelSettings = _panel;
            _document.SetActive(true);

            VisualElement root = document.rootVisualElement;
            root.styleSheets.Add(assets.Styles);
            _home = new HomeScreen(assets.Home, root, catalog, lobby);
            _lobby = new LobbyScreen(assets.Lobby, root, catalog, lobby);
            _loading = new LoadingScreen(assets.Loading, root, catalog);
            _match = new MatchScreen(assets.Match, root, catalog, lobby);

            _subscriptions = new[]
            {
                events.Subscribe<LobbyChanged>(OnLobbyChanged),
                events.Subscribe<LobbyCommandRejected>(OnCommandRejected),
                events.Subscribe<MatchStarted>(OnMatchStarted)
            };
            Show(_home);
        }

        public void Dispose()
        {
            foreach (IDisposable subscription in _subscriptions) subscription.Dispose();
            UnityEngine.Object.Destroy(_document);
            UnityEngine.Object.Destroy(_panel);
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
