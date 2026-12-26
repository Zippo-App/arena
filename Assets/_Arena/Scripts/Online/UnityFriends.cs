using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Arena.Core;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Friends;
using Unity.Services.Friends.Exceptions;
using Unity.Services.Friends.Models;
using Unity.Services.Friends.Notifications;
using UnityEngine;
using UnityEngine.Scripting;

namespace Arena.Online
{
    /// <summary>Names and friendships through Unity Authentication and Unity Friends.</summary>
    public sealed class UnityFriends : IFriendsBackend, IDisposable
    {
        /// <summary>For who has never chosen a name. The service adds the number.</summary>
        private const string FirstName = "Giocatore";

        /// <summary>What friends see of this player. The field names travel between machines.</summary>
        [Preserve]
        public sealed class ActivityMessage
        {
            [Preserve] public ActivityMessage() { }
            [Preserve] public int activity;
        }

        [Preserve]
        public sealed class InviteMessage
        {
            [Preserve] public InviteMessage() { }
            [Preserve] public string room;
        }

        private readonly OnlineAccount _account;
        private bool _isListening;

        public UnityFriends(OnlineAccount account) => _account = account;

        public event Action Changed;
        public event Action<string, string> InviteReceived;

        public IReadOnlyList<FriendView> Friends => _isListening
            ? FriendsService.Instance.Friends.Select(friend => new FriendView(friend.Member.Id, NameOf(friend), ActivityOf(friend))).ToList()
            : new List<FriendView>();

        public IReadOnlyList<FriendRequestView> Incoming => _isListening
            ? RequestsOf(FriendsService.Instance.IncomingFriendRequests)
            : new List<FriendRequestView>();

        public IReadOnlyList<FriendRequestView> Outgoing => _isListening
            ? RequestsOf(FriendsService.Instance.OutgoingFriendRequests)
            : new List<FriendRequestView>();

        public Task<string> ConnectAsync() => Guard(async () =>
        {
            await _account.SignInOnce();
            string name = await AuthenticationService.Instance.GetPlayerNameAsync(false);
            if (string.IsNullOrEmpty(name)) name = await AuthenticationService.Instance.UpdatePlayerNameAsync(FirstName);
            await FriendsService.Instance.InitializeAsync();
            if (!_isListening)
            {
                _isListening = true;
                FriendsService.Instance.RelationshipAdded += OnRelationshipAdded;
                FriendsService.Instance.RelationshipDeleted += OnRelationshipDeleted;
                FriendsService.Instance.PresenceUpdated += OnPresenceUpdated;
                FriendsService.Instance.MessageReceived += OnMessageReceived;
            }
            return name;
        });

        public Task<string> RenameAsync(string name) => Guard(() => AuthenticationService.Instance.UpdatePlayerNameAsync(name));
        public Task AddAsync(string wholeName) => Guard(() => FriendsService.Instance.AddFriendByNameAsync(wholeName));
        /// <summary>Asking for the friendship of who already asked for it accepts their request.</summary>
        public Task AcceptAsync(string playerId) => Guard(() => FriendsService.Instance.AddFriendAsync(playerId));
        public Task DeclineAsync(string playerId) => Guard(() => FriendsService.Instance.DeleteIncomingFriendRequestAsync(playerId));
        public Task CancelRequestAsync(string playerId) => Guard(() => FriendsService.Instance.DeleteOutgoingFriendRequestAsync(playerId));
        public Task RemoveAsync(string playerId) => Guard(() => FriendsService.Instance.DeleteFriendAsync(playerId));

        public Task ShowActivityAsync(FriendActivity activity) => Guard(() =>
            FriendsService.Instance.SetPresenceAsync(Availability.Online, new ActivityMessage { activity = (int)activity }));

        public Task InviteAsync(string playerId, string roomCode) => Guard(() =>
            FriendsService.Instance.MessageAsync(playerId, new InviteMessage { room = roomCode }));

