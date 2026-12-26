using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Arena.Core;

namespace Arena.Lobby
{
    /// <summary>
    /// Friends and invites. An invite is only the room code sent to a friend: who accepts enters
    /// as if they had typed it, so the rules of the room stay in one place.
    /// </summary>
    public sealed class FriendsService : IFriendsService, IDisposable
    {
        /// <summary>For how long an invite can be answered, and how long before sending another to the same friend.</summary>
        public const float InviteSeconds = 60f;
        public const float SecondsBetweenInvites = 10f;
        private const float FirstRetrySeconds = 15f;
        private const float MaxRetrySeconds = 240f;

        private sealed class Operation
        {
            public Task Work;
            public Action Succeeded;
            public Action<FriendsResult> Failed;
        }

        private sealed class ReceivedInvite
        {
            public string SenderId;
            public string SenderName;
            public string RoomCode;
            public float SecondsLeft;
        }

        private readonly ILobbyService _lobby;
        private readonly IFriendsBackend _backend;
        private readonly IEventBus _events;
        private readonly IDisposable[] _subscriptions;
        private readonly List<Operation> _operations = new List<Operation>();
        /// <summary>What happened on other threads, to handle during the next tick.</summary>
        private readonly ConcurrentQueue<Action> _arrivals = new ConcurrentQueue<Action>();
        private readonly Dictionary<string, float> _invited = new Dictionary<string, float>();
        private FriendsState _state = FriendsState.Connecting;
        private string _playerName = "";
        private bool _isConnecting;
        private float _retryIn;
        private float _nextRetry = FirstRetrySeconds;
        private FriendActivity _shownActivity = FriendActivity.Offline;
        private bool _isShowingActivity;
        private bool _isTraining;
        private ReceivedInvite _invite;
        private string _shownInvite;

        public FriendsService(ILobbyService lobby, IFriendsBackend backend, IEventBus events)
        {
            _lobby = lobby;
            _backend = backend;
            _events = events;
            Current = CreateSnapshot();
            _backend.Changed += OnBackendChanged;
            _backend.InviteReceived += OnBackendInvite;
            _subscriptions = new[]
            {
                events.Subscribe<LobbyChanged>(_ => ShowInvite()),
                events.Subscribe<TrainingStarted>(_ => SetTraining(true)),
                events.Subscribe<TrainingEnded>(_ => SetTraining(false))
            };
        }

        public FriendsSnapshot Current { get; private set; }

        private FriendActivity Activity =>
            _isTraining ? FriendActivity.Match
            : _lobby.Current == null ? FriendActivity.Menu
            : _lobby.Current.Phase == LobbyPhase.Gathering ? FriendActivity.Lobby
            : FriendActivity.Match;

        public void Tick(float deltaSeconds)
        {
            Connect(deltaSeconds);
            while (_arrivals.TryDequeue(out Action arrival)) arrival();
            foreach (Operation operation in _operations.Where(item => item.Work.IsCompleted).ToList()) Finish(operation);
            TellActivity();
            Expire(deltaSeconds);
        }

        public void Rename(string name)
        {
            name = (name ?? "").Trim();
            if (!PlayerName.IsWellFormed(name))
            {
                Answer(FriendsResult.InvalidName);
                return;
            }
            // The service gives a new number even for the same name, and friends would have to be told again.
            if (name == PlayerName.ShortOf(_playerName)) return;
            Execute(() =>
            {
                Task<string> renaming = _backend.RenameAsync(name);
                return (renaming, () => _playerName = renaming.Result);
            }, FriendsResult.NameChanged);
        }

        public void Add(string wholeName)
        {
            wholeName = (wholeName ?? "").Trim();
            if (!PlayerName.IsWhole(wholeName)) Answer(FriendsResult.IncompleteName);
            else if (string.Equals(wholeName, _playerName, StringComparison.OrdinalIgnoreCase)) Answer(FriendsResult.ThatIsYou);
            else if (_backend.Friends.Any(friend => string.Equals(friend.Name, wholeName, StringComparison.OrdinalIgnoreCase)))
                Answer(FriendsResult.AlreadyFriends);
            else Execute(() => (_backend.AddAsync(wholeName), null), FriendsResult.RequestSent);
        }

        public void Accept(string playerId) => Execute(() => (_backend.AcceptAsync(playerId), null));
        public void Decline(string playerId) => Execute(() => (_backend.DeclineAsync(playerId), null));
        public void CancelRequest(string playerId) => Execute(() => (_backend.CancelRequestAsync(playerId), null));
        public void Remove(string playerId) => Execute(() => (_backend.RemoveAsync(playerId), null));

        public void Invite(string playerId)
        {
            LobbySnapshot room = _lobby.Current;
            if (_invited.ContainsKey(playerId)) return;
            if (room == null || room.Access != RoomAccess.Open || room.Phase != LobbyPhase.Gathering)
            {
                Answer(FriendsResult.NoOpenRoom);
                return;
            }
            FriendView friend = _backend.Friends.FirstOrDefault(candidate => candidate.Id == playerId);
            if (friend == null || friend.Activity == FriendActivity.Offline || friend.Activity == FriendActivity.Match)
            {
                Answer(FriendsResult.FriendAway);
                return;
            }

            if (_state == FriendsState.Ready) _invited[playerId] = SecondsBetweenInvites;
            Execute(() => (_backend.InviteAsync(playerId, room.RoomCode), null), FriendsResult.InviteSent, () => _invited.Remove(playerId));
        }

        public void AnswerInvite(bool accept)
        {
            ReceivedInvite invite = _invite;
            if (invite == null || _shownInvite == null) return;
            _invite = null;
            ShowInvite();
            if (!accept) return;
            // The old room closes first: if the new one cannot be entered, the home screen tells why.
            _lobby.Leave();
            _lobby.JoinRoom(invite.RoomCode);
        }

