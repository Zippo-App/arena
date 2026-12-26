using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;

namespace Arena.Lobby
{
    /// <summary>
    /// The room of the local player. It works at once with simulated players, while the online
    /// services give it a code that lets other machines in.
    /// </summary>
    internal sealed class HostSession : IRoomSession
    {
        private const string LocalPlayerId = "host";
        /// <summary>Loading bars move every frame: sending each step would only waste bandwidth.</summary>
        private const float SecondsBetweenSnapshots = 0.1f;

        private readonly LobbyRoom _room;
        private readonly SimulatedPlayers _simulated;
        private readonly int _contentVersion;
        private readonly string _playerName;
        private readonly PendingConnection<HostedRoom> _opening;
        private readonly Dictionary<int, string> _guests = new Dictionary<int, string>();
        private INetworkLink _link;
        private LobbyPhase _sentPhase;
        private bool _guestsAreOutdated;
        private float _secondsSinceSnapshot;
        private int _nextNumber = 1;

        public HostSession(LobbyRoom room, LobbyRules rules, IRoomConnector connector, int contentVersion, string playerName, Random random)
        {
            _room = room;
            _simulated = new SimulatedPlayers(room, rules.CharacterIds, random);
            _contentVersion = contentVersion;
            _playerName = playerName;
            _opening = new PendingConnection<HostedRoom>(
                cancellation => connector.HostAsync(rules.MaxPlayers - 1, cancellation), opened => opened.Link.Close());
        }

        public event Action<LobbySnapshot> Changed;
        public event Action<LobbyResult> Rejected;
        /// <summary>Never raised: the host is the room.</summary>
        public event Action<LobbyResult> Ended
        {
            add { }
            remove { }
        }

        public event Action<string, PacketReader> MatchMessageReceived;

        public void Start() => Execute(_room.Join(LocalPlayerId, NameOr(_playerName)));

        public void AddSimulatedPlayer()
        {
            if (_room.IsFull) Execute(LobbyResult.RoomFull);
            else Execute(_simulated.Add("sim" + _nextNumber, NextName()));
        }

        public void SelectArena(string arenaId) => Execute(_room.SelectArena(LocalPlayerId, arenaId));
        public void LockCharacter(string characterId) => Execute(_room.LockCharacter(LocalPlayerId, characterId));
        public void UnlockCharacter() => Execute(_room.UnlockCharacter(LocalPlayerId));
        public void SetReady(bool ready) => Execute(_room.SetReady(LocalPlayerId, ready));
        public void ReportLoadProgress(float progress) => Execute(_room.ReportLoadProgress(LocalPlayerId, progress));
        public void EndMatch() => Execute(_room.EndMatch(LocalPlayerId));

        public void Tick(float deltaSeconds)
        {
            _opening.Poll(OnOpened, OnOpeningFailed);
            _link?.Tick();
            if (_simulated.Tick(deltaSeconds)) Publish();

            _secondsSinceSnapshot += deltaSeconds;
            if (_guestsAreOutdated && _secondsSinceSnapshot >= SecondsBetweenSnapshots) SendSnapshots();
        }

        public void SendMatchMessage(string playerId, byte[] message, bool reliable)
        {
            if (_guests.Count == 0) return;
            byte[] wrapped = RoomProtocol.WrapMatch(message);
            // A failed send may drop a guest, so the list can change meanwhile.
            foreach (KeyValuePair<int, string> guest in _guests.ToList())
                if (playerId == null || guest.Value == playerId) _link.Send(guest.Key, wrapped, reliable);
        }

        public void Close()
        {
            _opening.Abandon();
            _link?.Close();
            _link = null;
        }

        private void OnOpened(HostedRoom opened)
        {
            _link = opened.Link;
            _link.PeerDisconnected += OnGuestLost;
            _link.Received += OnReceived;
            _link.Lost += OnLinkLost;
            _room.Open(opened.Code);
            Publish();
        }

        private void OnOpeningFailed(LobbyResult reason)
        {
            _room.StayOffline();
            Publish();
            Rejected?.Invoke(reason);
        }

        /// <summary>The room goes on without the guests: showing a code that nobody can use would be worse.</summary>
        private void OnLinkLost()
        {
            foreach (int peer in _guests.Keys.ToList()) OnGuestLost(peer);
            _link.Close();
            _link = null;
            OnOpeningFailed(LobbyResult.CodeExpired);
        }