        public void Dispose()
        {
            if (!_isListening) return;
            _isListening = false;
            FriendsService.Instance.RelationshipAdded -= OnRelationshipAdded;
            FriendsService.Instance.RelationshipDeleted -= OnRelationshipDeleted;
            FriendsService.Instance.PresenceUpdated -= OnPresenceUpdated;
            FriendsService.Instance.MessageReceived -= OnMessageReceived;
        }

        private void OnRelationshipAdded(IRelationshipAddedEvent added) => Changed?.Invoke();
        private void OnRelationshipDeleted(IRelationshipDeletedEvent deleted) => Changed?.Invoke();
        private void OnPresenceUpdated(IPresenceUpdatedEvent updated) => Changed?.Invoke();

        private void OnMessageReceived(IMessageReceivedEvent message)
        {
            string room;
            try
            {
                room = message.GetAs<InviteMessage>()?.room;
            }
            // Written by another machine: anything can be inside.
            catch (Exception error)
            {
                Debug.LogWarning($"[Arena] Messaggio di un amico non riconosciuto: {error.Message}");
                return;
            }
            if (!string.IsNullOrEmpty(room)) InviteReceived?.Invoke(message.UserId, room);
        }

        private static IReadOnlyList<FriendRequestView> RequestsOf(IEnumerable<Relationship> relationships) =>
            relationships.Select(request => new FriendRequestView(request.Member.Id, NameOf(request))).ToList();

        private static string NameOf(Relationship relationship) =>
            string.IsNullOrEmpty(relationship.Member.Profile?.Name) ? "Giocatore senza nome" : relationship.Member.Profile.Name;

        private static FriendActivity ActivityOf(Relationship friend)
        {
            Presence presence = friend.Member.Presence;
            bool isOnline = presence != null && (presence.Availability == Availability.Online
                || presence.Availability == Availability.Busy || presence.Availability == Availability.Away);
            if (!isOnline) return FriendActivity.Offline;
            try
            {
                int activity = presence.GetActivity<ActivityMessage>()?.activity ?? 0;
                return activity == (int)FriendActivity.Lobby || activity == (int)FriendActivity.Match ? (FriendActivity)activity : FriendActivity.Menu;
            }
            // The activity is missing until the friend sends it.
            catch (Exception)
            {
                return FriendActivity.Menu;
            }
        }

        private static Task Guard(Func<Task> request) => Guard(async () =>
        {
            await request();
            return true;
        });

        private static async Task<T> Guard<T>(Func<Task<T>> request)
        {
            try
            {
                return await request();
            }
            catch (Exception error) when (!(error is FriendsException))
            {
                Debug.LogWarning($"[Arena] Richiesta agli amici non riuscita: {error.Message}");
                throw new FriendsException(ReasonOf(error), error);
            }
        }

        private static FriendsResult ReasonOf(Exception error)
        {
            if (error is FriendsServiceException friends)
            {
                switch (friends.ErrorCode)
                {
                    case FriendsErrorCode.UnknownProfileName:
                    case FriendsErrorCode.GetTargetUserFormat:
                        return FriendsResult.PlayerNotFound;
                    case FriendsErrorCode.RelationshipAlreadyExists:
                    case FriendsErrorCode.FriendshipAlreadyExists:
                        return FriendsResult.AlreadyFriends;
                    case FriendsErrorCode.UserTargetingSelf:
                        return FriendsResult.ThatIsYou;
                }
                if (friends.StatusCode == HttpStatusCode.NotFound) return FriendsResult.PlayerNotFound;
                if ((int)friends.StatusCode == 429) return FriendsResult.TooMany;
            }
            return error is RequestFailedException request
                && (request.ErrorCode == CommonErrorCodes.TransportError || request.ErrorCode == CommonErrorCodes.Timeout)
                ? FriendsResult.NotConnected
                : FriendsResult.Failed;
        }
    }
}
