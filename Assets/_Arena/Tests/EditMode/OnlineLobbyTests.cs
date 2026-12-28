using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using Arena.Lobby;
using NUnit.Framework;
using UnityEditor;

namespace Arena.Tests
{
    /// <summary>Two or more machines in the same room, connected by <see cref="LoopbackNetwork"/>.</summary>
    public sealed class OnlineLobbyTests
    {
        private const float Frame = 0.05f;

        private sealed class Machine
        {
            public Machine(GameCatalog catalog, IRoomConnector network, int seed)
            {
                Events.Subscribe<LobbyCommandRejected>(rejected => Rejections.Add(rejected.Reason));
                Lobby = new LobbyService(catalog, Events, network, new Random(seed));
            }

            public EventBus Events { get; } = new EventBus();
            public LobbyService Lobby { get; }
            public List<LobbyResult> Rejections { get; } = new List<LobbyResult>();
            public LobbySnapshot Room => Lobby.Current;
        }

        private GameCatalog _catalog;
        private LoopbackNetwork _network;
        private List<Machine> _machines;
        private Machine _host;

        [SetUp]
        public void SetUp()
        {
            _catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            _network = new LoopbackNetwork { DelaySeconds = 0.06f, JitterSeconds = 0.03f };
            _machines = new List<Machine>();
            _host = AddMachine();
        }

        [Test]
        public void Guest_EntersWithTheCode()
        {
            HostRoom("mode.1v1");
            Machine guest = Join(" k7rm2p ");

            Assert.AreEqual(LoopbackNetwork.Code, _host.Room.RoomCode);
            Assert.AreEqual(LoopbackNetwork.Code, guest.Room.RoomCode);
            CollectionAssert.AreEqual(new[] { "Giocatore 1", "Giocatore 2" }, guest.Room.Players.Select(player => player.DisplayName));
            Assert.AreEqual("Giocatore 2", guest.Room.LocalPlayer.DisplayName);
            Assert.IsFalse(guest.Room.LocalPlayer.IsHost);
            Assert.AreEqual(2, guest.Room.Players.Select(player => player.Team).Distinct().Count());
        }

        [Test]
        public void HiddenPick_NeverReachesTheOtherMachine()
        {
            HostRoom("mode.1v1");
            Machine guest = Join();
            guest.Events.Subscribe<LobbyChanged>(change =>
            {
                if (change.Snapshot.Phase == LobbyPhase.Gathering)
                    Assert.IsTrue(change.Snapshot.Players.All(player => player.IsLocal || player.CharacterId == null));
            });

            _host.Lobby.LockCharacter("terra");
            guest.Lobby.LockCharacter("fuoco");
            Run(1f);

            Assert.IsTrue(guest.Room.Players[0].HasLockedCharacter);
            Assert.AreEqual("fuoco", guest.Room.LocalPlayer.CharacterId);
        }

        [Test]
        public void Match_StartsOnlyWhenEveryMachineHasLoaded()
        {
            HostRoom("mode.1v1");
            Machine guest = Join();
            GetReady(_host, "terra");
            GetReady(guest, "fuoco");
            Run(1f);
            Assert.AreEqual(LobbyPhase.Loading, guest.Room.Phase);
            Assert.AreEqual("terra", guest.Room.Players[0].CharacterId);

            _host.Lobby.ReportLoadProgress(1f);
            guest.Lobby.ReportLoadProgress(0.5f);
            Run(1f);
            Assert.AreEqual(0.5f, _host.Room.Players[1].LoadProgress);
            Assert.AreEqual(LobbyPhase.Loading, _host.Room.Phase);

            guest.Lobby.ReportLoadProgress(1f);
            Run(1f);
            Assert.AreEqual(LobbyPhase.InMatch, _host.Room.Phase);
            Assert.AreEqual(LobbyPhase.InMatch, guest.Room.Phase);

            guest.Lobby.EndMatch();
            CollectionAssert.AreEqual(new[] { LobbyResult.HostOnly }, guest.Rejections);
            _host.Lobby.EndMatch();
            Run(1f);
            Assert.AreEqual(LobbyPhase.Gathering, guest.Room.Phase);
            Assert.IsFalse(guest.Room.LocalPlayer.HasLockedCharacter);
        }

