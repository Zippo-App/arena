using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;

namespace Arena.Lobby
{
    /// <summary>Makes the simulated players of a room choose, get ready and load like people do.</summary>
    internal sealed class SimulatedPlayers
    {
        private sealed class SimulatedPlayer
        {
            public string Id;
            public float SecondsToLock;
            public float SecondsToReady;
            public float LoadSeconds;
            public float LoadElapsed;
        }

        private readonly LobbyRoom _room;
        private readonly IReadOnlyList<string> _characterIds;
        private readonly Random _random;
        private readonly List<SimulatedPlayer> _players = new List<SimulatedPlayer>();

        public SimulatedPlayers(LobbyRoom room, IEnumerable<string> characterIds, Random random)
        {
            _room = room;
            _characterIds = characterIds.ToList();
            _random = random;
        }

        public LobbyResult Add(string playerId, string displayName)
        {
            LobbyResult result = _room.Join(playerId, displayName, true);
            if (result != LobbyResult.Ok) return result;

            var player = new SimulatedPlayer { Id = playerId };
            Plan(player);
            _players.Add(player);
            return result;
        }

        /// <summary>Makes room for a person. Returns false when there is nobody to remove.</summary>
        public bool RemoveLast()
        {
            if (_players.Count == 0) return false;
            _room.Leave(_players[_players.Count - 1].Id);
            _players.RemoveAt(_players.Count - 1);
            return true;
        }

        public void PlanAgain()
        {
            foreach (SimulatedPlayer player in _players) Plan(player);
        }

        /// <summary>Returns true when something changed in the room.</summary>
        public bool Tick(float deltaSeconds)
        {
            bool changed = false;
            foreach (SimulatedPlayer player in _players)
            {
                if (_room.Phase == LobbyPhase.Gathering) changed |= TickLobby(player, deltaSeconds);
                else if (_room.Phase == LobbyPhase.Loading) changed |= TickLoading(player, deltaSeconds);
            }
            return changed;
        }

        private bool TickLobby(SimulatedPlayer player, float deltaSeconds)
        {
            if (player.SecondsToLock > 0f)
            {
                player.SecondsToLock -= deltaSeconds;
                return player.SecondsToLock <= 0f
                    && _room.LockCharacter(player.Id, _characterIds[_random.Next(_characterIds.Count)]) == LobbyResult.Ok;
            }

            if (player.SecondsToReady <= 0f) return false;
            player.SecondsToReady -= deltaSeconds;
            return player.SecondsToReady <= 0f && _room.SetReady(player.Id, true) == LobbyResult.Ok;
        }

        private bool TickLoading(SimulatedPlayer player, float deltaSeconds)
        {
            if (player.LoadElapsed >= player.LoadSeconds) return false;
            player.LoadElapsed += deltaSeconds;
            return _room.ReportLoadProgress(player.Id, player.LoadElapsed / player.LoadSeconds) == LobbyResult.Ok;
        }

        private void Plan(SimulatedPlayer player)
        {
            player.SecondsToLock = RandomBetween(1f, 3f);
            player.SecondsToReady = RandomBetween(0.5f, 2f);
            player.LoadSeconds = RandomBetween(2f, 5f);
            player.LoadElapsed = 0f;
        }

        private float RandomBetween(float min, float max) => min + (max - min) * (float)_random.NextDouble();
    }
}
