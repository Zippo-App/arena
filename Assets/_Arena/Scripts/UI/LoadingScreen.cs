using System.Collections.Generic;
using Arena.Core;
using Arena.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>Reveals every pick and shows one loading bar per player.</summary>
    public sealed class LoadingScreen : UiScreen
    {
        private sealed class Bar
        {
            public VisualElement Card;
            public VisualElement Fill;
            public Label Percent;
        }

        private readonly GameCatalog _catalog;
        private readonly VisualElement _players;
        private readonly Dictionary<string, Bar> _bars = new Dictionary<string, Bar>();

        public LoadingScreen(VisualTreeAsset layout, VisualElement parent, GameCatalog catalog)
            : base(layout, parent)
        {
            _catalog = catalog;
            _players = Get<VisualElement>("players");
        }

        public void Build(LobbySnapshot snapshot)
        {
            _catalog.TryGetMode(snapshot.ModeId, out ModeData mode);
            _catalog.TryGetArena(snapshot.ArenaId, out ArenaData arena);
            if (arena.Thumbnail != null) Get<VisualElement>("arena-picture").style.backgroundImage = new StyleBackground(arena.Thumbnail);
            Get<Label>("match-title").text = $"{mode.DisplayName}, {arena.DisplayName}";

            _players.Clear();
            _bars.Clear();
            foreach (LobbyPlayerView player in snapshot.Players)
            {
                _catalog.TryGetCharacter(player.CharacterId, out CharacterData character);
                VisualElement card = CreateElement("loading-card", _players);
                card.EnableInClassList("local", player.IsLocal);
                card.Add(Portrait.Create(character, "loading-portrait"));
                CreateLabel("loading-player", card, player.DisplayName);
                CreateLabel("loading-character", card, character.DisplayName);
                VisualElement track = CreateElement("bar-track", card);
                _bars.Add(player.PlayerId, new Bar
                {
                    Card = card,
                    Fill = CreateElement("bar-fill", track),
                    Percent = CreateLabel("loading-percent", card)
                });
            }
        }

        public void Refresh(LobbySnapshot snapshot)
        {
            var present = new HashSet<string>();
            foreach (LobbyPlayerView player in snapshot.Players)
            {
                present.Add(player.PlayerId);
                Bar bar = _bars[player.PlayerId];
                int percent = Mathf.FloorToInt(player.LoadProgress * 100f);
                bar.Fill.style.width = Length.Percent(percent);
                bar.Percent.text = percent + "%";
            }

            foreach (KeyValuePair<string, Bar> entry in _bars)
                entry.Value.Card.EnableInClassList("left", !present.Contains(entry.Key));
        }
    }
}
