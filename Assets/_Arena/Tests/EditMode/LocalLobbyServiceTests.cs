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
    public sealed class LocalLobbyServiceTests
    {
        private const float Frame = 0.1f;
        private const int MaxFrames = 200;

        private EventBus _events;
        private LocalLobbyService _lobby;
        private List<LobbyResult> _rejections;

        [SetUp]
        public void CreateService()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            _events = new EventBus();
            _rejections = new List<LobbyResult>();
            _events.Subscribe<LobbyCommandRejected>(rejected => _rejections.Add(rejected.Reason));
            _lobby = new LocalLobbyService(catalog, _events, "Test", new Random(7));
        }

        [TestCase("mode.1v1", 1)]
        [TestCase("mode.2v2", 3)]
        [TestCase("mode.3v3", 5)]
        [TestCase("mode.ffa", 2)]
        public void SimulatedPlayers_CompleteTheWholeFlow(string modeId, int invited)
        {
            _lobby.CreateRoom(modeId, "arena.elementale");
            for (int count = 0; count < invited; count++) _lobby.Invite();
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
            _lobby.CreateRoom("mode.1v1", "arena.elementale");
            _lobby.Invite();
            _events.Subscribe<LobbyChanged>(change =>
                Assert.IsTrue(change.Snapshot.Players.All(player => player.IsLocal || player.CharacterId == null)));

            TickUntil(() => _lobby.Current.Players[1].IsReady);

            Assert.AreEqual(LobbyPhase.Gathering, _lobby.Current.Phase);
        }

        [Test]
        public void InvitingIntoAFullRoom_IsRejected()
        {
            _lobby.CreateRoom("mode.1v1", "arena.elementale");
            _lobby.Invite();
            _lobby.Invite();

            CollectionAssert.AreEqual(new[] { LobbyResult.RoomFull }, _rejections);
        }

        [TestCase("K7RM2P", LobbyResult.OnlineUnavailable)]
        [TestCase(" k7rm2p ", LobbyResult.OnlineUnavailable)]
        [TestCase("K7RM", LobbyResult.InvalidCode)]
        [TestCase("K7-M2P", LobbyResult.InvalidCode)]
        [TestCase("", LobbyResult.InvalidCode)]
        public void JoiningByCode_IsRejectedOffline(string typed, LobbyResult expected)
        {
            _lobby.JoinRoom(typed);

            CollectionAssert.AreEqual(new[] { expected }, _rejections);
            Assert.IsNull(_lobby.Current);
        }

        [Test]
        public void CreatedRoom_HasAWellFormedCode()
        {
            _lobby.CreateRoom("mode.1v1", "arena.elementale");

            Assert.IsTrue(RoomCode.IsWellFormed(_lobby.Current.RoomCode));
        }

        [Test]
        public void Leaving_PublishesAnEmptyLobby()
        {
            _lobby.CreateRoom("mode.1v1", "arena.elementale");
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
