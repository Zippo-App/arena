using System;
using System.Threading;
using System.Threading.Tasks;

namespace Arena.Core
{
    /// <summary>
    /// A live connection between machines, whatever technology is behind it.
    /// On the host each peer is a guest. On a guest the only peer is the host.
    /// Events are raised only from inside <see cref="Tick"/>.
    /// </summary>
    public interface INetworkLink
    {
        event Action<int> PeerConnected;
        event Action<int> PeerDisconnected;
        event Action<int, byte[]> Received;
        /// <summary>The online service does not answer this machine, or gave up on it: the link is useless.</summary>
        event Action Lost;

        /// <summary>Reliable messages arrive once and in order. The others are faster but may be lost.</summary>
        void Send(int peer, byte[] data, bool reliable);
        void Disconnect(int peer);
        void Tick();
        /// <summary>Tells the peers and releases everything. No event follows.</summary>
        void Close();
    }

    public sealed class HostedRoom
    {
        public HostedRoom(string code, INetworkLink link)
        {
            Code = code;
            Link = link;
        }

        public string Code { get; }
        public INetworkLink Link { get; }
    }

    /// <summary>
    /// Opens rooms that other machines can reach. Failures are reported as
    /// <see cref="RoomConnectionException"/>. After a cancellation no link is created.
    /// </summary>
    public interface IRoomConnector
    {
        Task<HostedRoom> HostAsync(int maxGuests, CancellationToken cancellation);
        /// <summary>The link is still connecting when it is returned.</summary>
        Task<INetworkLink> JoinAsync(string code, CancellationToken cancellation);
    }

    public sealed class RoomConnectionException : Exception
    {
        public RoomConnectionException(LobbyResult reason, Exception cause) : base(reason.ToString(), cause) => Reason = reason;

        public LobbyResult Reason { get; }
    }

    /// <summary>What a match uses to talk to the other machines in the room.</summary>
    public interface IMatchChannel
    {
        /// <summary>The first argument is the id of the player who sent it, or null when it comes from the host.</summary>
        event Action<string, PacketReader> MatchMessageReceived;

        void SendToHost(byte[] message, bool reliable);
        void SendToGuests(byte[] message, bool reliable);
        void SendToGuest(string playerId, byte[] message, bool reliable);
    }
}
