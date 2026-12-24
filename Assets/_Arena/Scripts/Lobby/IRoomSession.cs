using System;
using Arena.Core;

namespace Arena.Lobby
{
    /// <summary>One stay in a room, from entering to leaving.</summary>
    internal interface IRoomSession
    {
        event Action<LobbySnapshot> Changed;
        event Action<LobbyResult> Rejected;
        /// <summary>The room is gone, or could not be entered.</summary>
        event Action<LobbyResult> Ended;
        event Action<string, PacketReader> MatchMessageReceived;

        void Start();
        void SelectArena(string arenaId);
        void LockCharacter(string characterId);
        void UnlockCharacter();
        void SetReady(bool ready);
        void ReportLoadProgress(float progress);
        void EndMatch();
        void Tick(float deltaSeconds);
        void Close();
    }
}
