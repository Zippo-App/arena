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

    /// <summary>Whether other machines can enter the room.</summary>
    public enum RoomAccess
    {
        /// <summary>Contacting the online services.</summary>
        Opening = 0,
        Open = 1,
        /// <summary>The services could not be reached: only simulated players can be added.</summary>
        Offline = 2
    }

    /// <summary>What one viewer is allowed to know about a player.</summary>
    public sealed class LobbyPlayerView
    {
        public LobbyPlayerView(
            string playerId, string displayName, int team, bool isHost, bool isLocal, bool isSimulated,
            bool hasLockedCharacter, string characterId, bool isReady, float loadProgress)
        {
            PlayerId = playerId;
            DisplayName = displayName;
            Team = team;
            IsHost = isHost;
            IsLocal = isLocal;
            IsSimulated = isSimulated;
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
        /// <summary>Played by the computer of the host.</summary>
        public bool IsSimulated { get; }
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
            LobbyPhase phase, RoomAccess access, string roomCode, string modeId, string arenaId, MatchFormat format,
            int teamCount, int playersPerTeam, int minPlayers, IReadOnlyList<LobbyPlayerView> players)
        {
            Phase = phase;
            Access = access;
            RoomCode = roomCode;
            ModeId = modeId;
            ArenaId = arenaId;
            Format = format;
            TeamCount = teamCount;
            PlayersPerTeam = playersPerTeam;
            MinPlayers = minPlayers;
            Players = players;
        }

        public LobbyPhase Phase { get; }
        public RoomAccess Access { get; }
        /// <summary>Empty until the room is open.</summary>
        public string RoomCode { get; }
        public string ModeId { get; }
        public string ArenaId { get; }
        public MatchFormat Format { get; }
        public int TeamCount { get; }
        public int PlayersPerTeam { get; }
        public int MinPlayers { get; }
        public int MaxPlayers => TeamCount * PlayersPerTeam;
        public IReadOnlyList<LobbyPlayerView> Players { get; }
        public LobbyPlayerView LocalPlayer => Players.FirstOrDefault(player => player.IsLocal);
    }
}