        [Test]
        public void RefusedCommand_IsExplainedToTheGuest()
        {
            HostRoom("mode.1v1");
            Machine guest = Join();
            guest.Lobby.SetReady(true);
            Run(1f);
            CollectionAssert.AreEqual(new[] { LobbyResult.CharacterNotLocked }, guest.Rejections);
            Assert.IsEmpty(_host.Rejections);
        }

        [Test]
        public void Person_TakesThePlaceOfASimulatedPlayer()
        {
            HostRoom("mode.1v1");
            _host.Lobby.AddSimulatedPlayer();
            Machine guest = Join();

            Assert.AreEqual(2, _host.Room.Players.Count);
            Assert.IsFalse(_host.Room.Players.Any(player => player.IsSimulated));
            Assert.IsNotNull(guest.Room);

            Machine third = Join();
            Assert.IsNull(third.Room);
            CollectionAssert.AreEqual(new[] { LobbyResult.RoomFull }, third.Rejections);
        }

        [Test]
        public void EnteringDuringTheMatch_IsRefused()
        {
            HostRoom("mode.1v1");
            _host.Lobby.AddSimulatedPlayer();
            GetReady(_host, "terra");
            RunUntil(() => _host.Room.Phase == LobbyPhase.Loading);

            CollectionAssert.AreEqual(new[] { LobbyResult.MatchInProgress }, Join().Rejections);
        }

        [Test]
        public void GuestWhoLeaves_FreesThePlace()
        {
            HostRoom("mode.1v1");
            Machine guest = Join();
            guest.Lobby.Leave();
            Run(1f);

            Assert.IsNull(guest.Room);
            Assert.AreEqual(1, _host.Room.Players.Count);
            Assert.AreEqual(1, _network.OpenLinks);
            Assert.AreEqual(2, Join().Room.Players.Count);
        }

        [Test]
        public void HostWhoLeaves_ClosesTheRoomForEveryone()
        {
            HostRoom("mode.ffa", "arena.seiporte");
            Machine first = Join();
            Machine second = Join();
            _host.Lobby.Leave();
            Run(1f);

            Assert.IsNull(first.Room);
            Assert.IsNull(second.Room);
            CollectionAssert.AreEqual(new[] { LobbyResult.RoomClosed }, first.Rejections);
            Assert.AreEqual(0, _network.OpenLinks);
        }

        [Test]
        public void WrongCode_IsReported()
        {
            HostRoom("mode.1v1");
            CollectionAssert.AreEqual(new[] { LobbyResult.RoomNotFound }, Join("AAAAAA").Rejections);
        }

        [Test]
        public void LeavingWhileConnecting_LeavesNothingOpen()
        {
            _network.Answers = false;
            _host.Lobby.CreateRoom("mode.1v1", "arena.elementale", MatchFormat.Single);
            _host.Lobby.Leave();
            Run(1f);

            Assert.AreEqual(0, _network.OpenLinks);
            Assert.IsNull(_host.Room);
            Assert.IsEmpty(_host.Rejections);
        }

        [Test]
        public void ServicesThatNeverAnswer_DoNotKeepTheGuestWaiting()
        {
            _network.Answers = false;
            Machine guest = Join();
            Assert.IsEmpty(guest.Rejections);
            Run(60f);

            CollectionAssert.AreEqual(new[] { LobbyResult.ConnectionFailed }, guest.Rejections);
            Assert.AreEqual(0, _network.OpenLinks);
        }

        [Test]
        public void HostThatNeverAnswers_DoesNotKeepTheGuestWaiting()
        {
            _network.HostAsync(1, default).Wait();
            Machine guest = Join();
            Assert.IsEmpty(guest.Rejections);
            Run(60f);

            CollectionAssert.AreEqual(new[] { LobbyResult.HostUnreachable }, guest.Rejections);
            Assert.AreEqual(1, _network.OpenLinks, "resta aperto solo il collegamento di chi ospita");
        }

