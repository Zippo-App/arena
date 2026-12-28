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
    public sealed class LobbyServiceTests
    {
        private const float Frame = 0.1f;
        private const int MaxFrames = 200;

        private EventBus _events;
        private LobbyService _lobby;
        private List<LobbyResult> _rejections;

        [SetUp]
        public void CreateService()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            _events = new EventBus();
            _rejections = new List<LobbyResult>();
            _events.Subscribe<LobbyCommandRejected>(rejected => _rejections.Add(rejected.Reason));
            _lobby = new LobbyService(catalog, _events, new LoopbackNetwork { Failure = LobbyResult.OnlineUnavailable }, new Random(7));
        }

        [TestCase("mode.1v1", "arena.elementale", 1)]
        [TestCase("mode.2v2", "arena.elementale", 3)]
        [TestCase("mode.3v3", "arena.elementale", 5)]
        [TestCase("mode.ffa", "arena.seiporte", 2)]
        public void SimulatedPlayers_CompleteTheWholeFlow(string modeId, string arenaId, int invited)
        {
            _lobby.CreateRoom(modeId, arenaId, MatchFormat.Single);
            _lobby.Tick(Frame);
            _rejections.Clear();
            for (int count = 0; count < invited; count++) _lobby.AddSimulatedPlayer();
            _lobby.LockCharacter("terra");
            _lobby.SetReady(true);

            TickUntil(() => _lobby.Current.Phase == LobbyPhase.Loading);
            Assert.IsTrue(_lobby.Current.Players.All(player => player.CharacterId != null));

            TickUntil(() => _lobby.Current.Players.Where(player => !player.IsLocal).All(player => player.LoadProgress >= 1f));
            Assert.AreEqual(LobbyPhase.Loading, _lobby.Current.Phase, "la barriera aspetta il giocatore locale");

            _lobby.ReportLoadProgress(1f);
            Assert.AreEqual(LobbyPhase.InMatch, _lobby.Current.Phase);

            _lobby.EndMatch();
            Assert.AreEqual(LobbyPhase.Gathering, _lobby.Current.Phase);
            Assert.IsEmpty(_rejections);
        }

        [Test]
        public void SimulatedPicks_AreNeverVisibleInTheLobby()
        {
            _lobby.CreateRoom("mode.1v1", "arena.elementale", MatchFormat.Single);
            _lobby.AddSimulatedPlayer();
            _events.Subscribe<LobbyChanged>(change =>
                Assert.IsTrue(change.Snapshot.Players.All(player => player.IsLocal || player.CharacterId == null)));

            TickUntil(() => _lobby.Current.Players[1].IsReady);

            Assert.AreEqual(LobbyPhase.Gathering, _lobby.Current.Phase);
        }

        [Test]
        public void InvitingIntoAFullRoom_IsRejected()
        {
            _lobby.CreateRoom("mode.1v1", "arena.elementale", MatchFormat.Single);
            _lobby.AddSimulatedPlayer();
            _lobby.AddSimulatedPlayer();

            CollectionAssert.AreEqual(new[] { LobbyResult.RoomFull }, _rejections);
        }

        [TestCase("K7RM")]
        [TestCase("K7-M2P")]
        [TestCase("")]
        public void JoiningWithAMalformedCode_IsRejected(string typed)
        {
            _lobby.JoinRoom(typed);

            CollectionAssert.AreEqual(new[] { LobbyResult.InvalidCode }, _rejections);
            Assert.IsNull(_lobby.Current);
        }

        [Test]
        public void WithoutOnlineServices_TheRoomStaysUsable()
        {
            _lobby.CreateRoom("mode.1v1", "arena.elementale", MatchFormat.Single);
            Assert.AreEqual(RoomAccess.Opening, _lobby.Current.Access);

            _lobby.Tick(Frame);

            Assert.AreEqual(RoomAccess.Offline, _lobby.Current.Access);
            CollectionAssert.AreEqual(new[] { LobbyResult.OnlineUnavailable }, _rejections);
            _lobby.AddSimulatedPlayer();
            Assert.AreEqual(2, _lobby.Current.Players.Count);
        }

        [Test]
        public void Leaving_PublishesAnEmptyLobby()
        {
            _lobby.CreateRoom("mode.1v1", "arena.elementale", MatchFormat.Single);
            LobbySnapshot last = _lobby.Current;
            _events.Subscribe<LobbyChanged>(change => last = change.Snapshot);

            _lobby.Leave();

            Assert.IsNull(last);
            Assert.IsNull(_lobby.Current);
        }

        private void TickUntil(Func<bool> condition)
        {
            for (int frame = 0; frame < MaxFrames; frame++)
            {
                if (condition()) return;
                _lobby.Tick(Frame);
            }
            Assert.Fail("condizione non raggiunta");
        }
    }
}
