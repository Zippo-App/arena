using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Error;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using UnityEngine;

namespace Arena.Online
{
    /// <summary>
    /// A connection through Unity Relay, based on the Unity Transport package. It starts with the fastest
    /// protocol and changes to the next one when the relay does not answer. The two sides of a room can
    /// use different protocols.
    /// </summary>
    internal sealed class RelayLink : INetworkLink
    {
        /// <summary>Encrypted UDP, then the secure connection of web pages, which firewalls rarely block.</summary>
        private static readonly string[] Protocols = { "dtls", "wss" };
        /// <summary>How long the relay may take to answer before the next protocol is tried.</summary>
        private const float RelaySeconds = 6f;
        /// <summary>A pause of the game is not time in which the relay could answer.</summary>
        private const float MaxCountedFrame = 0.1f;
        /// <summary>One each second.</summary>
        private const int ConnectAttempts = 15;
        /// <summary>Longer than the pauses that loading an arena can cause.</summary>
        private const int DisconnectTimeoutMilliseconds = 20000;
        /// <summary>
        /// After two silent seconds the transport starts a second encrypted session with the relay. The default is
        /// one ping every three, so a host waiting alone would keep doing that and might miss who enters.
        /// </summary>
        private const int RelayPingMilliseconds = 1000;

        private sealed class Peer
        {
            public NetworkConnection Connection;
            /// <summary>Reliable messages that did not fit yet: the transport limits how many are travelling.</summary>
            public readonly Queue<byte[]> Waiting = new Queue<byte[]>();
        }

        private readonly Dictionary<int, Peer> _peers = new Dictionary<int, Peer>();
        private readonly Func<string, RelayServerData> _serverFor;
        private readonly bool _isHost;
        private NetworkPipeline _reliable;
        private NetworkDriver _driver;
        private int _nextProtocol;
        private float _secondsWaiting;
        private bool _hasReachedRelay;
        private int _nextPeer;
        private bool _isClosed;

        private RelayLink(Func<string, RelayServerData> serverFor, bool isHost)
        {
            _serverFor = serverFor;
            _isHost = isHost;
            if (!OpenNextProtocol()) throw new InvalidOperationException("nessun protocollo di rete disponibile");
        }

        public event Action<int> PeerConnected;
        public event Action<int> PeerDisconnected;
        public event Action<int, byte[]> Received;
        public event Action Lost;

        /// <param name="serverFor">Gives the address of the relay for a protocol.</param>
        public static RelayLink Host(Func<string, RelayServerData> serverFor) => new RelayLink(serverFor, true);

        /// <param name="serverFor">Gives the address of the relay for a protocol.</param>
        public static RelayLink Join(Func<string, RelayServerData> serverFor) => new RelayLink(serverFor, false);

        public void Send(int peer, byte[] data, bool reliable)
        {
            if (_isClosed || !_peers.TryGetValue(peer, out Peer target)) return;

            if (!reliable) TrySend(target, NetworkPipeline.Null, data);
            else if (target.Waiting.Count > 0 || !TrySend(target, _reliable, data)) target.Waiting.Enqueue(data);
        }

        public void Disconnect(int peer)
        {
            if (_isClosed || !_peers.TryGetValue(peer, out Peer target)) return;
            _driver.Disconnect(target.Connection);
            _peers.Remove(peer);
        }

        /// <summary>Any event can make the game close this link, so that is checked after each one.</summary>
        public void Tick()
        {
            if (_isClosed) return;
            _driver.ScheduleUpdate().Complete();

            while (_isHost && !_isClosed)
            {
                NetworkConnection connection = _driver.Accept();
                if (connection == default) break;
                int guest = Add(connection);
                Debug.Log($"[Arena] Ospite {guest} collegato.");
                PeerConnected?.Invoke(guest);
            }

            while (!_isClosed)
            {
                NetworkEvent.Type type = _driver.PopEvent(out NetworkConnection connection, out DataStreamReader reader);
                if (type == NetworkEvent.Type.Empty) break;
                Handle(type, connection, reader);
            }

            if (!_isClosed) SendWaiting();
            if (!_isClosed) WatchRelay();
        }

        public void Close()
        {
            if (_isClosed) return;
            _isClosed = true;
            ReleaseDriver();
        }

        private bool OpenNextProtocol()
        {
            while (_nextProtocol < Protocols.Length)
            {
                ReleaseDriver();
                string protocol = Protocols[_nextProtocol++];
                try
                {
                    Open(_serverFor(protocol));
                    return true;
                }
                catch (Exception error)
                {
                    Debug.LogWarning($"[Arena] Protocollo {protocol} non disponibile: {error.Message}");
                }
            }
            ReleaseDriver();
            return false;
        }

