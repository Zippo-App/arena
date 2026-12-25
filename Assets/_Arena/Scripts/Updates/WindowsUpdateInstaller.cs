using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Debug = UnityEngine.Debug;

namespace Arena.Updates
{
    /// <summary>Works in a folder next to the game, so that replacing a file is only a change of name.</summary>
    public sealed class WindowsUpdateInstaller : IUpdateInstaller
    {
        public const string FolderName = "Aggiornamento";
        private const string DataSuffix = "_Data";
        private const string ArchiveName = "nuovo.zip";
        /// <summary>Long enough to notice that the system refused to run the script.</summary>
        private const int LaunchCheckMilliseconds = 400;

        private readonly string _folder;
        private readonly string _dataName;
        private readonly string _gameName;

        /// <param name="dataPath">The data folder of the running game. Unity gives it the name of the game file.</param>
        public WindowsUpdateInstaller(string dataPath)
        {
            string fullPath = Path.GetFullPath(dataPath).TrimEnd(Path.DirectorySeparatorChar);
            _dataName = Path.GetFileName(fullPath);
            _gameName = _dataName.Substring(0, _dataName.Length - DataSuffix.Length) + ".exe";
            _folder = Path.Combine(Path.GetDirectoryName(fullPath), FolderName);
        }

        public string ArchivePath => Path.Combine(_folder, ArchiveName);
        private string NewFolder => Path.Combine(_folder, SwapScript.NewFolder);

        public void Clean()
        {
            try
            {
                if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            }
            catch (Exception error) when (IsFileProblem(error))
            {
                // The script may still be closing: the next start tries again.
                Debug.Log($"[Arena] Cartella dell'aggiornamento ancora in uso: {error.Message}");
            }
        }

        public bool TryBegin()
        {
            // The command prompt cannot work in a network folder without a letter.
            if (_folder.StartsWith(@"\\", StringComparison.Ordinal)) return false;
            try
            {
                if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
                Directory.CreateDirectory(_folder);
                Directory.CreateDirectory(NewFolder);
                return true;
            }
            catch (Exception error) when (IsFileProblem(error))
            {
                Debug.LogWarning($"[Arena] Aggiornamento impossibile in questa cartella: {error.Message}");
                return false;
            }
        }

        public Task<bool> Prepare(string expectedHash) => Task.Run(() =>
        {
            try
            {
                string problem = HashOf(ArchivePath) != expectedHash ? "il file scaricato è rovinato"
                    : !TryUnpack() ? "lo zip non si apre"
                    : !HoldsTheGame() ? "lo zip non contiene il gioco"
                    : null;
                if (problem == null)
                {
                    File.Delete(ArchivePath);
                    File.WriteAllText(Path.Combine(_folder, SwapScript.FileName), SwapScript.Text, Encoding.ASCII);
                    return true;
                }
                Debug.LogWarning($"[Arena] Aggiornamento scartato: {problem}.");
            }
            catch (Exception error) when (IsFileProblem(error) || error is Win32Exception)
            {
                Debug.LogWarning($"[Arena] Aggiornamento non preparato: {error.Message}");
            }
            return false;
        });

        public bool TryLaunch()
        {
            try
            {
                int running;
                using (Process game = Process.GetCurrentProcess()) running = game.Id;
                using (Process script = Process.Start(new ProcessStartInfo(
                    Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                    $"/d /c .\\{SwapScript.FileName} \"{_gameName}\" \"{_dataName}\" {running}")
                {
                    WorkingDirectory = _folder,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }))
                {
                    // While this game runs the script can only wait. If it ended, it did not start at all.
                    return !script.WaitForExit(LaunchCheckMilliseconds);
                }
            }
            catch (Exception error) when (IsFileProblem(error) || error is Win32Exception)
            {
                Debug.LogWarning($"[Arena] Aggiornamento non avviato: {error.Message}");
                return false;
            }
        }

        private bool HoldsTheGame() =>
            File.Exists(Path.Combine(NewFolder, _gameName)) && Directory.Exists(Path.Combine(NewFolder, _dataName));

        /// <summary>The tar program of Windows 10 and 11 also reads zip files, and refuses paths that leave the folder.</summary>
        private bool TryUnpack()
        {
            using (Process process = Process.Start(new ProcessStartInfo(
                Path.Combine(Environment.SystemDirectory, "tar.exe"), $"-x -f {ArchiveName} -C {SwapScript.NewFolder}")
            {
                WorkingDirectory = _folder,
                UseShellExecute = false,
                CreateNoWindow = true
            }))
            {
                process.WaitForExit();
                return process.ExitCode == 0;
            }
        }

        private static string HashOf(string path)
        {
            using (FileStream file = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
        }

        private static bool IsFileProblem(Exception error) => error is IOException || error is UnauthorizedAccessException;
    }
}
