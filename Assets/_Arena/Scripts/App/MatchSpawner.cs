using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arena.App
{
    /// <summary>Puts every player on their spawn point.</summary>
    public sealed class MatchSpawner
    {
        private readonly GameCatalog _catalog;
        private readonly GameplayAssets _gameplayAssets;
        private readonly MatchAssets _assets;
        private GameObject _root;

        public MatchSpawner(GameCatalog catalog, GameplayAssets gameplayAssets, MatchAssets assets)
        {
            _gameplayAssets = gameplayAssets;
            _catalog = catalog;
            _assets = assets;
        }

        public IReadOnlyList<SpawnedPlayer> Spawn(LobbySnapshot snapshot, Scene arena)
        {
            Clear();
            _root = new GameObject("Players");

            IReadOnlyList<Transform> points = arena.GetRootGameObjects()
                .Select(root => root.GetComponentInChildren<ArenaSpawnPoints>())
                .First(found => found != null).Points;
            int[] spawnIndices = SpawnLayout.Assign(snapshot.Players.Select(player => player.Team).ToList(), points.Count);
            _catalog.TryGetMode(snapshot.ModeId, out ModeData mode);

            var players = new List<SpawnedPlayer>();
            for (int index = 0; index < snapshot.Players.Count; index++)
            {
                LobbyPlayerView view = snapshot.Players[index];
                _catalog.TryGetCharacter(view.CharacterId, out CharacterData character);
                GameObject model = PlaceModel(view, character, points[spawnIndices[index]]);
                var player = new MatchPlayer(
                    view.PlayerId, view.DisplayName, view.CharacterId, view.Team,
                    spawnIndices[index], mode.StartingFatigue, mode.StartingUltimatePercent);
                players.Add(new SpawnedPlayer(player, ControlOf(view), model));
            }
            return players;
        }

        public void Clear()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
        }

        private static PlayerControl ControlOf(LobbyPlayerView view) =>
            view.IsLocal ? PlayerControl.Local
            : view.IsSimulated ? PlayerControl.Simulated
            : PlayerControl.Remote;

        private GameObject PlaceModel(LobbyPlayerView view, CharacterData character, Transform point)
        {
            GameObject model = _assets.Take(_gameplayAssets.ModelOf(character), _root.transform);
            model.name = view.DisplayName;
            model.transform.SetPositionAndRotation(point.position, point.rotation);

            if (character.ModelPrefab == null)
                foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
                    renderer.material.color = character.Element.Color;
            return model;
        }
    }
}
