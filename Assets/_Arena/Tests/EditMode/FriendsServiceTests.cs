using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Arena.Core;
using Arena.Data;
using Arena.Lobby;
using NUnit.Framework;
using UnityEditor;

namespace Arena.Tests
{
    /// <summary>Two players on the same fake services: friendship, invites and what happens without them.</summary>
    public sealed class FriendsServiceTests
    {
        private const float Frame = 0.05f;
        private const string HostName = "Zippo#12345";
        private const string FriendName = "Luna#54321";

        private sealed class FakeFriends : IFriendsBackend
        {
            private readonly string _id;
            private string _name;

            public FakeFriends(string id, string name)
            {
                _id = id;
                _name = name;
            }

            public FakeFriends Other;
            public FriendsResult? Failure;
            public FriendActivity Shown;
            public List<string> Sent = new List<string>();
            public List<FriendView> List = new List<FriendView>();
            public List<FriendRequestView> Requests = new List<FriendRequestView>();

            public event Action Changed;
            public event Action<string, string> InviteReceived;

            public IReadOnlyList<FriendView> Friends => List;
            public IReadOnlyList<FriendRequestView> Incoming => Requests;
            public IReadOnlyList<FriendRequestView> Outgoing => new List<FriendRequestView>();

            public Task<string> ConnectAsync() => Answer(() => { }, () => _name);
            public Task<string> RenameAsync(string name) => Answer(() => _name = name + "#777", () => _name);
            public Task AddAsync(string wholeName) => Answer(() => Other.Requests.Add(new FriendRequestView(_id, _name)), () => "");

            public Task AcceptAsync(string playerId) => Answer(() =>
            {
                Requests.Clear();
                Befriend();
            }, () => "");

            public Task DeclineAsync(string playerId) => Answer(Requests.Clear, () => "");
            public Task CancelRequestAsync(string playerId) => Answer(() => { }, () => "");
            public Task RemoveAsync(string playerId) => Answer(List.Clear, () => "");

            public Task ShowActivityAsync(FriendActivity activity) => Answer(() =>
            {
                Shown = activity;
                if (Other.List.Count > 0) Other.List[0] = new FriendView(_id, _name, activity);
                Other.Changed?.Invoke();
            }, () => "");

            public Task InviteAsync(string playerId, string roomCode) => Answer(() =>
            {
                Sent.Add(roomCode);
                Other.Receive(_id, roomCode);
            }, () => "");

            public void Receive(string sender, string code) => InviteReceived?.Invoke(sender, code);

            public void Befriend()
            {
                List.Add(new FriendView(Other._id, Other._name, Other.Shown));
                Other.List.Add(new FriendView(_id, _name, Shown));
            }

            private Task<string> Answer(Action act, Func<string> result)
            {
                if (Failure.HasValue) return Task.FromException<string>(new FriendsException(Failure.Value, null));
                act();
                return Task.FromResult(result());
            }
        }

        private sealed class Machine
        {
            public Machine(GameCatalog catalog, IRoomConnector network, FakeFriends backend, int seed)
            {
                Backend = backend;
                Lobby = new LobbyService(catalog, Events, network, new Random(seed));
                Friends = new FriendsService(Lobby, backend, Events);
                Events.Subscribe<FriendsAnswered>(answered => Answers.Add(answered.Result));
                Events.Subscribe<InviteChanged>(change => Invite = change.FriendName);
                Events.Subscribe<FriendsChanged>(change => Lobby.PlayerName = PlayerName.ShortOf(change.Snapshot.PlayerName));
            }

            public EventBus Events { get; } = new EventBus();
            public FakeFriends Backend { get; }
            public LobbyService Lobby { get; }
            public FriendsService Friends { get; }
            public List<FriendsResult> Answers { get; } = new List<FriendsResult>();
            public string Invite { get; private set; }
        }

        private LoopbackNetwork _network;
        private Machine _host;
        private Machine _friend;

        [SetUp]
        public void SetUp()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            _network = new LoopbackNetwork();
            var first = new FakeFriends("a", HostName);
            var second = new FakeFriends("b", FriendName) { Other = first };
            first.Other = second;
            _host = new Machine(catalog, _network, first, 1);
            _friend = new Machine(catalog, _network, second, 2);
        }

        [Test]
        public void Request_BecomesAFriendshipWhenAccepted()
        {
            Run(0.2f);
            _host.Friends.Add(FriendName);
            Run(0.2f);
            CollectionAssert.AreEqual(new[] { FriendsResult.RequestSent }, _host.Answers);

            _friend.Friends.Accept("a");
            Run(0.2f);
            Assert.AreEqual(HostName, _friend.Friends.Current.Friends.Single().Name);
            Assert.IsEmpty(_friend.Friends.Current.Incoming);
        }

        [TestCase("Luna", FriendsResult.IncompleteName)]
        [TestCase("Luna#", FriendsResult.IncompleteName)]
        [TestCase("", FriendsResult.IncompleteName)]
        [TestCase("zippo#12345", FriendsResult.ThatIsYou)]
        [TestCase(" Luna#54321 ", FriendsResult.AlreadyFriends)]
        public void WrongName_IsExplainedWithoutAskingTheService(string name, FriendsResult expected)
        {
            BecomeFriends();
            _host.Friends.Add(name);
            CollectionAssert.AreEqual(new[] { expected }, _host.Answers);
        }

