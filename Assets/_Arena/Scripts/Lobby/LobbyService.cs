using System;
using System.Linq;
using Arena.Core;
using Arena.Data;

namespace Arena.Lobby
{
    /// <summary>
    /// The lobby seen by the rest of the game. The player is in at most one room,
    /// either as its host or as a guest of another machine.
    /// </summary>
    public sealed class LobbyService : ILobbyService, IMatchChannel, IDisposable
    {
        private readonly GameCatalog _catalog;
        private readonly IEventBus _events;
        private readonly IRoomConnector _connector;
        private readonly Random _random;
        private IRoomSession _session;

        public LobbyService(GameCatalog catalog, IEventBus events, IRoomConnector connector, Random random)
        {
            _catalog = catalog;
            _events = events;
            _connector = connector;
            _random = random;
        }

        public event Action<string, PacketReader> MatchMessageReceived;

        public LobbySnapshot Current { get; private set; }

        /// <summary>The name the others see, from the next room on. When it is empty the room gives one.</summary>
        public string PlayerName { get; set; } = "";

        public void CreateRoom(string modeId, string arenaId, MatchFormat format)
        {
            if (!_catalog.TryGetMode(modeId, out ModeData mode))
                throw new ArgumentException($"Modalità '{modeId}' inesistente");

            var rules = new LobbyRules(
                mode.Id, format, mode.TeamCount, mode.PlayersPerTeam, mode.MinPlayers,
                _catalog.Arenas.Where(arena => arena.Supports(mode)).Select(arena => arena.Id),
                _catalog.Characters.Select(character => character.Id));
            Enter(new HostSession(new LobbyRoom(rules, arenaId, _random), rules, _connector, _catalog.DataVersion, PlayerName, _random));
        }

        public void JoinRoom(string roomCode)
        {
            string code = RoomCode.Normalize(roomCode);
            if (RoomCode.IsWellFormed(code)) Enter(new GuestSession(code, _connector, _catalog.DataVersion, PlayerName));
            else Reject(LobbyResult.InvalidCode);
        }

        public void AddSimulatedPlayer() => (_session as HostSession)?.AddSimulatedPlayer();
        public void SelectArena(string arenaId) => _session?.SelectArena(arenaId);
        public void LockCharacter(string characterId) => _session?.LockCharacter(characterId);
        public void UnlockCharacter() => _session?.UnlockCharacter();
        public void SetReady(bool ready) => _session?.SetReady(ready);
        public void ReportLoadProgress(float progress) => _session?.ReportLoadProgress(progress);
        public void EndMatch() => _session?.EndMatch();

        public void Leave()
        {
            if (_session == null) return;
            CloseSession();
            Publish(null);
        }

        public void Tick(float deltaSeconds) => _session?.Tick(deltaSeconds);

        public void SendToHost(byte[] message, bool reliable) => (_session as GuestSession)?.SendMatchMessage(message, reliable);
        public void SendToGuests(byte[] message, bool reliable) => (_session as HostSession)?.SendMatchMessage(null, message, reliable);

        public void SendToGuest(string playerId, byte[] message, bool reliable) =>
            (_session as HostSession)?.SendMatchMessage(playerId, message, reliable);

        public void Dispose() => CloseSession();

        private void Enter(IRoomSession session)
        {
            CloseSession();
            _session = session;
            session.Changed += Publish;
            session.Rejected += Reject;
            session.Ended += OnEnded;
            session.MatchMessageReceived += (playerId, message) => MatchMessageReceived?.Invoke(playerId, message);
            session.Start();
        }

        private void CloseSession()
        {
            IRoomSession session = _session;
            _session = null;
            if (session == null) return;

            // Nothing that is still in progress can reach the game any more.
            session.Changed -= Publish;
            session.Rejected -= Reject;
            session.Ended -= OnEnded;
            session.Close();
        }

        private void OnEnded(LobbyResult reason)
        {
            CloseSession();
            if (Current != null) Publish(null);
            Reject(reason);
        }

        private void Publish(LobbySnapshot snapshot)
        {
            Current = snapshot;
            _events.Publish(new LobbyChanged(snapshot));
        }

        private void Reject(LobbyResult reason) => _events.Publish(new LobbyCommandRejected(reason));
    }
}
