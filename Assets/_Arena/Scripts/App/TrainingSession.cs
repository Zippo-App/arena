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

        private readonly TrainingData _data;
        private readonly ArenaSceneLoader _arena;
        private readonly MatchAssets _assets;
        private readonly MatchSpawner _spawner;
        private readonly IEventBus _events;
        private readonly Func<IEnumerator, Coroutine> _run;
        private readonly Action<ArenaData, IReadOnlyList<SpawnedPlayer>> _begin;
        private readonly Action _end;

        /// <summary>The last two start and stop the match itself, with the camera and everything around it.</summary>
        public TrainingSession(
            TrainingData data, ArenaSceneLoader arena, MatchAssets assets, MatchSpawner spawner, IEventBus events,
            Func<IEnumerator, Coroutine> run, Action<ArenaData, IReadOnlyList<SpawnedPlayer>> begin, Action end)
        {
            _data = data;
            _arena = arena;
            _assets = assets;
            _spawner = spawner;
            _events = events;
            _run = run;
            _begin = begin;
            _end = end;
        }

        public void Enter()
        {
            _events.Publish(new TrainingStarted());
            _run(Open());
        }

        public void Leave()
        {
            _end();
            _events.Publish(new TrainingEnded(false));
        }

        private IEnumerator Open()
        {
            yield return _arena.Load(_data.Arena.SceneName, _ => { });
            if (!_arena.Current.IsValid())
            {
                _end();
                _events.Publish(new TrainingEnded(true));
                yield break;
            }

            yield return _assets.Load(new[] { _data.StartingCharacter }, _ => { });
            _begin(_data.Arena, Spawn());
        }

        private IReadOnlyList<SpawnedPlayer> Spawn()
        {
            IReadOnlyList<Transform> points = _spawner.Prepare(_arena.Current);
            var players = new List<SpawnedPlayer>
            {
                new SpawnedPlayer(
                    CreatePlayer("local", "Tu", _data.StartingCharacter, PlayerTeam, 0), PlayerControl.Local,
                    _spawner.Place(_spawner.CreateModel(_data.StartingCharacter), "Tu", points[0]))
            };
            if (_data.Dummies.Count >= points.Count)
                Debug.LogError($"[Arena] {_data.name}: {_data.Dummies.Count} manichini ma solo {points.Count - 1} posti nella scena.");

            foreach (TrainingDummy dummy in _data.Dummies.Take(points.Count - 1))
            {
                int index = players.Count;
                players.Add(new SpawnedPlayer(
                    CreatePlayer($"dummy.{index}", dummy.DisplayName, dummy.Character, DummyTeam, index), PlayerControl.Simulated,
                    _spawner.Place(_assets.Take(_data.DummyPrefab, null), dummy.DisplayName, points[index])));
            }
            return players;
        }

        private static MatchPlayer CreatePlayer(string id, string displayName, CharacterData character, int team, int spawnIndex) =>
            new MatchPlayer(id, displayName, character.Id, team, spawnIndex, 0f, 0f);
    }
}
