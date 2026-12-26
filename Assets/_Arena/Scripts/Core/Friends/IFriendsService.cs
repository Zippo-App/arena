using System.Collections.Generic;

namespace Arena.Core
{
    public enum FriendsState
    {
        /// <summary>Contacting the online services. After a failure it is tried again by itself.</summary>
        Connecting = 0,
        Ready = 1,
        Unavailable = 2
    }

    /// <summary>What a friend is doing. The numbers travel between machines: they never change.</summary>
    public enum FriendActivity
    {
        Offline = 0,
        Menu = 1,
        Lobby = 2,
        Match = 3
    }

    public enum FriendsResult
    {
        RequestSent = 0,
        InviteSent = 1,
        NameChanged = 2,
        InvalidName = 3,
        /// <summary>To find somebody the whole name is needed, with # and the number.</summary>
        IncompleteName = 4,
        PlayerNotFound = 5,
        AlreadyFriends = 6,
        ThatIsYou = 7,
        FriendAway = 8,
        /// <summary>There is no room with a code to invite somebody to.</summary>
        NoOpenRoom = 9,
        TooMany = 10,
        NotConnected = 11,
        Failed = 12
    }

    public sealed class FriendView
    {
        public FriendView(string id, string name, FriendActivity activity, bool isInvited = false)
        {
            Id = id;
            Name = name;
            Activity = activity;
            IsInvited = isInvited;
        }

        public string Id { get; }
        public string Name { get; }
        public FriendActivity Activity { get; }
        /// <summary>Invited a few seconds ago: they can still answer.</summary>
        public bool IsInvited { get; }
    }

    public readonly struct FriendRequestView
    {
        public FriendRequestView(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }
        public string Name { get; }
    }

    public sealed class FriendsSnapshot
    {
        public FriendsSnapshot(
            FriendsState state, string playerName, IReadOnlyList<FriendView> friends,
            IReadOnlyList<FriendRequestView> incoming, IReadOnlyList<FriendRequestView> outgoing)
        {
            State = state;
            PlayerName = playerName;
            Friends = friends;
            Incoming = incoming;
            Outgoing = outgoing;
        }

        public FriendsState State { get; }
        /// <summary>The whole name of the local player, such as Zippo#12345. Empty until it is known.</summary>
        public string PlayerName { get; }
        /// <summary>First those who are online.</summary>
        public IReadOnlyList<FriendView> Friends { get; }
        public IReadOnlyList<FriendRequestView> Incoming { get; }
        public IReadOnlyList<FriendRequestView> Outgoing { get; }
    }

    /// <summary>
    /// The friends of the local player. Commands return nothing: results arrive as
    /// <see cref="FriendsChanged"/> and <see cref="FriendsAnswered"/>. Without it the game still works with room codes.
    /// </summary>
    public interface IFriendsService
    {
        FriendsSnapshot Current { get; }

        void Rename(string name);
        void Add(string wholeName);
        void Accept(string playerId);
        void Decline(string playerId);
        void CancelRequest(string playerId);
        void Remove(string playerId);
        /// <summary>Asks a friend to enter the room of the local player.</summary>
        void Invite(string playerId);
        /// <summary>Answers the invite of the last <see cref="InviteChanged"/>.</summary>
        void AnswerInvite(bool accept);
    }

    public readonly struct FriendsChanged : IGameEvent
    {
        public FriendsChanged(FriendsSnapshot snapshot) => Snapshot = snapshot;

        public FriendsSnapshot Snapshot { get; }
    }

    public readonly struct FriendsAnswered : IGameEvent
    {
        public FriendsAnswered(FriendsResult result) => Result = result;

        public FriendsResult Result { get; }
    }

    public readonly struct InviteChanged : IGameEvent
    {
        public InviteChanged(string friendName) => FriendName = friendName;

        /// <summary>Who is inviting the local player, or null when there is nothing to answer.</summary>
        public string FriendName { get; }
    }
}
