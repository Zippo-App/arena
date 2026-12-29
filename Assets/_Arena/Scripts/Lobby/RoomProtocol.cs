using System.Collections.Generic;
using Arena.Core;

namespace Arena.Lobby
{
    /// <summary>The first byte of every message.</summary>
    internal enum RoomMessage
    {
        // From a guest to the host.
        Hello = 0,
        LockCharacter = 1,
        UnlockCharacter = 2,
        SetReady = 3,
        LoadProgress = 4,
        // From the host to a guest.
        Snapshot = 10,
        Rejected = 11,
        // Both ways. The content belongs to the match.
        Match = 20
    }

    internal static class RoomProtocol
    {
        /// <summary>To increase whenever a message changes, so that different builds do not mix.</summary>
        public const int Version = 13;

        public static PacketWriter Begin(RoomMessage message) => new PacketWriter().Byte((int)message);

        public static byte[] WrapMatch(byte[] content)
        {
            var message = new byte[content.Length + 1];
            message[0] = (byte)RoomMessage.Match;
            content.CopyTo(message, 1);
            return message;
        }

        public static byte[] Write(LobbySnapshot snapshot)
        {
            PacketWriter writer = Begin(RoomMessage.Snapshot)
                .Byte((int)snapshot.Phase)
                .Byte((int)snapshot.Access)
                .Text(snapshot.RoomCode)
                .Text(snapshot.ModeId)
                .Text(snapshot.ArenaId)
                .Byte(snapshot.Format.BestOf)
                .Int(snapshot.Format.RoundSeconds)
                .Byte(snapshot.TeamCount)
                .Byte(snapshot.PlayersPerTeam)
                .Byte(snapshot.MinPlayers)
                .Byte(snapshot.Players.Count);

            foreach (LobbyPlayerView player in snapshot.Players)
            {
                writer.Text(player.PlayerId)
                    .Text(player.DisplayName)
                    .Byte(player.Team)
                    .Bool(player.IsHost)
                    .Bool(player.IsLocal)
                    .Bool(player.IsSimulated)
                    .Bool(player.HasLockedCharacter)
                    .Text(player.CharacterId)
                    .Bool(player.IsReady)
                    .Float(player.LoadProgress);
            }
            return writer.ToArray();
        }

        public static LobbySnapshot ReadSnapshot(PacketReader reader)
        {
            var phase = reader.Enum<LobbyPhase>();
            var access = reader.Enum<RoomAccess>();
            string code = reader.Text();
            string modeId = reader.Text();
            string arenaId = reader.Text();
            MatchFormat format = ReadFormat(reader);
            int teamCount = reader.Byte();
            int playersPerTeam = reader.Byte();
            int minPlayers = reader.Byte();

            var players = new List<LobbyPlayerView>();
            for (int remaining = reader.Byte(); remaining > 0; remaining--)
            {
                players.Add(new LobbyPlayerView(
                    reader.Text(), reader.Text(), reader.Byte(), reader.Bool(), reader.Bool(), reader.Bool(),
                    reader.Bool(), NullIfEmpty(reader.Text()), reader.Bool(), reader.Float()));
            }
            return new LobbySnapshot(phase, access, code, modeId, arenaId, format, teamCount, playersPerTeam, minPlayers, players);
        }

        private static MatchFormat ReadFormat(PacketReader reader)
        {
            int bestOf = reader.Byte();
            int roundSeconds = reader.Int();
            if (!MatchFormat.IsValid(bestOf, roundSeconds)) throw new InvalidPacketException("formato della partita sconosciuto");
            return new MatchFormat(bestOf, roundSeconds);
        }

        private static string NullIfEmpty(string text) => text.Length == 0 ? null : text;
    }
}
