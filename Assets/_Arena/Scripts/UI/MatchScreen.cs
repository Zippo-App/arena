using System.Collections.Generic;
using Arena.Core;
using Arena.Data;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>
    /// Shows the synchronized starting state. The combat HUD replaces it in Step 4.
    /// </summary>
    public sealed class MatchScreen : UiScreen
    {
        private readonly GameCatalog _catalog;
        private readonly VisualElement _players;

        public MatchScreen(VisualTreeAsset layout, VisualElement parent, GameCatalog catalog, ILobbyService lobby)
            : base(layout, parent)
        {
            _catalog = catalog;
            _players = Get<VisualElement>("players");
            Get<Button>("end-button").clicked += lobby.EndMatch;
        }

        public void Build(IReadOnlyList<MatchPlayer> players)
        {
            _players.Clear();
            foreach (MatchPlayer player in players)
            {
                _catalog.TryGetCharacter(player.CharacterId, out CharacterData character);
                VisualElement row = CreateElement("match-row", _players);
                CreateLabel("match-name", row, $"{player.DisplayName}, {character.DisplayName}");
                CreateLabel("match-state", row, $"Fatica {player.Fatigue:0}, Ult {player.UltimatePercent:0}%");
            }
        }
    }
}
