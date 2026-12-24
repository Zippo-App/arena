using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Error;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;

namespace Arena.Online
{
    /// <summary>A connection through Unity Relay, based on the Unity Transport package.</summary>
    internal sealed class RelayLink : INetworkLink
    {
        private const int ConnectAttempts = 15;
        /// <summary>Longer than the pauses that loading an arena can cause.</summary>
        private const int DisconnectTimeoutMilliseconds = 20000;

        private sealed class Peer
        {
            public NetworkConnection Connection;
            /// <summary>Reliable messages that did not fit yet: the transport limits how many are travelling.</summary>
            public readonly Queue<byte[]> Waiting = new Queue<byte[]>();
        }

        private readonly Dictionary<int, Peer> _peers = new Dictionary<int, Peer>();
        private readonly NetworkPipeline _reliable;
        private readonly bool _isHost;
        private NetworkDriver _driver;
        private int _nextPeer;
        private bool _isClosed;

        private RelayLink(RelayServerData server, bool isHost)
        {
            _isHost = isHost;
            var settings = new NetworkSettings();
            settings.WithRelayParameters(ref server);
            settings.WithNetworkConfigParameters(
                maxConnectAttempts: ConnectAttempts, disconnectTimeoutMS: DisconnectTimeoutMilliseconds);
            _driver = NetworkDriver.Create(settings);
            _reliable = _driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));
        }

        public event Action<int> PeerConnected;
        public event Action<int> PeerDisconnected;
        public event Action<int, byte[]> Received;

        public static RelayLink Host(RelayServerData server)
        {
            var link = new RelayLink(server, true);
            if (link._driver.Bind(NetworkEndpoint.AnyIpv4) == 0 && link._driver.Listen() == 0) return link;

            link.Close();
            throw new InvalidOperationException("porta di rete non disponibile");
        }

        public static RelayLink Join(RelayServerData server)
        {
            var link = new RelayLink(server, false);
            link.Add(link._driver.Connect(server.Endpoint));
            return link;
        }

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
                PeerConnected?.Invoke(Add(connection));
            }

            while (!_isClosed)
            {
                NetworkEvent.Type type = _driver.PopEvent(out NetworkConnection connection, out DataStreamReader reader);
                if (type == NetworkEvent.Type.Empty) break;
                Handle(type, connection, reader);
            }

            if (!_isClosed) SendWaiting();
        }

        public void Close()
        {
            if (_isClosed) return;
            _isClosed = true;
            foreach (Peer peer in _peers.Values) _driver.Disconnect(peer.Connection);
            // Sends the goodbye, so the others do not have to wait for the timeout.
            _driver.ScheduleUpdate().Complete();
            _driver.Dispose();
            _peers.Clear();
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
                    _peers.Remove(peer);
                    PeerDisconnected?.Invoke(peer);
                    break;
            }
        }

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
            // Other errors mean that the connection is closing: a Disconnect event follows.
            return result != (int)StatusCode.NetworkSendQueueFull;
        }
    }
}
