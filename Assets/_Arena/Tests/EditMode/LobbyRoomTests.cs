using System;
using System.Linq;
using Arena.Core;
using Arena.Lobby;
using NUnit.Framework;

namespace Arena.Tests
{
    public sealed class LobbyRoomTests
    {
        private static LobbyRoom CreateRoom(int teams, int playersPerTeam, int minPlayers, int joined)
        {
            var rules = new LobbyRules("mode", MatchFormat.Single, teams, playersPerTeam, minPlayers, new[] { "arena", "arena2" }, new[] { "terra", "fuoco" });
            var room = new LobbyRoom(rules, "arena", new Random(1));
            for (int number = 1; number <= joined; number++)
                Assert.AreEqual(LobbyResult.Ok, room.Join("p" + number, "Giocatore " + number));
            return room;
        }

        private static void LockAndReady(LobbyRoom room, params string[] playerIds)
        {
            foreach (string id in playerIds)
            {
                Assert.AreEqual(LobbyResult.Ok, room.LockCharacter(id, "terra"));
                Assert.AreEqual(LobbyResult.Ok, room.SetReady(id, true));
            }
        }

        private static LobbyPlayerView View(LobbyRoom room, string viewer, string player) =>
            room.CreateSnapshot(viewer).Players.Single(view => view.PlayerId == player);

        [Test]
        public void BlindPick_IsHiddenFromOthersUntilLoading()
        {
            LobbyRoom room = CreateRoom(2, 1, 2, 2);
            room.LockCharacter("p1", "fuoco");

            Assert.AreEqual("fuoco", View(room, "p1", "p1").CharacterId);
            Assert.IsNull(View(room, "p2", "p1").CharacterId);
            Assert.IsTrue(View(room, "p2", "p1").HasLockedCharacter);

            room.SetReady("p1", true);
            LockAndReady(room, "p2");

            Assert.AreEqual(LobbyPhase.Loading, room.Phase);
            Assert.AreEqual("fuoco", View(room, "p2", "p1").CharacterId);
        }

        [Test]
        public void RandomCharacter_IsDrawnOnlyWhenLoadingStarts()
        {
            LobbyRoom room = CreateRoom(2, 1, 2, 2);
            Assert.AreEqual(LobbyResult.Ok, room.LockCharacter("p1", RandomCharacter.Id));
            room.SetReady("p1", true);
            Assert.AreEqual(RandomCharacter.Id, View(room, "p1", "p1").CharacterId);
            Assert.IsNull(View(room, "p2", "p1").CharacterId);

            LockAndReady(room, "p2");
            Assert.AreEqual(LobbyPhase.Loading, room.Phase);
            CollectionAssert.Contains(new[] { "terra", "fuoco" }, View(room, "p1", "p1").CharacterId);
            Assert.AreEqual(View(room, "p1", "p1").CharacterId, View(room, "p2", "p1").CharacterId);
        }

        [Test]
        public void LockedCharacter_CannotChangeDuringTheMatch()
        {
            LobbyRoom room = CreateRoom(2, 1, 2, 2);
            LockAndReady(room, "p1");
            room.SetReady("p1", false);
            Assert.AreEqual(LobbyResult.CharacterAlreadyLocked, room.LockCharacter("p1", "fuoco"));

            room.SetReady("p1", true);
            LockAndReady(room, "p2");
            Assert.AreEqual(LobbyResult.WrongPhase, room.LockCharacter("p1", "fuoco"));
            room.ReportLoadProgress("p1", 1f);
            room.ReportLoadProgress("p2", 1f);
            Assert.AreEqual(LobbyResult.WrongPhase, room.LockCharacter("p1", "fuoco"));

            Assert.AreEqual(LobbyResult.Ok, room.EndMatch("p1"));
            Assert.AreEqual(LobbyResult.Ok, room.LockCharacter("p1", "fuoco"));
        }

