namespace Arena.Core
{
    public enum UpdatePhase
    {
        Checking,
        Downloading,
        /// <summary>The file is complete: it is being checked and unpacked.</summary>
        Preparing,
        /// <summary>The game is about to close and open again.</summary>
        Restarting
    }

    public enum UpdateOutcome
    {
        UpToDate,
        /// <summary>The game was just updated and opened again.</summary>
        Updated,
        Skipped,
        /// <summary>No internet, or the service did not answer.</summary>
        CheckFailed,
        Failed,
        /// <summary>The game is in a folder where it cannot write.</summary>
        FolderProtected
    }

    /// <summary>Lets the interface stop an update that takes too long.</summary>
    public interface IUpdateControls
    {
        void Skip();
    }

    public readonly struct UpdateProgressed : IGameEvent
    {
        public UpdateProgressed(UpdatePhase phase, string version = "", long receivedBytes = 0, long totalBytes = 0)
        {
            Phase = phase;
            Version = version;
            ReceivedBytes = receivedBytes;
            TotalBytes = totalBytes;
        }

        public UpdatePhase Phase { get; }
        /// <summary>The new version. Empty while checking.</summary>
        public string Version { get; }
        public long ReceivedBytes { get; }
        public long TotalBytes { get; }
    }

    /// <summary>The game can go on to the home screen. It is not published when the game restarts.</summary>
    public readonly struct UpdateFinished : IGameEvent
    {
        public UpdateFinished(UpdateOutcome outcome) => Outcome = outcome;

        public UpdateOutcome Outcome { get; }
    }
}