        private void Open(RelayServerData server)
        {
            _secondsWaiting = 0f;
            var settings = new NetworkSettings();
            settings.WithRelayParameters(ref server, RelayPingMilliseconds);
            settings.WithNetworkConfigParameters(
                maxConnectAttempts: ConnectAttempts, disconnectTimeoutMS: DisconnectTimeoutMilliseconds);
            _driver = server.IsWebSocket != 0
                ? NetworkDriver.Create(new WebSocketNetworkInterface(), settings)
                : NetworkDriver.Create(settings);
            _reliable = _driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));

            if (_isHost)
            {
                if (_driver.Bind(NetworkEndpoint.AnyIpv4) != 0 || _driver.Listen() != 0)
                    throw new InvalidOperationException("porta di rete non disponibile");
                return;
            }

            NetworkConnection connection = _driver.Connect(server.Endpoint);
            if (connection == default) throw new InvalidOperationException("collegamento non avviato");
            Add(connection);
        }

        private void ReleaseDriver()
        {
            if (!_driver.IsCreated) return;
            foreach (Peer peer in _peers.Values) _driver.Disconnect(peer.Connection);
            // Sends the goodbye, so the others do not have to wait for the timeout.
            _driver.ScheduleUpdate().Complete();
            _driver.Dispose();
            _driver = default;
            _peers.Clear();
        }

        /// <summary>The transport reports nothing when the relay is missing: it has to be asked.</summary>
        private void WatchRelay()
        {
            RelayConnectionStatus status = _driver.GetRelayConnectionStatus();
            if (status == RelayConnectionStatus.Established)
            {
                if (!_hasReachedRelay) Debug.Log($"[Arena] Relay raggiunto con {Protocols[_nextProtocol - 1]}.");
                _hasReachedRelay = true;
                return;
            }

            _secondsWaiting += Mathf.Min(Time.unscaledDeltaTime, MaxCountedFrame);
            bool isGone = status == RelayConnectionStatus.AllocationInvalid;
            if (!isGone && (_hasReachedRelay || _secondsWaiting < RelaySeconds)) return;

            Debug.LogWarning($"[Arena] Il relay non risponde con {Protocols[_nextProtocol - 1]}.");
            // An allocation that worked and expired is lost for every protocol.
            if (!_hasReachedRelay && OpenNextProtocol()) return;
            _isClosed = true;
            ReleaseDriver();
            Lost?.Invoke();
        }

        private int Add(NetworkConnection connection)
        {
            int id = _nextPeer++;
            _peers.Add(id, new Peer { Connection = connection });
            return id;
        }

        private void Handle(NetworkEvent.Type type, NetworkConnection connection, DataStreamReader reader)
        {
            int peer = _peers.Where(entry => entry.Value.Connection == connection).Select(entry => entry.Key).DefaultIfEmpty(-1).First();
            if (peer < 0) return;

            switch (type)
            {
                case NetworkEvent.Type.Connect:
                    Debug.Log("[Arena] Chi ospita ha risposto.");
                    PeerConnected?.Invoke(peer);
                    break;
                case NetworkEvent.Type.Data:
                    using (var data = new NativeArray<byte>(reader.Length, Allocator.Temp))
                    {
                        reader.ReadBytes(data);
                        Received?.Invoke(peer, data.ToArray());
                    }
                    break;
                case NetworkEvent.Type.Disconnect:
                    // The only trace of why a player could not enter, or fell out of the room.
                    Debug.Log($"[Arena] Collegamento {peer} chiuso: {ReasonIn(reader)}.");
                    _peers.Remove(peer);
                    PeerDisconnected?.Invoke(peer);
                    break;
            }
        }

        /// <summary>The transport puts the reason in the only byte of the event.</summary>
        private static DisconnectReason ReasonIn(DataStreamReader reader) =>
            reader.Length > 0 ? (DisconnectReason)reader.ReadByte() : DisconnectReason.Default;

        private void SendWaiting()
        {
            foreach (Peer peer in _peers.Values)
                while (peer.Waiting.Count > 0 && TrySend(peer, _reliable, peer.Waiting.Peek())) peer.Waiting.Dequeue();
        }

        /// <summary>Returns false when the message has to be sent again later.</summary>
        private bool TrySend(Peer peer, NetworkPipeline pipeline, byte[] data)
        {
            int result = _driver.BeginSend(pipeline, peer.Connection, out DataStreamWriter writer, data.Length);
            if (result == (int)StatusCode.Success)
            {
                using (var bytes = new NativeArray<byte>(data, Allocator.Temp)) writer.WriteBytes(bytes);
                result = _driver.EndSend(writer);
            }
            if (result == (int)StatusCode.NetworkSendQueueFull) return false;
            // Other errors mean that the connection is closing: a Disconnect event follows.
            if (result < 0) Debug.LogWarning($"[Arena] Messaggio di {data.Length} byte non inviato: {(StatusCode)result}.");
            return true;
        }
    }
}