        [Test]
        public void LockedCharacter_CanChangeUntilReady()
        {
            LobbyRoom room = CreateRoom(2, 1, 2, 2);
            Assert.AreEqual(LobbyResult.CharacterNotLocked, room.UnlockCharacter("p1"));
            LockAndReady(room, "p1");
            Assert.AreEqual(LobbyResult.AlreadyReady, room.UnlockCharacter("p1"));

            room.SetReady("p1", false);
            Assert.AreEqual(LobbyResult.Ok, room.UnlockCharacter("p1"));
            Assert.AreEqual(LobbyResult.CharacterNotLocked, room.SetReady("p1", true));
            Assert.AreEqual(LobbyResult.Ok, room.LockCharacter("p1", "fuoco"));
            Assert.AreEqual("fuoco", View(room, "p1", "p1").CharacterId);

            LockAndReady(room, "p2");
            room.SetReady("p1", true);
            Assert.AreEqual(LobbyResult.WrongPhase, room.UnlockCharacter("p1"));
        }

        [Test]
        public void Ready_RequiresLockedCharacter()
        {
            LobbyRoom room = CreateRoom(2, 1, 2, 2);
            Assert.AreEqual(LobbyResult.CharacterNotLocked, room.SetReady("p1", true));
        }

        [Test]
        public void Loading_NeedsMinimumPlayersAndEveryoneReady()
        {
            LobbyRoom room = CreateRoom(6, 1, 3, 2);
            LockAndReady(room, "p1", "p2");
            Assert.AreEqual(LobbyPhase.Gathering, room.Phase);

            room.Join("p3", "Giocatore 3");
            Assert.AreEqual(LobbyPhase.Gathering, room.Phase);
            LockAndReady(room, "p3");
            Assert.AreEqual(LobbyPhase.Loading, room.Phase);
        }

        [Test]
        public void Barrier_OpensOnlyWhenEveryoneIsAtFullProgress()
        {
            LobbyRoom room = CreateRoom(2, 1, 2, 2);
            LockAndReady(room, "p1", "p2");

            room.ReportLoadProgress("p1", 1f);
            room.ReportLoadProgress("p2", 0.99f);
            Assert.AreEqual(LobbyPhase.Loading, room.Phase);

            room.ReportLoadProgress("p2", 0.2f);
            Assert.AreEqual(0.99f, View(room, "p1", "p2").LoadProgress, "il progresso non torna indietro");

            room.ReportLoadProgress("p2", 1f);
            Assert.AreEqual(LobbyPhase.InMatch, room.Phase);
        }

        [Test]
        public void LeavingWhileLoading_DoesNotBlockTheOthers()
        {
            LobbyRoom room = CreateRoom(2, 2, 4, 4);
            LockAndReady(room, "p1", "p2", "p3", "p4");
            foreach (string id in new[] { "p1", "p2", "p3" }) room.ReportLoadProgress(id, 1f);

            room.Leave("p4");

            Assert.AreEqual(LobbyPhase.InMatch, room.Phase);
        }

        [Test]
        public void LastTeamStanding_ReturnsToLobby()
        {
            LobbyRoom room = CreateRoom(2, 1, 2, 2);
            LockAndReady(room, "p1", "p2");

            room.Leave("p2");

            Assert.AreEqual(LobbyPhase.Gathering, room.Phase);
            Assert.IsFalse(View(room, "p1", "p1").HasLockedCharacter);
        }

        [Test]
        public void Teams_AreFilledEvenlyAndRoomHasALimit()
        {
            LobbyRoom room = CreateRoom(2, 2, 4, 4);
            CollectionAssert.AreEqual(new[] { 0, 1, 0, 1 }, room.CreateSnapshot("p1").Players.Select(player => player.Team));
            Assert.AreEqual(LobbyResult.RoomFull, room.Join("p5", "Giocatore 5"));
        }

        [Test]
        public void OnlyHost_SelectsArena_AndHostPassesOnLeave()
        {
            LobbyRoom room = CreateRoom(2, 1, 2, 2);
            Assert.AreEqual(LobbyResult.HostOnly, room.SelectArena("p2", "arena2"));
            Assert.AreEqual(LobbyResult.UnknownArena, room.SelectArena("p1", "altrove"));

            room.Leave("p1");

            Assert.AreEqual(LobbyResult.Ok, room.SelectArena("p2", "arena2"));
            Assert.AreEqual("arena2", room.CreateSnapshot("p2").ArenaId);
        }
    }
}