        [Test]
        public void InvitedFriend_EntersTheRoomWithTheChosenNames()
        {
            BecomeFriends();
            Host();
            _host.Friends.Invite("b");
            Run(0.2f);
            Assert.AreEqual("Zippo", _friend.Invite);
            Assert.IsTrue(_host.Friends.Current.Friends[0].IsInvited);
            CollectionAssert.AreEqual(new[] { FriendsResult.InviteSent }, _host.Answers);

            _friend.Friends.AnswerInvite(true);
            Run(1f);
            Assert.IsNull(_friend.Invite);
            Assert.AreEqual(LoopbackNetwork.Code, _friend.Lobby.Current.RoomCode);
            CollectionAssert.AreEqual(new[] { "Zippo", "Luna" }, _friend.Lobby.Current.Players.Select(player => player.DisplayName));
            Assert.AreEqual(FriendActivity.Lobby, _host.Friends.Current.Friends[0].Activity);
        }

        [Test]
        public void Invite_IsNotSentTwiceInARow()
        {
            BecomeFriends();
            Host();
            _host.Friends.Invite("b");
            _host.Friends.Invite("b");
            Run(0.2f);
            Assert.AreEqual(1, _host.Backend.Sent.Count);

            Run(FriendsService.SecondsBetweenInvites + 1f);
            Assert.IsFalse(_host.Friends.Current.Friends[0].IsInvited);
            _host.Friends.Invite("b");
            Run(0.2f);
            Assert.AreEqual(2, _host.Backend.Sent.Count);
        }

        [Test]
        public void Invite_NeedsARoomWithACode()
        {
            BecomeFriends();
            _host.Friends.Invite("b");
            CollectionAssert.AreEqual(new[] { FriendsResult.NoOpenRoom }, _host.Answers);
            Assert.IsEmpty(_host.Backend.Sent);
        }

        [Test]
        public void OldInvite_Disappears()
        {
            BecomeFriends();
            _friend.Backend.Receive("a", LoopbackNetwork.Code);
            Run(1f);
            Assert.AreEqual("Zippo", _friend.Invite);
            Run(FriendsService.InviteSeconds);
            Assert.IsNull(_friend.Invite);
        }

        [Test]
        public void InviteDuringTraining_WaitsForTheEnd()
        {
            BecomeFriends();
            _friend.Events.Publish(new TrainingStarted());
            _friend.Backend.Receive("a", LoopbackNetwork.Code);
            Run(1f);
            Assert.IsNull(_friend.Invite);
            _friend.Friends.AnswerInvite(true);
            Assert.IsNull(_friend.Lobby.Current);

            _friend.Events.Publish(new TrainingEnded(false));
            Assert.AreEqual("Zippo", _friend.Invite);
        }

        [TestCase("sconosciuto", LoopbackNetwork.Code)]
        [TestCase("a", "../..")]
        [TestCase("a", "")]
        public void StrangeInvite_IsIgnored(string sender, string code)
        {
            BecomeFriends();
            _friend.Backend.Receive(sender, code);
            Run(0.2f);
            Assert.IsNull(_friend.Invite);
        }

        [Test]
        public void WithoutTheService_RoomCodesStillWorkAndItIsTriedAgain()
        {
            _host.Backend.Failure = _friend.Backend.Failure = FriendsResult.NotConnected;
            Host();
            Assert.AreEqual(FriendsState.Unavailable, _host.Friends.Current.State);
            _host.Friends.Invite("b");
            _friend.Lobby.JoinRoom(LoopbackNetwork.Code);
            Run(1f);
            CollectionAssert.AreEqual(
                new[] { "Giocatore 1", "Giocatore 2" }, _friend.Lobby.Current.Players.Select(player => player.DisplayName));

            _host.Backend.Failure = null;
            Run(40f);
            Assert.AreEqual(FriendsState.Ready, _host.Friends.Current.State);
        }

        [Test]
        public void Rename_ChecksTheNameAndKeepsTheNewNumber()
        {
            Run(0.2f);
            _host.Friends.Rename("a b");
            _host.Friends.Rename("Zippo");
            _host.Friends.Rename("Lampo");
            Run(0.2f);
            CollectionAssert.AreEqual(new[] { FriendsResult.InvalidName, FriendsResult.NameChanged }, _host.Answers);
            Assert.AreEqual("Lampo#777", _host.Friends.Current.PlayerName);
        }

        private void BecomeFriends()
        {
            Run(0.2f);
            _host.Backend.Befriend();
            Run(0.2f);
        }

        private void Host()
        {
            _host.Lobby.CreateRoom("mode.1v1", "arena.elementale", MatchFormat.Single);
            Run(0.3f);
            Assert.AreEqual(RoomAccess.Open, _host.Lobby.Current.Access);
        }

        private void Run(float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Frame)
            {
                _network.Advance(Frame);
                foreach (Machine machine in new[] { _host, _friend })
                {
                    machine.Lobby.Tick(Frame);
                    machine.Friends.Tick(Frame);
                }
            }
        }
    }
}
