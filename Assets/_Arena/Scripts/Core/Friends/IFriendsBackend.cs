using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Arena.Core
{
    /// <summary>
    /// The online service that keeps names and friendships. Failures are reported as <see cref="FriendsException"/>.
    /// The events can come from any thread.
    /// </summary>
    public interface IFriendsBackend
    {
        event Action Changed;
        /// <summary>Id of the sender, then the room code.</summary>
        event Action<string, string> InviteReceived;

        IReadOnlyList<FriendView> Friends { get; }
        IReadOnlyList<FriendRequestView> Incoming { get; }
        IReadOnlyList<FriendRequestView> Outgoing { get; }

        /// <summary>Returns the whole name of the local player.</summary>
        Task<string> ConnectAsync();
        Task<string> RenameAsync(string name);
        Task AddAsync(string wholeName);
        Task AcceptAsync(string playerId);
        Task DeclineAsync(string playerId);
        Task CancelRequestAsync(string playerId);
        Task RemoveAsync(string playerId);
        Task ShowActivityAsync(FriendActivity activity);
        Task InviteAsync(string playerId, string roomCode);
    }

    public sealed class FriendsException : Exception
    {
        public FriendsException(FriendsResult reason, Exception cause) : base(reason.ToString(), cause) => Reason = reason;

        public FriendsResult Reason { get; }
    }
}
