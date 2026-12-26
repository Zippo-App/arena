using System;
using Arena.Core;

namespace Arena.Lobby
{
    /// <summary>A room on another machine. It sends requests and shows the snapshots of the host.</summary>
    internal sealed class GuestSession : IRoomSession
    {
        private const float MinProgressStep = 0.05f;
        /// <summary>More than the connector and the link need to give up by themselves, whatever goes wrong.</summary>
        private const float MaxSecondsToEnter = 45f;

        private readonly int _contentVersion;
        private readonly string _playerName;
        private readonly PendingConnection<INetworkLink> _joining;
        private INetworkLink _link;
        private int _host;
        private bool _hasEntered;
        private bool _isClosed;
        private float _sentProgress;
        private float _secondsEntering;

        public GuestSession(string code, IRoomConnector connector, int contentVersion, string playerName)
        {
            _contentVersion = contentVersion;
            _playerName = playerName;
            _joining = new PendingConnection<INetworkLink>(
                cancellation => connector.JoinAsync(code, cancellation), link => link.Close());
        }

        public event Action<LobbySnapshot> Changed;
        public event Action<LobbyResult> Rejected;
        public event Action<LobbyResult> Ended;
        public event Action<string, PacketReader> MatchMessageReceived;

        public void Start()
        {
        }

        public void SelectArena(string arenaId) => Rejected?.Invoke(LobbyResult.HostOnly);
        public void LockCharacter(string characterId) => Send(RoomProtocol.Begin(RoomMessage.LockCharacter).Text(characterId));
        public void UnlockCharacter() => Send(RoomProtocol.Begin(RoomMessage.UnlockCharacter));
        public void SetReady(bool ready) => Send(RoomProtocol.Begin(RoomMessage.SetReady).Bool(ready));
        public void EndMatch() => Rejected?.Invoke(LobbyResult.HostOnly);

        public void ReportLoadProgress(float progress)
        {
            bool isWorthSending = progress >= 1f ? _sentProgress < 1f : progress >= _sentProgress + MinProgressStep;
            if (!isWorthSending) return;
            _sentProgress = progress;
            Send(RoomProtocol.Begin(RoomMessage.LoadProgress).Float(progress));
        }

        public void Tick(float deltaSeconds)
        {
            _joining.Poll(OnLinked, reason => Ended?.Invoke(reason));
            _link?.Tick();
            if (_hasEntered || _isClosed) return;

            _secondsEntering += deltaSeconds;
            if (_secondsEntering >= MaxSecondsToEnter)
                Ended?.Invoke(_link == null ? LobbyResult.ConnectionFailed : LobbyResult.HostUnreachable);
        }

        public void SendMatchMessage(byte[] message, bool reliable)
        {
            if (_hasEntered && !_isClosed) _link.Send(_host, RoomProtocol.WrapMatch(message), reliable);
        }

        public void Close()
        {
            _isClosed = true;
            _joining.Abandon();
            _link?.Close();
            _link = null;
        }

        private void OnLinked(INetworkLink link)
        {
            _link = link;
            link.PeerConnected += peer =>
            {
                _host = peer;
                Send(RoomProtocol.Begin(RoomMessage.Hello).Int(RoomProtocol.Version).Int(_contentVersion).Text(_playerName));
            };
            link.PeerDisconnected += _ => Ended?.Invoke(_hasEntered ? LobbyResult.RoomClosed : LobbyResult.HostUnreachable);
            link.Lost += () => Ended?.Invoke(_hasEntered ? LobbyResult.RoomClosed : LobbyResult.ConnectionFailed);
            link.Received += (_, data) => OnReceived(data);
        }

        private void OnReceived(byte[] data)
        {
            // Messages of the same frame can follow the one that made the player leave.
            if (_isClosed) return;
            try
            {
                Handle(new PacketReader(data));
            }
            catch (InvalidPacketException)
            {
                Ended?.Invoke(LobbyResult.ConnectionFailed);
            }
        }

        private void Handle(PacketReader message)
        {
            var kind = message.Enum<RoomMessage>();
            switch (kind)
            {
                case RoomMessage.Snapshot:
                    LobbySnapshot snapshot = RoomProtocol.ReadSnapshot(message);
                    if (snapshot.LocalPlayer == null) throw new InvalidPacketException("manca il giocatore locale");
                    _hasEntered = true;
                    if (snapshot.Phase != LobbyPhase.Loading) _sentProgress = 0f;
                    Changed?.Invoke(snapshot);
                    break;
                case RoomMessage.Rejected:
                    var reason = message.Enum<LobbyResult>();
                    if (_hasEntered) Rejected?.Invoke(reason);
                    else Ended?.Invoke(reason);
                    break;
                case RoomMessage.Match:
                    MatchMessageReceived?.Invoke(null, message);
                    break;
                default:
                    throw new InvalidPacketException($"messaggio inatteso: {kind}");
            }
        }

        private void Send(PacketWriter message)
        {
            if (_link != null) _link.Send(_host, message.ToArray(), true);
        }
    }
}