        private void OnGuestLost(int peer)
        {
            if (!_guests.TryGetValue(peer, out string playerId)) return;
            _guests.Remove(peer);
            Execute(_room.Leave(playerId));
        }

        private void OnReceived(int peer, byte[] data)
        {
            try
            {
                Handle(peer, new PacketReader(data));
            }
            catch (InvalidPacketException)
            {
                OnGuestLost(peer);
                _link?.Disconnect(peer);
            }
        }

        private void Handle(int peer, PacketReader message)
        {
            var kind = message.Enum<RoomMessage>();
            if (!_guests.TryGetValue(peer, out string playerId))
            {
                if (kind != RoomMessage.Hello) throw new InvalidPacketException("il primo messaggio deve essere Hello");
                bool sameVersion = message.Int() == RoomProtocol.Version && message.Int() == _contentVersion;
                // Only the same version is known to send a name.
                Welcome(peer, sameVersion, sameVersion ? message.Text() : "");
                return;
            }

            switch (kind)
            {
                case RoomMessage.LockCharacter:
                    Answer(peer, _room.LockCharacter(playerId, message.Text()));
                    break;
                case RoomMessage.UnlockCharacter:
                    Answer(peer, _room.UnlockCharacter(playerId));
                    break;
                case RoomMessage.SetReady:
                    Answer(peer, _room.SetReady(playerId, message.Bool()));
                    break;
                case RoomMessage.LoadProgress:
                    // Can arrive just after the barrier has opened, which is not a mistake.
                    if (_room.ReportLoadProgress(playerId, message.Float()) == LobbyResult.Ok) Publish();
                    break;
                case RoomMessage.Match:
                    MatchMessageReceived?.Invoke(playerId, message);
                    break;
                default:
                    throw new InvalidPacketException($"messaggio inatteso: {kind}");
            }
        }

        private void Welcome(int peer, bool sameVersion, string name)
        {
            if (!sameVersion)
            {
                Reject(peer, LobbyResult.VersionMismatch);
                return;
            }
            if (_room.Phase != LobbyPhase.Gathering)
            {
                Reject(peer, LobbyResult.MatchInProgress);
                return;
            }

            // A person takes the place of a simulated player.
            if (_room.IsFull && !_simulated.RemoveLast())
            {
                Reject(peer, LobbyResult.RoomFull);
                return;
            }

            string playerId = "guest" + _nextNumber;
            // Removing the simulated player may have been all that the others were waiting for.
            if (_room.Join(playerId, NameOr(name)) == LobbyResult.Ok) _guests.Add(peer, playerId);
            else Reject(peer, LobbyResult.MatchInProgress);
            Publish();
        }

        private void Answer(int peer, LobbyResult result)
        {
            if (result == LobbyResult.Ok) Publish();
            else Reject(peer, result);
        }

        private void Reject(int peer, LobbyResult reason) =>
            _link.Send(peer, RoomProtocol.Begin(RoomMessage.Rejected).Byte((int)reason).ToArray(), true);

        private void Execute(LobbyResult result)
        {
            if (result == LobbyResult.Ok) Publish();
            else Rejected?.Invoke(result);
        }

        private void Publish()
        {
            _guestsAreOutdated = true;
            // Guests must learn about a new phase before any message that belongs to it.
            if (_room.Phase != _sentPhase)
            {
                if (_room.Phase == LobbyPhase.Gathering) _simulated.PlanAgain();
                SendSnapshots();
            }
            Changed?.Invoke(_room.CreateSnapshot(LocalPlayerId));
        }

        private void SendSnapshots()
        {
            _guestsAreOutdated = false;
            _secondsSinceSnapshot = 0f;
            _sentPhase = _room.Phase;
            foreach (KeyValuePair<int, string> guest in _guests.ToList())
                _link.Send(guest.Key, RoomProtocol.Write(_room.CreateSnapshot(guest.Value)), true);
        }

        /// <summary>Another machine wrote the name, so it is checked. The number goes on even when it is not used, because ids need it.</summary>
        private string NameOr(string chosen)
        {
            string numbered = NextName();
            return PlayerName.IsWellFormed(chosen) ? chosen : numbered;
        }

        private string NextName() => "Giocatore " + _nextNumber++;
    }
}
