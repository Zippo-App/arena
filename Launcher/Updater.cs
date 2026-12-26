// Compiled by Arena > Crea build Windows with the C# compiler that is part of Windows, which only knows C# 5.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Web.Script.Serialization;

namespace Arena.Launcher
{
    public enum Outcome
    {
        UpToDate,
        Updated,
        /// <summary>No internet, or GitHub did not answer: the installed version starts.</summary>
        NotChecked,
        Skipped,
        /// <summary>The old files are back in their place.</summary>
        Failed,
        FolderProtected
    }

    public sealed class Progress
    {
        public string Text;
        public long Received;
        /// <summary>0 while the size is not known.</summary>
        public long Total;
    }

    /// <summary>
    /// Brings the game folder to the latest release, downloading only the files that are different.
    /// New files are prepared aside and checked. Then they take the place of the old ones, which come back
    /// if anything goes wrong, even if the PC turns off halfway.
    /// </summary>
    public sealed class Updater
    {
        public const string GameFolder = "Gioco";
        public const string GameFile = "Arena2.0.exe";
        public const string LauncherFile = "Arena2.0.exe";
        public const string VersionFile = "versione.txt";
        private const string WorkFolder = "Aggiornamento";
        private const string OldLauncher = "Arena2.0-vecchio.exe";
        private const string NameFormat = "Arena2.0-v{0}-Windows.zip";
        /// <summary>The updater inside the game, up to version 0.9.4, worked in the same folder and left this file there.</summary>
        private const string FormerScript = "applica.cmd";
        private const string SwapMark = "in-corso";

        private readonly string _root;
        private readonly string _releaseUrl;
        private readonly string _downloadPrefix;
        private readonly Action<Progress> _report;
        private readonly Func<bool> _isSkipped;

        public Updater(string root, string releaseUrl, string downloadPrefix, Action<Progress> report, Func<bool> isSkipped)
        {
            _root = root;
            _releaseUrl = releaseUrl;
            _downloadPrefix = downloadPrefix;
            _report = report;
            _isSkipped = isSkipped;
        }

        /// <summary>Written to the log. Null when nothing went wrong.</summary>
        public string Problem { get; private set; }
        public string InstalledVersion { get { return ReadVersion(); } }
        public string GamePath { get { return Path.Combine(_root, GameFolder, GameFile); } }

        private string Work { get { return Path.Combine(_root, WorkFolder); } }
        private string NewFiles { get { return Path.Combine(Work, "nuovo"); } }
        private string OldFiles { get { return Path.Combine(Work, "vecchio"); } }
        private string Mark { get { return Path.Combine(Work, SwapMark); } }

        public Outcome Run()
        {
            try
            {
                Tidy();
            }
            catch (Exception error)
            {
                if (!IsFileProblem(error)) throw;
                Problem = error.Message;
                return error is UnauthorizedAccessException && !File.Exists(Mark) ? Outcome.FolderProtected : Outcome.Failed;
            }

            string address;
            string version;
            Report("Cerco aggiornamenti", 0, 0);
            try
            {
                if (!FindRelease(out version, out address)) return Outcome.UpToDate;
            }
            catch (Exception error)
            {
                if (!IsNetworkProblem(error)) throw;
                Problem = error.Message;
                return Outcome.NotChecked;
            }

            try
            {
                Directory.CreateDirectory(NewFiles);
            }
            catch (Exception error)
            {
                if (!IsFileProblem(error)) throw;
                Problem = error.Message;
                return Outcome.FolderProtected;
            }

            try
            {
                Report("Controllo i file della versione " + version, 0, 0);
                var archive = RemoteZip.Open(address);
                List<ZipEntry> game = archive.Entries.Where(entry => IsInside(entry.Name, GameFolder)).ToList();
                if (!game.Any(entry => entry.Name == GameFolder + "/" + GameFile) || !game.Any(entry => entry.Name == GameFolder + "/" + VersionFile))
                    throw new InvalidDataException("lo zip non contiene il gioco");
                ZipEntry launcher = archive.Entries.FirstOrDefault(entry => entry.Name == LauncherFile);

                var changed = game.Where(IsDifferent).ToList();
                if (launcher != null && IsDifferent(launcher)) changed.Add(launcher);
                long total = archive.SizeOf(changed);
                string text = "Scarico la versione " + version;
                Report(text, 0, total);
                archive.Download(changed, NewFiles, received =>
                {
                    Report(text, received, total);
                    return !_isSkipped();
                });

                Report("Installo la versione " + version, 0, 0);
                Swap(changed, game);
                return Outcome.Updated;
            }
            catch (OperationCanceledException)
            {
                TryDelete(Work);
                return Outcome.Skipped;
            }
            catch (Exception error)
            {
                if (!IsFileProblem(error) && !IsNetworkProblem(error)) throw;
                Problem = error.Message;
                try
                {
                    RestoreInterrupted();
                    TryDelete(Work);
                }
                catch (Exception second)
                {
                    if (!IsFileProblem(second)) throw;
                    // The mark is still there, so the next start tries again.
                    Problem += " / " + second.Message;
                }
                return Outcome.Failed;
            }
        }

        /// <summary>What an earlier start left behind.</summary>
        private void Tidy()
        {
            bool comesFromFormerUpdater = File.Exists(Path.Combine(Work, FormerScript));
            RestoreInterrupted();
            TryDelete(Work);
            TryDelete(Path.Combine(_root, OldLauncher));
            if (comesFromFormerUpdater) RemoveFormerGame();
        }

