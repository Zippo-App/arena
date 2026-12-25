using System.Threading.Tasks;

namespace Arena.Updates
{
    /// <summary>Puts a downloaded version in the place of the running one.</summary>
    public interface IUpdateInstaller
    {
        /// <summary>Where the download goes.</summary>
        string ArchivePath { get; }

        /// <summary>Removes what the previous update left.</summary>
        void Clean();

        /// <summary>False when the game cannot write in its own folder.</summary>
        bool TryBegin();

        /// <summary>Checks the file and unpacks it, away from the main thread. False when the file is not usable.</summary>
        Task<bool> Prepare(string expectedHash);

        /// <summary>Starts the program that waits for the game to close, replaces the files and opens it again.</summary>
        bool TryLaunch();
    }
}
