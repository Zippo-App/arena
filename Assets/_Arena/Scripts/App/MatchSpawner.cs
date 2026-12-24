using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arena.App
{
    /// <summary>Puts every player on their spawn point.</summary>
    public sealed class MatchSpawner
    {
        private readonly GameCatalog _catalog;
        private readonly MatchAssets _assets;
        private GameObject _root;

        public MatchSpawner(GameCatalog catalog, MatchAssets assets)
        {
            _catalog = catalog;
            _assets = assets;
        }

        public IReadOnlyList<MatchPlayer> Spawn(LobbySnapshot snapshot, Scene arena)
        {
            Clear();
            _root = new GameObject("Players");

            IReadOnlyList<Transform> points = arena.GetRootGameObjects()
                .Select(root => root.GetComponentInChildren<ArenaSpawnPoints>())
                .First(found => found != null).Points;
            int[] spawnIndices = SpawnLayout.Assign(snapshot.Players.Select(player => player.Team).ToList(), points.Count);
            _catalog.TryGetMode(snapshot.ModeId, out ModeData mode);

            var players = new List<MatchPlayer>();
            for (int index = 0; index < snapshot.Players.Count; index++)
            {
                LobbyPlayerView view = snapshot.Players[index];
                _catalog.TryGetCharacter(view.CharacterId, out CharacterData character);
                PlaceModel(view, character, points[spawnIndices[index]]);
                players.Add(new MatchPlayer(
                    view.PlayerId, view.DisplayName, view.CharacterId, view.Team,
                    spawnIndices[index], mode.StartingFatigue, mode.StartingUltimatePercent));
            }
            return players;
        }

        public void Clear()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
        }

        private void PlaceModel(LobbyPlayerView view, CharacterData character, Transform point)
        {
            GameObject model = _assets.Take(_assets.ModelOf(character), _root.transform);
            model.name = view.DisplayName;
            model.transform.SetPositionAndRotation(point.position, point.rotation);

            if (character.ModelPrefab == null)
                foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
                    renderer.material.color = character.Element.Color;
        }
    }
}
