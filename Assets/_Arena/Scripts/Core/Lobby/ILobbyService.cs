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
        /// <summary>This build cannot reach rooms on other machines.</summary>
        OnlineUnavailable = 12,
        /// <summary>The player has to cancel Ready first.</summary>
        AlreadyReady = 13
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

        /// <summary>True when inviting adds a simulated player instead of contacting a real one.</summary>
        bool InvitesAreSimulated { get; }

        void CreateRoom(string modeId, string arenaId);
        void JoinRoom(string roomCode);
        void Invite();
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
