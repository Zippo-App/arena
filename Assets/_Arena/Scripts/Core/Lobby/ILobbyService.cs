namespace Arena.Core
{
    public enum LobbyResult
    {
        Ok = 0,
        RoomFull = 1,
        WrongPhase = 2,
        UnknownPlayer = 3,
        HostOnly = 4,
        UnknownArena = 5,
        UnknownCharacter = 6,
        CharacterAlreadyLocked = 7,
        CharacterNotLocked = 8,
        AlreadyJoined = 9,
        /// <summary>The room code is not written in a valid way.</summary>
        InvalidCode = 10,
        RoomNotFound = 11,
        /// <summary>The Unity project is not linked to the online services, or they refused it.</summary>
        OnlineUnavailable = 12,
        /// <summary>The player has to cancel Ready first.</summary>
        AlreadyReady = 13,
        /// <summary>This machine cannot reach the online services: no internet, or something blocks the game.</summary>
        ConnectionFailed = 14,
        /// <summary>The host left, or the connection to it was lost.</summary>
        RoomClosed = 15,
        /// <summary>The two players have different versions of the game.</summary>
        VersionMismatch = 16,
        MatchInProgress = 17,
        /// <summary>The online services answer, but the machine of the host does not.</summary>
        HostUnreachable = 18,
        /// <summary>The room of the local player lost its connection: its code does not work any more.</summary>
        CodeExpired = 19
    }

    /// <summary>
    /// What UI and game flow know about the lobby. Commands return nothing because an online
    /// implementation answers later: results arrive as <see cref="LobbyChanged"/> or
    /// <see cref="LobbyCommandRejected"/> on the event bus.
    /// </summary>
    public interface ILobbyService
    {
        /// <summary>Null when the player is not in a room.</summary>
        LobbySnapshot Current { get; }

        /// <summary>The room can be used at once. Its code arrives later, when the room is online.</summary>
        void CreateRoom(string modeId, string arenaId, MatchFormat format);
        void JoinRoom(string roomCode);
        void AddSimulatedPlayer();
        void SelectArena(string arenaId);
        void LockCharacter(string characterId);
        /// <summary>Lets the player choose again. Possible until they are ready.</summary>
        void UnlockCharacter();
        void SetReady(bool ready);
        void ReportLoadProgress(float progress);
        void EndMatch();
        void Leave();
        void Tick(float deltaSeconds);
    }

    public readonly struct LobbyChanged : IGameEvent
    {
        public LobbyChanged(LobbySnapshot snapshot) => Snapshot = snapshot;

        /// <summary>Null after leaving the room.</summary>
        public LobbySnapshot Snapshot { get; }
    }

    public readonly struct LobbyCommandRejected : IGameEvent
    {
        public LobbyCommandRejected(LobbyResult reason) => Reason = reason;

        public LobbyResult Reason { get; }
    }
}