        public void Dispose()
        {
            foreach (IDisposable subscription in _subscriptions) subscription.Dispose();
            _backend.Changed -= OnBackendChanged;
            _backend.InviteReceived -= OnBackendInvite;
        }

        private void SetTraining(bool isTraining)
        {
            _isTraining = isTraining;
            ShowInvite();
        }

        private void OnBackendChanged() => _arrivals.Enqueue(Publish);

        private void OnBackendInvite(string senderId, string roomCode) => _arrivals.Enqueue(() => Receive(senderId, roomCode));

        private void Connect(float deltaSeconds)
        {
            if (_state == FriendsState.Ready || _isConnecting) return;
            _retryIn -= deltaSeconds;
            if (_retryIn > 0f) return;

            _isConnecting = true;
            Task<string> connecting = _backend.ConnectAsync();
            _operations.Add(new Operation
            {
                Work = connecting,
                Succeeded = () =>
                {
                    _isConnecting = false;
                    _state = FriendsState.Ready;
                    _playerName = connecting.Result;
                    Publish();
                },
                Failed = _ =>
                {
                    _isConnecting = false;
                    _state = FriendsState.Unavailable;
                    _retryIn = _nextRetry;
                    _nextRetry = Math.Min(_nextRetry * 2f, MaxRetrySeconds);
                    Publish();
                }
            });
        }

        /// <param name="start">Gives the request, and what to do when it succeeds.</param>
        private void Execute(Func<(Task, Action)> start, FriendsResult? success = null, Action failed = null)
        {
            if (_state != FriendsState.Ready)
            {
                Answer(FriendsResult.NotConnected);
                return;
            }

            (Task work, Action succeeded) = start();
            _operations.Add(new Operation
            {
                Work = work,
                Succeeded = () =>
                {
                    succeeded?.Invoke();
                    Publish();
                    if (success.HasValue) Answer(success.Value);
                },
                Failed = reason =>
                {
                    failed?.Invoke();
                    Publish();
                    Answer(reason);
                }
            });
            Publish();
        }

        private void Finish(Operation operation)
        {
            _operations.Remove(operation);
            if (operation.Work.Status == TaskStatus.RanToCompletion) operation.Succeeded();
            else operation.Failed((operation.Work.Exception?.InnerException as FriendsException)?.Reason ?? FriendsResult.Failed);
        }

        /// <summary>One request at a time, always for the latest activity.</summary>
        private void TellActivity()
        {
            FriendActivity activity = Activity;
            if (_state != FriendsState.Ready || _isShowingActivity || activity == _shownActivity) return;
            _isShowingActivity = true;
            _operations.Add(new Operation
            {
                Work = _backend.ShowActivityAsync(activity),
                Succeeded = () => FinishActivity(activity),
                // Not worth a message. It is sent again when the activity changes.
                Failed = _ => FinishActivity(activity)
            });
        }

        private void FinishActivity(FriendActivity activity)
        {
            _isShowingActivity = false;
            _shownActivity = activity;
        }

        private void Receive(string senderId, string roomCode)
        {
            FriendView sender = _backend.Friends.FirstOrDefault(friend => friend.Id == senderId);
            string code = RoomCode.Normalize(roomCode);
            if (sender == null || !RoomCode.IsWellFormed(code)) return;
            // Already in that room.
            if (_lobby.Current != null && _lobby.Current.RoomCode == code) return;
            _invite = new ReceivedInvite { SenderId = senderId, SenderName = PlayerName.ShortOf(sender.Name), RoomCode = code, SecondsLeft = InviteSeconds };
            ShowInvite();
        }

        /// <summary>During a match an invite waits, and disappears if it gets old.</summary>
        private void ShowInvite()
        {
            string name = _invite != null && Activity != FriendActivity.Match ? _invite.SenderName : null;
            if (name == _shownInvite) return;
            _shownInvite = name;
            _events.Publish(new InviteChanged(name));
        }

        private void Expire(float deltaSeconds)
        {
            if (_invite != null)
            {
                _invite.SecondsLeft -= deltaSeconds;
                bool isStillFriend = _backend.Friends.Any(friend => friend.Id == _invite.SenderId);
                if (_invite.SecondsLeft <= 0f || !isStillFriend)
                {
                    _invite = null;
                    ShowInvite();
                }
            }

            if (_invited.Count == 0) return;
            foreach (string playerId in _invited.Keys.ToList()) _invited[playerId] -= deltaSeconds;
            List<string> expired = _invited.Where(entry => entry.Value <= 0f).Select(entry => entry.Key).ToList();
            foreach (string playerId in expired) _invited.Remove(playerId);
            if (expired.Count > 0) Publish();
        }

        private void Publish()
        {
            Current = CreateSnapshot();
            _events.Publish(new FriendsChanged(Current));
        }

        private FriendsSnapshot CreateSnapshot()
        {
            if (_state != FriendsState.Ready)
                return new FriendsSnapshot(_state, _playerName, new FriendView[0], new FriendRequestView[0], new FriendRequestView[0]);
            return new FriendsSnapshot(
                _state, _playerName,
                _backend.Friends
                    .Select(friend => new FriendView(friend.Id, friend.Name, friend.Activity, _invited.ContainsKey(friend.Id)))
                    .OrderBy(friend => friend.Activity == FriendActivity.Offline)
                    .ThenBy(friend => friend.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                _backend.Incoming.ToList(), _backend.Outgoing.ToList());
        }

        private void Answer(FriendsResult result) => _events.Publish(new FriendsAnswered(result));
    }
}
