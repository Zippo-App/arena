using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>
    /// Pre-game lobby. Its controls are built once per room and then only updated,
    /// so a change made by another player never interrupts a click.
    /// </summary>
    public sealed class LobbyScreen : UiScreen
    {
        private const string SelectedClass = "selected";
        private const string ConfirmedClass = "confirmed";

        private sealed class Slot
        {
            public int Team;
            public int Position;
            public VisualElement Row;
            public Label Name;
            public Label Status;
        }

        private readonly GameCatalog _catalog;
        private readonly ILobbyService _lobby;
        private readonly VisualElement _teams;
        private readonly VisualElement _arenas;
        private readonly VisualElement _characters;
        private readonly Button _simulatedButton;
        private readonly Button _copyButton;
        private readonly Label _roomCode;
        private readonly Button _lockButton;
        private readonly Button _readyButton;
        private readonly Label _hint;
        private readonly List<Slot> _slots = new List<Slot>();
        private readonly Dictionary<string, Button> _arenaButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _characterButtons = new Dictionary<string, Button>();
        private bool _isBuilt;
        private string _highlightedCharacterId;

        public LobbyScreen(VisualTreeAsset layout, VisualElement parent, GameCatalog catalog, ILobbyService lobby, Action openFriends)
            : base(layout, parent)
        {
            _catalog = catalog;
            _lobby = lobby;
            _teams = Get<VisualElement>("teams");
            _arenas = Get<VisualElement>("arenas");
            _characters = Get<VisualElement>("characters");
            _hint = Get<Label>("hint");
            _simulatedButton = Get<Button>("simulated-button");
            _copyButton = Get<Button>("copy-button");
            _roomCode = Get<Label>("room-code");
            _lockButton = Get<Button>("lock-button");
            _readyButton = Get<Button>("ready-button");

            Get<Button>("invite-button").clicked += openFriends;
            _simulatedButton.clicked += lobby.AddSimulatedPlayer;
            _copyButton.clicked += () => GUIUtility.systemCopyBuffer = lobby.Current.RoomCode;
            _lockButton.clicked += ConfirmOrChangeCharacter;
            _readyButton.clicked += () => lobby.SetReady(!lobby.Current.LocalPlayer.IsReady);
            Get<Button>("leave-button").clicked += lobby.Leave;

            AddCharacterButton(RandomCharacter.Id, Portrait.CreateUnknown("character-portrait"), "Casuale", "? HP");
            foreach (CharacterData character in catalog.Characters)
                AddCharacterButton(
                    character.Id, Portrait.CreateCloseUp(character, "character-portrait"), character.DisplayName, $"{character.MaxHealth:0} HP");
        }

        public void Refresh(LobbySnapshot snapshot)
        {
            if (!_isBuilt) BuildRoom(snapshot);
            _roomCode.text = CodeText(snapshot);
            _copyButton.SetEnabled(snapshot.Access == RoomAccess.Open);

            LobbyPlayerView local = snapshot.LocalPlayer;
            if (local.HasLockedCharacter) _highlightedCharacterId = local.CharacterId;

            foreach (Slot slot in _slots) RefreshSlot(slot, snapshot);

            foreach (KeyValuePair<string, Button> entry in _arenaButtons)
            {
                entry.Value.EnableInClassList(SelectedClass, entry.Key == snapshot.ArenaId);
                entry.Value.SetEnabled(local.IsHost);
            }

            RefreshCharacters(local);
            _simulatedButton.SetEnabled(local.IsHost && snapshot.Players.Count < snapshot.MaxPlayers);
            _readyButton.SetEnabled(local.HasLockedCharacter);
            _readyButton.text = local.IsReady ? "Annulla pronto" : "Pronto";
            _hint.text = Hint(snapshot);
        }

        /// <summary>The next refresh belongs to another room.</summary>
        public void Reset() => _isBuilt = false;

        public void ShowRejection(LobbyResult reason) => _hint.text = LobbyMessages.Describe(reason);

        private void BuildRoom(LobbySnapshot snapshot)
        {
            _isBuilt = true;
            _highlightedCharacterId = null;
            _catalog.TryGetMode(snapshot.ModeId, out ModeData mode);
            Get<Label>("mode-name").text = mode.DisplayName;
            Get<Label>("format-name").text = MatchFormatPanel.Describe(snapshot.Format);

            BuildSlots(snapshot);

            _arenas.Clear();
            _arenaButtons.Clear();
            foreach (ArenaData arena in _catalog.Arenas.Where(arena => arena.Supports(mode)))
            {
                var button = new Button(() => _lobby.SelectArena(arena.Id)) { text = arena.DisplayName };
                button.AddToClassList("arena-button");
                _arenas.Add(button);
                _arenaButtons.Add(arena.Id, button);
            }
        }

        private void BuildSlots(LobbySnapshot snapshot)
        {
            _teams.Clear();
            _slots.Clear();
            bool freeForAll = snapshot.PlayersPerTeam == 1 && snapshot.TeamCount > 2;
            VisualElement column = null;
            for (int team = 0; team < snapshot.TeamCount; team++)
            {
                if (column == null || !freeForAll)
                {
                    column = CreateElement("team", _teams);
                    CreateLabel("section-title", column, freeForAll ? "Giocatori" : $"Squadra {team + 1}");
                }

                for (int position = 0; position < snapshot.PlayersPerTeam; position++)
                {
                    VisualElement row = CreateElement("slot", column);
                    _slots.Add(new Slot
                    {
                        Team = team,
                        Position = position,
                        Row = row,
                        Name = CreateLabel("slot-name", row),
                        Status = CreateLabel("slot-status", row)
                    });
                }
            }
        }

        private static void RefreshSlot(Slot slot, LobbySnapshot snapshot)
        {
            LobbyPlayerView player = snapshot.Players.Where(other => other.Team == slot.Team).ElementAtOrDefault(slot.Position);
            slot.Row.EnableInClassList("slot-empty", player == null);
            slot.Row.EnableInClassList("slot-ready", player != null && player.IsReady);
            slot.Name.text = player == null ? "Posto libero" : player.IsLocal ? player.DisplayName + " (tu)" : player.DisplayName;
            slot.Status.text = player == null ? ""
                : player.IsReady ? "Pronto"
                : player.HasLockedCharacter ? "Personaggio scelto"
                : "Sta scegliendo";
        }

        private void ConfirmOrChangeCharacter()
        {
            if (_lobby.Current.LocalPlayer.HasLockedCharacter) _lobby.UnlockCharacter();
            else _lobby.LockCharacter(_highlightedCharacterId);
        }

        private void AddCharacterButton(string id, VisualElement portrait, string characterName, string health)
        {
            var button = new Button(() =>
            {
                _highlightedCharacterId = id;
                RefreshCharacters(_lobby.Current.LocalPlayer);
            });
            button.AddToClassList("character-card");
            button.Add(portrait);
            CreateLabel("character-name", button, characterName);
            CreateLabel("character-health", button, health);
            _characters.Add(button);
            _characterButtons.Add(id, button);
        }

        private void RefreshCharacters(LobbyPlayerView local)
        {
            foreach (KeyValuePair<string, Button> entry in _characterButtons)
            {
                entry.Value.EnableInClassList(SelectedClass, entry.Key == _highlightedCharacterId);
                entry.Value.SetEnabled(!local.HasLockedCharacter);
            }
            _lockButton.SetEnabled(!local.IsReady && _highlightedCharacterId != null);
            _lockButton.EnableInClassList(ConfirmedClass, local.HasLockedCharacter);
            _lockButton.text = local.HasLockedCharacter ? "Cambia Personaggio" : "Conferma personaggio";
        }

        private static string CodeText(LobbySnapshot snapshot)
        {
            switch (snapshot.Access)
            {
                case RoomAccess.Opening: return "in arrivo...";
                case RoomAccess.Offline: return "non in linea";
                default: return snapshot.RoomCode;
            }
        }

        private static string Hint(LobbySnapshot snapshot)
        {
            LobbyPlayerView local = snapshot.LocalPlayer;
            if (local.CharacterId == RandomCharacter.Id && !local.IsReady)
                return "Il personaggio viene estratto quando la partita si carica. Fino ad allora non lo conosce nessuno.";
            if (!local.HasLockedCharacter) return "Gli altri non vedono la tua scelta. Puoi cambiarla finché non sei pronto.";

            if (snapshot.Access == RoomAccess.Offline && snapshot.Players.Count < snapshot.MinPlayers)
                return "Lobby non in linea: puoi giocare contro i BOT.";

            int missing = snapshot.MinPlayers - snapshot.Players.Count;
            if (missing == 1) return "Manca 1 giocatore per iniziare.";
            if (missing > 1) return $"Mancano {missing} giocatori per iniziare.";
            return local.IsReady ? "In attesa che tutti siano pronti. Per cambiare personaggio annulla il pronto." : "Premi Pronto quando vuoi iniziare.";
        }
    }
}