        [Test]
        public void GuestInTheRoom_CanStayForLong()
        {
            HostRoom("mode.1v1");
            Machine guest = Join();
            Run(60f);

            Assert.IsNotNull(guest.Room);
            Assert.IsEmpty(guest.Rejections);
        }

        [Test]
        public void HostDroppedByTheService_StopsShowingTheCode()
        {
            HostRoom("mode.1v1");
            Machine guest = Join();
            _network.DropHost();
            Run(1f);

            Assert.AreEqual(RoomAccess.Offline, _host.Room.Access);
            Assert.AreEqual(1, _host.Room.Players.Count);
            CollectionAssert.AreEqual(new[] { LobbyResult.CodeExpired }, _host.Rejections);
            CollectionAssert.AreEqual(new[] { LobbyResult.RoomClosed }, guest.Rejections);
            Assert.AreEqual(0, _network.OpenLinks);
        }

        [Test]
        public void MalformedMessage_DisconnectsOnlyItsSender()
        {
            HostRoom("mode.ffa", "arena.seiporte");
            Machine good = Join();
            INetworkLink stranger = _network.JoinAsync(LoopbackNetwork.Code, default).Result;
            stranger.Send(0, new byte[] { 99, 1, 2 }, true);
            stranger.Send(0, Array.Empty<byte>(), true);
            Run(1f);

            Assert.AreEqual(2, _host.Room.Players.Count);
            Assert.AreEqual(2, good.Room.Players.Count);
        }

        [Test]
        public void MatchMessages_ReachTheOtherSideWithTheirSender()
        {
            HostRoom("mode.ffa", "arena.seiporte");
            Machine first = Join();
            Machine second = Join();
            string sender = null;
            int received = 0;
            _host.Lobby.MatchMessageReceived += (playerId, message) => sender = playerId + message.Text();
            first.Lobby.MatchMessageReceived += (playerId, message) => received += message.Int();
            second.Lobby.MatchMessageReceived += (playerId, message) => received += message.Int();

            second.Lobby.SendToHost(new PacketWriter().Text("!").ToArray(), true);
            _host.Lobby.SendToGuests(new PacketWriter().Int(1).ToArray(), true);
            _host.Lobby.SendToGuest(first.Room.LocalPlayer.PlayerId, new PacketWriter().Int(10).ToArray(), true);
            Run(1f);

            Assert.AreEqual(second.Room.LocalPlayer.PlayerId + "!", sender);
            Assert.AreEqual(12, received);
        }

        [Test]
        public void Format_ReachesTheGuests()
        {
            _host.Lobby.CreateRoom("mode.1v1", "arena.elementale", new MatchFormat(MatchFormat.Endless, 95));
            Run(0.2f);
            Machine guest = Join();
            Assert.AreEqual(MatchFormat.Endless, guest.Room.Format.BestOf);
            Assert.AreEqual(95, guest.Room.Format.RoundSeconds);
        }

        private Machine AddMachine()
        {
            var machine = new Machine(_catalog, _network, _machines.Count + 1);
            _machines.Add(machine);
            return machine;
        }

        private void HostRoom(string modeId, string arenaId = "arena.elementale")
        {
            _host.Lobby.CreateRoom(modeId, arenaId, MatchFormat.Single);
            Run(0.2f);
            Assert.AreEqual(RoomAccess.Open, _host.Room.Access);
        }

        private Machine Join(string code = LoopbackNetwork.Code)
        {
            Machine guest = AddMachine();
            guest.Lobby.JoinRoom(code);
            Run(1f);
            return guest;
        }

        private static void GetReady(Machine machine, string characterId)
        {
            machine.Lobby.LockCharacter(characterId);
            machine.Lobby.SetReady(true);
        }

        private void Run(float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Frame)
            {
                _network.Advance(Frame);
                foreach (Machine machine in _machines.ToList()) machine.Lobby.Tick(Frame);
            }
        }

        private void RunUntil(Func<bool> condition)
        {
            for (int frame = 0; frame < 400 && !condition(); frame++) Run(Frame);
            Assert.IsTrue(condition(), "condizione non raggiunta");
        }
    }
}
