using System;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>The navigation column and the mode window that opens to its right.</summary>
    public sealed class HomeScreen : UiScreen
    {
        private readonly VisualElement _modeWindow;
        private readonly MatchFormatPanel _format;
        private readonly Label _notice;
        private readonly Button _playButton;
        private readonly VisualElement _joinPanel;
        private readonly TextField _codeField;
        private readonly Label _joinMessage;
        private readonly ILobbyService _lobby;
        private readonly ITrainingService _training;

        public HomeScreen(
            VisualTreeAsset layout, VisualElement parent, GameCatalog catalog, ILobbyService lobby, ITrainingService training,
            Action openRoster, Action openFriends, Action openSettings, Action quitGame)
            : base(layout, parent)
        {
            _lobby = lobby;
            _training = training;
            _playButton = Get<Button>("play-button");
            _joinPanel = Get<VisualElement>("join-panel");
            _codeField = Get<TextField>("code-field");
            _joinMessage = Get<Label>("join-message");
            _modeWindow = Get<VisualElement>("mode-window");
            _format = new MatchFormatPanel(_modeWindow);
            _notice = Get<Label>("notice");
            Get<Label>("version").text = "Versione " + Application.version;

            _playButton.clicked += () => OpenModes(!_modeWindow.visible);
            Get<Button>("training-button").clicked += () => EnterTraining();
            Get<Button>("roster-button").clicked += openRoster;
            Get<Button>("friends-button").clicked += openFriends;
            Get<Button>("settings-button").clicked += openSettings;
            Get<Button>("exit-button").clicked += quitGame;

            VisualElement list = Get<VisualElement>("mode-list");
            foreach (ModeData mode in catalog.Modes.OrderBy(mode => mode.MenuOrder))
            {
                ArenaData arena = catalog.Arenas.First(candidate => candidate.Supports(mode));
                var button = new Button(() => lobby.CreateRoom(mode.Id, arena.Id, _format.Read())) { text = mode.DisplayName };
                button.AddToClassList("mode-button");
                list.Add(button);
            }

            Get<Button>("join-button").clicked += () => OpenJoinPanel(_joinPanel.style.display == DisplayStyle.None);
            Get<Button>("enter-button").clicked += Join;
            _codeField.RegisterValueChangedCallback(change => _codeField.SetValueWithoutNotify(RoomCode.Normalize(change.newValue)));
            _codeField.RegisterCallback<KeyDownEvent>(OnCodeKeyDown, TrickleDown.TrickleDown);

            // The whole screen catches the pointer, so a click on the arena also closes the window.
            Root.pickingMode = PickingMode.Position;
            Root.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            Reset();
        }

        public void Reset()
        {
            Root.SetEnabled(true);
            OpenModes(false);
            _notice.text = "";
        }

        public void ShowNotice(string message)
        {
            OpenModes(false);
            _notice.text = message;
        }

        public void ShowRejection(LobbyResult reason)
        {
            bool isJoining = _joinPanel.style.display == DisplayStyle.Flex;
            (isJoining ? _joinMessage : _notice).text = LobbyMessages.Describe(reason);
        }

        /// <param name="characterId">Null for the usual character.</param>
        public void EnterTraining(string characterId = null)
        {
            // Gives up a room that is still being entered: it would open over the training area.
            _lobby.Leave();
            ShowNotice("Ingresso nell'area di addestramento...");
            // Until the area is ready nothing else can start.
            Root.SetEnabled(false);
            _training.Enter(characterId);
        }

        private void OpenModes(bool open)
        {
            _modeWindow.visible = open;
            _notice.text = "";
            OpenJoinPanel(false);
        }

        private void OpenJoinPanel(bool open)
        {
            _joinPanel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            _codeField.value = "";
            _joinMessage.text = "";
            if (open) _codeField.Focus();
        }

        private void Join()
        {
            _joinMessage.text = "Connessione in corso...";
            _lobby.JoinRoom(_codeField.value);
        }

        private void OnCodeKeyDown(KeyDownEvent key)
        {
            if (key.keyCode == KeyCode.Return || key.keyCode == KeyCode.KeypadEnter) Join();
        }

        private void OnPointerDown(PointerDownEvent press)
        {
            var target = press.target as VisualElement;
            // Gioca already opens and closes the window by itself.
            if (_modeWindow.visible && !IsInside(target, _modeWindow) && !IsInside(target, _playButton)) OpenModes(false);
        }

        private static bool IsInside(VisualElement element, VisualElement container) =>
            element == container || container.Contains(element);
    }
}
