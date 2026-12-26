using System;
using Arena.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>The window with friends and requests. It opens over the home screen and over the lobby.</summary>
    public sealed class FriendsPanel : UiScreen
    {
        private readonly IFriendsService _friends;
        private readonly ILobbyService _lobby;
        private readonly Label _state;
        private readonly VisualElement _content;
        private readonly TextField _nameField;
        private readonly TextField _addField;
        private readonly Label _wholeName;
        private readonly Label _message;
        private readonly ScrollView _list;
        private string _shownName;
        /// <summary>The friend whose removal has to be confirmed with a second click.</summary>
        private string _removing;

        public FriendsPanel(VisualTreeAsset layout, VisualElement parent, IFriendsService friends, ILobbyService lobby)
            : base(layout, parent)
        {
            _friends = friends;
            _lobby = lobby;
            _state = Get<Label>("state");
            _content = Get<VisualElement>("content");
            _nameField = Get<TextField>("name-field");
            _addField = Get<TextField>("add-field");
            _wholeName = Get<Label>("whole-name");
            _message = Get<Label>("message");
            _list = Get<ScrollView>("list");
            _nameField.maxLength = PlayerName.MaxLength;

            Get<Button>("close-button").clicked += Close;
            VisualElement overlay = Get<VisualElement>("overlay");
            overlay.RegisterCallback<PointerDownEvent>(press =>
            {
                if (press.target == overlay) Close();
            });
            Get<Button>("rename-button").clicked += () => friends.Rename(_nameField.value);
            Get<Button>("copy-button").clicked += () => GUIUtility.systemCopyBuffer = friends.Current.PlayerName;
            Get<Button>("add-button").clicked += Add;
            _addField.RegisterCallback<KeyDownEvent>(key =>
            {
                if (key.keyCode == KeyCode.Return || key.keyCode == KeyCode.KeypadEnter) Add();
            }, TrickleDown.TrickleDown);
        }

        public bool IsOpen { get; private set; }

        public void Open()
        {
            _message.text = "";
            _addField.value = "";
            _removing = null;
            // Shows the saved name again if a change was left halfway.
            _shownName = null;
            IsOpen = true;
            Refresh();
            SetVisible(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            SetVisible(false);
        }

        public void ShowResult(FriendsResult result)
        {
            _message.text = FriendsMessages.Describe(result);
            if (result == FriendsResult.RequestSent) _addField.value = "";
        }

        public void Refresh()
        {
            if (!IsOpen) return;
            FriendsSnapshot snapshot = _friends.Current;
            bool isReady = snapshot.State == FriendsState.Ready;
            _content.style.display = isReady ? DisplayStyle.Flex : DisplayStyle.None;
            _state.style.display = isReady ? DisplayStyle.None : DisplayStyle.Flex;
            _state.text = snapshot.State == FriendsState.Connecting
                ? "Connessione in corso..."
                : "Amici non in linea: riprovo da solo tra poco. Intanto puoi usare il codice stanza.";
            if (!isReady) return;

            if (snapshot.PlayerName != _shownName)
            {
                _shownName = snapshot.PlayerName;
                _nameField.value = PlayerName.ShortOf(_shownName);
                _wholeName.text = $"Per aggiungerti gli amici scrivono: {_shownName}";
            }
            BuildList(snapshot);
        }

        private void Add() => _friends.Add(_addField.value);

        private void BuildList(FriendsSnapshot snapshot)
        {
            _list.Clear();
            foreach (FriendRequestView request in snapshot.Incoming)
            {
                VisualElement row = CreateRow(request.Name, "Vuole essere tuo amico", false);
                CreateButton(row, "Accetta", () => _friends.Accept(request.Id));
                CreateButton(row, "Rifiuta", () => _friends.Decline(request.Id));
            }

            foreach (FriendView friend in snapshot.Friends) CreateFriend(friend);

            foreach (FriendRequestView request in snapshot.Outgoing)
                CreateButton(CreateRow(request.Name, "Richiesta inviata", false), "Annulla", () => _friends.CancelRequest(request.Id));

            if (_list.childCount == 0) CreateLabel("notice", _list.contentContainer, "Non hai ancora amici. Manda a qualcuno il tuo nome completo.");
        }

        private void CreateFriend(FriendView friend)
        {
            bool isOnline = friend.Activity != FriendActivity.Offline;
            VisualElement row = CreateRow(friend.Name, FriendsMessages.Describe(friend.Activity), isOnline);
            if (_lobby.Current != null && isOnline)
            {
                Button invite = CreateButton(row, friend.IsInvited ? "Invitato" : "Invita", () => _friends.Invite(friend.Id));
                invite.SetEnabled(!friend.IsInvited && friend.Activity != FriendActivity.Match);
            }

            bool isRemoving = _removing == friend.Id;
            CreateButton(row, isRemoving ? "Confermi?" : "Rimuovi", () =>
            {
                _removing = isRemoving ? null : friend.Id;
                if (isRemoving) _friends.Remove(friend.Id);
                else Refresh();
            });
        }

        private VisualElement CreateRow(string name, string detail, bool isOnline)
        {
            VisualElement row = CreateElement("friend-row", _list.contentContainer);
            row.EnableInClassList("friend-online", isOnline);
            VisualElement names = CreateElement("friend-names", row);
            CreateLabel("friend-name", names, name).enableRichText = false;
            CreateLabel("friend-activity", names, detail);
            return row;
        }

        private static Button CreateButton(VisualElement row, string text, Action click)
        {
            var button = new Button(click) { text = text };
            button.AddToClassList("secondary-button");
            row.Add(button);
            return button;
        }
    }
}
