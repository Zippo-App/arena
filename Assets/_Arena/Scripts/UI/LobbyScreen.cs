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
        private readonly Button _inviteButton;
        private readonly Button _lockButton;
        private readonly Button _readyButton;
        private readonly Label _hint;
        private readonly List<Slot> _slots = new List<Slot>();
        private readonly Dictionary<string, Button> _arenaButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _characterButtons = new Dictionary<string, Button>();
        private string _roomCode;
        private string _highlightedCharacterId;

        public LobbyScreen(VisualTreeAsset layout, VisualElement parent, GameCatalog catalog, ILobbyService lobby)
            : base(layout, parent)
        {
            _catalog = catalog;
            _lobby = lobby;
            _teams = Get<VisualElement>("teams");
            _arenas = Get<VisualElement>("arenas");
            _characters = Get<VisualElement>("characters");
            _hint = Get<Label>("hint");
            _inviteButton = Get<Button>("invite-button");
            _lockButton = Get<Button>("lock-button");
            _readyButton = Get<Button>("ready-button");

            _inviteButton.text = lobby.InvitesAreSimulated ? "Aggiungi giocatore simulato" : "Invita giocatore";
            _inviteButton.clicked += lobby.Invite;
            _lockButton.clicked += () => lobby.LockCharacter(_highlightedCharacterId);
            _readyButton.clicked += () => lobby.SetReady(!lobby.Current.LocalPlayer.IsReady);
            Get<Button>("leave-button").clicked += lobby.Leave;

            foreach (CharacterData character in catalog.Characters)
                _characterButtons.Add(character.Id, CreateCharacterButton(character));
        }

        public void Refresh(LobbySnapshot snapshot)
        {
            if (snapshot.RoomCode != _roomCode) BuildRoom(snapshot);

            LobbyPlayerView local = snapshot.LocalPlayer;
            if (local.HasLockedCharacter) _highlightedCharacterId = local.CharacterId;

            foreach (Slot slot in _slots) RefreshSlot(slot, snapshot);

            foreach (KeyValuePair<string, Button> entry in _arenaButtons)
            {
                entry.Value.EnableInClassList(SelectedClass, entry.Key == snapshot.ArenaId);
                entry.Value.SetEnabled(local.IsHost);
            }

            RefreshCharacters(local);
            _inviteButton.SetEnabled(snapshot.Players.Count < snapshot.MaxPlayers);
            _readyButton.SetEnabled(local.HasLockedCharacter);
            _readyButton.text = local.IsReady ? "Annulla pronto" : "Pronto";
            _hint.text = Hint(snapshot);
        }

        public void ShowRejection(LobbyResult reason) => _hint.text = Describe(reason);

        private void BuildRoom(LobbySnapshot snapshot)
        {
            _roomCode = snapshot.RoomCode;
            _highlightedCharacterId = null;
            _catalog.TryGetMode(snapshot.ModeId, out ModeData mode);
            Get<Label>("mode-name").text = mode.DisplayName;
            Get<Label>("room-code").text = snapshot.RoomCode;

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

        private Button CreateCharacterButton(CharacterData character)
        {
            var button = new Button(() =>
            {
                _highlightedCharacterId = character.Id;
                RefreshCharacters(_lobby.Current.LocalPlayer);
            });
            button.AddToClassList("character-card");
            button.Add(Portrait.Create(character, "character-portrait"));
            CreateLabel("character-name", button, character.DisplayName);
            CreateLabel("character-health", button, $"{character.MaxHealth:0} HP");
            _characters.Add(button);
            return button;
        }

        private void RefreshCharacters(LobbyPlayerView local)
        {
            foreach (KeyValuePair<string, Button> entry in _characterButtons)
            {
                entry.Value.EnableInClassList(SelectedClass, entry.Key == _highlightedCharacterId);
                entry.Value.SetEnabled(!local.HasLockedCharacter);
            }
            _lockButton.SetEnabled(!local.HasLockedCharacter && _highlightedCharacterId != null);
            _lockButton.text = local.HasLockedCharacter ? "Personaggio bloccato" : "Conferma personaggio";
        }

        private static string Hint(LobbySnapshot snapshot)
        {
            LobbyPlayerView local = snapshot.LocalPlayer;
            if (!local.HasLockedCharacter) return "Gli altri non vedono la tua scelta. Una volta confermata resta fino a fine match.";

            int missing = snapshot.MinPlayers - snapshot.Players.Count;
            if (missing == 1) return "Manca 1 giocatore per iniziare.";
            if (missing > 1) return $"Mancano {missing} giocatori per iniziare.";
            return local.IsReady ? "In attesa che tutti siano pronti." : "Premi Pronto quando vuoi iniziare.";
        }

        private static string Describe(LobbyResult reason)
        {
            switch (reason)
            {
                case LobbyResult.RoomFull: return "La stanza è piena.";
                case LobbyResult.HostOnly: return "Solo chi ha creato la stanza può farlo.";
                case LobbyResult.CharacterAlreadyLocked: return "Hai già confermato il personaggio.";
                case LobbyResult.CharacterNotLocked: return "Conferma prima il personaggio.";
                default:
                    Debug.LogWarning($"[Arena] Comando della lobby rifiutato: {reason}");
                    return "Operazione non disponibile in questo momento.";
            }
        }
    }
}
