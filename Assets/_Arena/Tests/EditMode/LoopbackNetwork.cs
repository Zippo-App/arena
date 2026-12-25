using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Arena.Core;

namespace Arena.Tests
{
    /// <summary>
    /// Rooms and connections inside one process, with an optional delay and loss,
    /// to test online play without the internet.
    /// </summary>
    public sealed class LoopbackNetwork : IRoomConnector
    {
        public const string Code = "K7RM2P";

        private readonly Random _random = new Random(3);
        private Link _host;
        private float _time;

        public float DelaySeconds { get; set; }
        public float JitterSeconds { get; set; }
        /// <summary>From 0 to 1. Reliable messages are never lost.</summary>
        public float Loss { get; set; }
        /// <summary>When set, every attempt to connect fails for this reason.</summary>
        public LobbyResult? Failure { get; set; }
        /// <summary>While false, attempts to connect stay pending.</summary>
        public bool Answers { get; set; } = true;
        public int OpenLinks { get; private set; }
        public int BytesSent { get; private set; }

        /// <summary>As if the online service had dropped the machine of the host.</summary>
        public void DropHost() => _host.Drop();

        public void Advance(float seconds) => _time += seconds;

        public async Task<HostedRoom> HostAsync(int maxGuests, CancellationToken cancellation)
        {
            await WaitForAnswer(cancellation);
            _host = new Link(this);
            return new HostedRoom(Code, _host);
        }

        public async Task<INetworkLink> JoinAsync(string code, CancellationToken cancellation)
        {
            await WaitForAnswer(cancellation);
            if (code != Code || _host == null || _host.IsClosed) throw new RoomConnectionException(LobbyResult.RoomNotFound, null);

            var guest = new Link(this);
            guest.ConnectTo(_host);
            return guest;
        }

        private async Task WaitForAnswer(CancellationToken cancellation)
        {
            if (Failure.HasValue) throw new RoomConnectionException(Failure.Value, null);
            if (!Answers) await Task.Delay(Timeout.Infinite, cancellation);
        }

        private sealed class Link : INetworkLink
        {
            private readonly struct Arrival
            {
                public Arrival(float time, Action deliver)
                {
                    Time = time;
                    Deliver = deliver;
                }

                public float Time { get; }
                public Action Deliver { get; }
            }

            private readonly LoopbackNetwork _network;
            private readonly Dictionary<int, Link> _peers = new Dictionary<int, Link>();
            private readonly List<Arrival> _arrivals = new List<Arrival>();
            private float _lastReliableArrival;
            private int _nextPeer = 1;

            public Link(LoopbackNetwork network)
            {
                _network = network;
                _network.OpenLinks++;
            }

            public event Action<int> PeerConnected;
            public event Action<int> PeerDisconnected;
            public event Action<int, byte[]> Received;
            public event Action Lost;

            public bool IsClosed { get; private set; }

            public void ConnectTo(Link host)
            {
                int peer = host._nextPeer++;
                host._peers.Add(peer, this);
                _peers.Add(0, host);
                host.Schedule(true, () => host.PeerConnected?.Invoke(peer));
                Schedule(true, () => PeerConnected?.Invoke(0));
            }

            public void Send(int peer, byte[] data, bool reliable)
            {
                if (!_peers.TryGetValue(peer, out Link target) || target.IsClosed) return;
                _network.BytesSent += data.Length;
                if (!reliable && _network._random.NextDouble() < _network.Loss) return;

                int sender = target.PeerOf(this);
                var copy = (byte[])data.Clone();
                target.Schedule(reliable, () => target.Received?.Invoke(sender, copy));
            }

            public void Disconnect(int peer)
            {
                if (!_peers.TryGetValue(peer, out Link target)) return;
                _peers.Remove(peer);
                target.Lose(this);
            }

            public void Tick()
            {
                foreach (Arrival arrival in _arrivals.Where(item => item.Time <= _network._time).ToList())
                {
                    if (IsClosed) return;
                    _arrivals.Remove(arrival);
                    arrival.Deliver();
                }
            }

            public void Drop() => Schedule(true, () => Lost?.Invoke());

            public void Close()
            {
                if (IsClosed) return;
                IsClosed = true;
                _network.OpenLinks--;
                foreach (Link peer in _peers.Values.ToList()) peer.Lose(this);
                _peers.Clear();
            }

            private void Lose(Link peer)
            {
                if (IsClosed) return;
                int id = PeerOf(peer);
                Schedule(true, () =>
                {
                    if (_peers.Remove(id)) PeerDisconnected?.Invoke(id);
                });
            }

            private int PeerOf(Link link) => _peers.First(entry => entry.Value == link).Key;

            private void Schedule(bool reliable, Action deliver)
            {
                float time = _network._time + _network.DelaySeconds + (float)_network._random.NextDouble() * _network.JitterSeconds;
                if (reliable) time = _lastReliableArrival = Math.Max(time, _lastReliableArrival);
                _arrivals.Add(new Arrival(time, deliver));
            }
        }
    }
}
