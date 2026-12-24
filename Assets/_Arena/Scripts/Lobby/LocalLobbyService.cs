using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;

namespace Arena.Lobby
{
    /// <summary>
    /// Offline lobby: the local player hosts and invited players are simulated.
    /// An online service replaces this class and keeps using <see cref="LobbyRoom"/> on the host.
    /// </summary>
    public sealed class LocalLobbyService : ILobbyService
    {
        private const string LocalPlayerId = "local";

        private sealed class SimulatedPlayer
        {
            public string Id;
            public float SecondsToLock;
            public float SecondsToReady;
            public float LoadSeconds;
            public float LoadElapsed;
        }

        private readonly GameCatalog _catalog;
        private readonly IEventBus _events;
        private readonly Random _random;
        private readonly string _playerName;
        private readonly List<SimulatedPlayer> _simulated = new List<SimulatedPlayer>();
        private LobbyRoom _room;
        private int _nextSimulatedNumber;

        public LocalLobbyService(GameCatalog catalog, IEventBus events, string playerName, Random random)
        {
            _catalog = catalog;
            _events = events;
            _playerName = playerName;
            _random = random;
        }

        public LobbySnapshot Current { get; private set; }
        public bool InvitesAreSimulated => true;

        public void CreateRoom(string modeId, string arenaId)
        {
            if (!_catalog.TryGetMode(modeId, out ModeData mode))
                throw new ArgumentException($"Modalità '{modeId}' inesistente");

            var rules = new LobbyRules(
                mode.Id, mode.TeamCount, mode.PlayersPerTeam, mode.MinPlayers,
                _catalog.Arenas.Where(arena => arena.Supports(mode)).Select(arena => arena.Id),
                _catalog.Characters.Select(character => character.Id));

            _room = new LobbyRoom(rules, RoomCode.Create(_random), arenaId);
            _simulated.Clear();
            _nextSimulatedNumber = 1;
            Execute(_room.Join(LocalPlayerId, _playerName));
        }

        /// <summary>Always rejected: an offline game has no other rooms to enter.</summary>
        public void JoinRoom(string roomCode)
        {
            bool wellFormed = RoomCode.IsWellFormed(RoomCode.Normalize(roomCode));
            _events.Publish(new LobbyCommandRejected(wellFormed ? LobbyResult.OnlineUnavailable : LobbyResult.InvalidCode));
        }

        public void Invite()
        {
            if (_room == null) return;

            var player = new SimulatedPlayer { Id = "sim" + _nextSimulatedNumber };
            LobbyResult result = _room.Join(player.Id, "Giocatore " + (_nextSimulatedNumber + 1));
            if (result == LobbyResult.Ok)
            {
                _nextSimulatedNumber++;
                PlanBehaviour(player);
                _simulated.Add(player);
            }
            Execute(result);
        }

        public void SelectArena(string arenaId) => Run(room => room.SelectArena(LocalPlayerId, arenaId));
        public void LockCharacter(string characterId) => Run(room => room.LockCharacter(LocalPlayerId, characterId));
        public void UnlockCharacter() => Run(room => room.UnlockCharacter(LocalPlayerId));
        public void SetReady(bool ready) => Run(room => room.SetReady(LocalPlayerId, ready));
        public void ReportLoadProgress(float progress) => Run(room => room.ReportLoadProgress(LocalPlayerId, progress));

        public void EndMatch()
        {
            Run(room => room.EndMatch(LocalPlayerId));
            foreach (SimulatedPlayer player in _simulated) PlanBehaviour(player);
        }

        public void Leave()
        {
            if (_room == null) return;
            _room = null;
            _simulated.Clear();
            Publish();
        }

        public void Tick(float deltaSeconds)
        {
            if (_room == null) return;

            bool changed = false;
            foreach (SimulatedPlayer player in _simulated)
            {
                if (_room.Phase == LobbyPhase.Gathering) changed |= TickLobby(player, deltaSeconds);
                else if (_room.Phase == LobbyPhase.Loading) changed |= TickLoading(player, deltaSeconds);
            }
            if (changed) Publish();
        }

        private bool TickLobby(SimulatedPlayer player, float deltaSeconds)
        {
            if (player.SecondsToLock > 0f)
            {
                player.SecondsToLock -= deltaSeconds;
                if (player.SecondsToLock > 0f) return false;

                string characterId = _catalog.Characters[_random.Next(_catalog.Characters.Count)].Id;
                return _room.LockCharacter(player.Id, characterId) == LobbyResult.Ok;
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

        private void PlanBehaviour(SimulatedPlayer player)
        {
            player.SecondsToLock = RandomBetween(1f, 3f);
            player.SecondsToReady = RandomBetween(0.5f, 2f);
            player.LoadSeconds = RandomBetween(2f, 5f);
            player.LoadElapsed = 0f;
        }

        private float RandomBetween(float min, float max) => min + (max - min) * (float)_random.NextDouble();

        private void Run(Func<LobbyRoom, LobbyResult> command)
        {
            if (_room != null) Execute(command(_room));
        }

        private void Execute(LobbyResult result)
        {
            if (result == LobbyResult.Ok) Publish();
            else _events.Publish(new LobbyCommandRejected(result));
        }

        private void Publish()
        {
            Current = _room?.CreateSnapshot(LocalPlayerId);
            _events.Publish(new LobbyChanged(Current));
        }
    }
}