        /// <summary>
        /// Until version 0.9.4 the game was next to its .exe. Only what now is inside the game folder, with the same name, is removed.
        /// </summary>
        private void RemoveFormerGame()
        {
            var game = new DirectoryInfo(Path.Combine(_root, GameFolder));
            if (!game.Exists) return;
            string data = Path.GetFileNameWithoutExtension(GameFile) + "_Data";
            foreach (FileSystemInfo item in game.GetFileSystemInfos())
                if (item.Name != GameFile && item.Name != data) TryDelete(Path.Combine(_root, item.Name));
        }

        private bool FindRelease(out string version, out string address)
        {
            version = address = null;
            var release = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(RemoteZip.ReadText(_releaseUrl));
            string tag = release.ContainsKey("tag_name") ? release["tag_name"] as string : null;
            if (tag == null || !tag.StartsWith("v")) return false;

            Version latest = Parse(tag.Substring(1));
            Version installed = Parse(ReadVersion());
            // Without a readable version the game is incomplete: every file is compared.
            if (latest == null || (installed != null && latest <= installed)) return false;
            version = tag.Substring(1);

            object assets;
            if (!release.TryGetValue("assets", out assets) || !(assets is System.Collections.IEnumerable)) return false;
            foreach (object item in (System.Collections.IEnumerable)assets)
            {
                var asset = item as Dictionary<string, object>;
                if (asset == null || asset["name"] as string != string.Format(NameFormat, version)) continue;
                address = asset["browser_download_url"] as string;
                return address != null && address.StartsWith(_downloadPrefix, StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        private bool IsDifferent(ZipEntry entry)
        {
            var file = new FileInfo(PathOf(_root, entry.Name));
            return !file.Exists || file.Length != entry.Size || Crc32.OfFile(file.FullName) != entry.Crc;
        }

        /// <summary>The version goes last: until then the game counts as the old one.</summary>
        private void Swap(List<ZipEntry> changed, List<ZipEntry> game)
        {
            string launcher = LauncherFile;
            string version = GameFolder + "/" + VersionFile;
            Directory.CreateDirectory(OldFiles);
            File.WriteAllText(Mark, "");

            foreach (string name in changed.Select(entry => entry.Name).Where(name => name != launcher && name != version)) Replace(name);
            foreach (string name in FilesNoLongerUsed(game)) MoveAside(name);
            if (changed.Any(entry => entry.Name == version)) Replace(version);
            File.Delete(Mark);

            if (changed.Any(entry => entry.Name == launcher)) ReplaceLauncher();
            TryDelete(Work);
        }

        private void Replace(string name)
        {
            MoveAside(name);
            string target = PathOf(_root, name);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Move(PathOf(NewFiles, name), target);
        }

        private void MoveAside(string name)
        {
            string current = PathOf(_root, name);
            if (!File.Exists(current)) return;
            string old = PathOf(OldFiles, name);
            Directory.CreateDirectory(Path.GetDirectoryName(old));
            File.Move(current, old);
        }

        private IEnumerable<string> FilesNoLongerUsed(List<ZipEntry> game)
        {
            string folder = Path.Combine(_root, GameFolder);
            if (!Directory.Exists(folder)) return new string[0];
            var used = new HashSet<string>(game.Select(entry => entry.Name), StringComparer.OrdinalIgnoreCase);
            return Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                .Select(path => GameFolder + "/" + path.Substring(folder.Length + 1).Replace('\\', '/'))
                .Where(name => !used.Contains(name)).ToList();
        }

        /// <summary>Windows does not let a running program be replaced, but lets it change name.</summary>
        private void ReplaceLauncher()
        {
            string current = Path.Combine(_root, LauncherFile);
            string old = Path.Combine(_root, OldLauncher);
            try
            {
                if (File.Exists(current)) File.Move(current, old);
                File.Move(PathOf(NewFiles, LauncherFile), current);
            }
            catch (Exception error)
            {
                if (!IsFileProblem(error)) throw;
                // The game is already updated and this launcher still works.
                Problem = error.Message;
                if (!File.Exists(current) && File.Exists(old)) File.Move(old, current);
            }
        }

        /// <summary>Puts the old files back, if a swap has not finished.</summary>
        private void RestoreInterrupted()
        {
            if (!File.Exists(Mark)) return;
            if (Directory.Exists(OldFiles))
                foreach (string old in Directory.GetFiles(OldFiles, "*", SearchOption.AllDirectories))
                {
                    string current = Path.Combine(_root, old.Substring(OldFiles.Length + 1));
                    if (File.Exists(current)) File.Delete(current);
                    Directory.CreateDirectory(Path.GetDirectoryName(current));
                    File.Move(old, current);
                }
            File.Delete(Mark);
        }

        private string ReadVersion()
        {
            string path = Path.Combine(_root, GameFolder, VersionFile);
            return File.Exists(path) ? File.ReadAllText(path).Trim() : "";
        }

        private static Version Parse(string text)
        {
            Version version;
            return Version.TryParse(text, out version) ? version : null;
        }

        private static bool IsInside(string name, string folder)
        {
            return name.StartsWith(folder + "/", StringComparison.Ordinal);
        }

        private static string PathOf(string root, string name)
        {
            return Path.Combine(root, name.Replace('/', Path.DirectorySeparatorChar));
        }

        private void Report(string text, long received, long total)
        {
            _report(new Progress { Text = text, Received = received, Total = total });
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
                else if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception error)
            {
                // Still in use: the next start tries again.
                if (!IsFileProblem(error)) throw;
            }
        }

        private static bool IsFileProblem(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException;
        }

        /// <summary>Also an answer that is not what was expected, such as the login page of a hotel network.</summary>
        private static bool IsNetworkProblem(Exception error)
        {
            return error is WebException || error is IOException || error is InvalidDataException
                || error is ArgumentException || error is InvalidOperationException || error is KeyNotFoundException;
        }
    }
}
