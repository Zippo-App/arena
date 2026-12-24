using System.Collections.Generic;
using System.Linq;

namespace Arena.Core
{
    public enum LobbyPhase
    {
        /// <summary>Players join, pick in secret and get ready.</summary>
        Gathering = 0,
        /// <summary>Picks are revealed; everyone loads until the barrier opens.</summary>
        Loading = 1,
        InMatch = 2
    }

    /// <summary>What one viewer is allowed to know about a player.</summary>
    public sealed class LobbyPlayerView
    {
        public LobbyPlayerView(
            string playerId, string displayName, int team, bool isHost, bool isLocal,
            bool hasLockedCharacter, string characterId, bool isReady, float loadProgress)
        {
            PlayerId = playerId;
            DisplayName = displayName;
            Team = team;
            IsHost = isHost;
            IsLocal = isLocal;
            HasLockedCharacter = hasLockedCharacter;
            CharacterId = characterId;
            IsReady = isReady;
            LoadProgress = loadProgress;
        }

        public string PlayerId { get; }
        public string DisplayName { get; }
        public int Team { get; }
        public bool IsHost { get; }
        public bool IsLocal { get; }
        public bool HasLockedCharacter { get; }
        /// <summary>Null while no character is locked, or while the pick is hidden from this viewer.</summary>
        public string CharacterId { get; }
        public bool IsReady { get; }
        /// <summary>From 0 to 1.</summary>
        public float LoadProgress { get; }
    }

    /// <summary>Immutable picture of a room, already filtered for the viewer that receives it.</summary>
    public sealed class LobbySnapshot
    {
        public LobbySnapshot(
            LobbyPhase phase, string roomCode, string modeId, string arenaId,
            int teamCount, int playersPerTeam, int minPlayers, IReadOnlyList<LobbyPlayerView> players)
        {
            Phase = phase;
            RoomCode = roomCode;
            ModeId = modeId;
            ArenaId = arenaId;
            TeamCount = teamCount;
            PlayersPerTeam = playersPerTeam;
            MinPlayers = minPlayers;
            Players = players;
        }

        public LobbyPhase Phase { get; }
        public string RoomCode { get; }
        public string ModeId { get; }
        public string ArenaId { get; }
        public int TeamCount { get; }
        public int PlayersPerTeam { get; }
        public int MinPlayers { get; }
        public int MaxPlayers => TeamCount * PlayersPerTeam;
        public IReadOnlyList<LobbyPlayerView> Players { get; }
        public LobbyPlayerView LocalPlayer => Players.FirstOrDefault(player => player.IsLocal);
    }
}
