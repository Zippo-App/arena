using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using UnityEngine;

namespace Arena.App
{
    /// <summary>Opens the training area directly from the Home, without a room, and closes it.</summary>
    public sealed class TrainingSession : ITrainingService
    {
        private const int PlayerTeam = 0;
        private const int DummyTeam = 1;

        private readonly GameCatalog _catalog;
        private readonly ArenaSceneLoader _arena;
        private readonly MatchAssets _assets;
        private readonly MatchSpawner _spawner;
        private readonly IEventBus _events;
        private readonly Func<IEnumerator, Coroutine> _run;
        private readonly Action<ArenaData, IReadOnlyList<SpawnedPlayer>> _begin;
        private readonly Action _end;

        /// <summary>The last two start and stop the match itself, with the camera and everything around it.</summary>
        public TrainingSession(
            GameCatalog catalog, ArenaSceneLoader arena, MatchAssets assets, MatchSpawner spawner, IEventBus events,
            Func<IEnumerator, Coroutine> run, Action<ArenaData, IReadOnlyList<SpawnedPlayer>> begin, Action end)
        {
            _catalog = catalog;
            _arena = arena;
            _assets = assets;
            _spawner = spawner;
            _events = events;
            _run = run;
            _begin = begin;
            _end = end;
        }

        private TrainingData Data => _catalog.Training;

        public void Enter(string characterId = null)
        {
            CharacterData character = Data.StartingCharacter;
            if (characterId != null) _catalog.TryGetCharacter(characterId, out character);
            _events.Publish(new TrainingStarted());
            _run(Open(character));
        }

        public void Leave()
        {
            _end();
            _events.Publish(new TrainingEnded(false));
        }

        private IEnumerator Open(CharacterData character)
        {
            yield return _arena.Load(Data.Arena.SceneName, _ => { });
            if (!_arena.Current.IsValid())
            {
                _end();
                _events.Publish(new TrainingEnded(true));
                yield break;
            }

            // The dummies that shoot need the projectiles of their character.
            IEnumerable<CharacterData> shooting = Data.Dummies.Where(dummy => dummy.SecondsBetweenShots > 0f).Select(dummy => dummy.Character);
            yield return _assets.Load(shooting.Prepend(character).Distinct().ToList(), _ => { });
            _begin(Data.Arena, Spawn(character));
        }

        private IReadOnlyList<SpawnedPlayer> Spawn(CharacterData character)
        {
            IReadOnlyList<Transform> points = _spawner.Prepare(_arena.Current);
            var players = new List<SpawnedPlayer>
            {
                new SpawnedPlayer(
                    CreatePlayer("local", "Tu", character, PlayerTeam, 0), PlayerControl.Local,
                    _spawner.Place(_spawner.CreateModel(character), "Tu", points[0]))
            };
            if (Data.Dummies.Count >= points.Count)
                Debug.LogError($"[Arena] {Data.name}: {Data.Dummies.Count} manichini ma solo {points.Count - 1} posti nella scena.");

            foreach (TrainingDummy dummy in Data.Dummies.Take(points.Count - 1))
            {
                int index = players.Count;
                players.Add(new SpawnedPlayer(
                    CreatePlayer($"dummy.{index}", dummy.DisplayName, dummy.Character, DummyTeam, index), PlayerControl.Simulated,
                    _spawner.Place(_assets.Take(Data.DummyPrefab, null), dummy.DisplayName, points[index])));
            }
            return players;
        }

        private static MatchPlayer CreatePlayer(string id, string displayName, CharacterData character, int team, int spawnIndex) =>
            new MatchPlayer(id, displayName, character.Id, team, spawnIndex, 0f, 0f);
    }
}
