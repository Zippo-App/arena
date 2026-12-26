using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Arena 2.0")]
[assembly: AssemblyProduct("Arena 2.0")]
[assembly: AssemblyDescription("Aggiorna e apre Arena 2.0")]

namespace Arena.Launcher
{
    /// <summary>Updates the game, opens it and closes. Whatever goes wrong, the installed version opens.</summary>
    public static class Program
    {
        private const string ReleaseUrl = "https://api.github.com/repos/Zippo-App/arena/releases/latest";
        private const string DownloadPrefix = "https://github.com/Zippo-App/arena/releases/download/";
        private const string LogFile = "launcher.log";
        /// <summary>TLS 1.2, which older versions of .NET do not use by themselves.</summary>
        private const int Tls12 = 3072;

        [STAThread]
        public static void Main(string[] arguments)
        {
            bool isFirst;
            using (new Mutex(true, "Arena2.0-Launcher", out isFirst))
            {
                // A double click too many: the other window is already working.
                if (!isFirst) return;
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)Tls12;
                Application.EnableVisualStyles();
                Application.Run(new LauncherWindow(AppDomain.CurrentDomain.BaseDirectory, ReleaseUrl, DownloadPrefix, arguments));
            }
        }

        public static void Log(string root, string text)
        {
            try
            {
                File.WriteAllText(Path.Combine(root, LogFile), DateTime.Now.ToString("s") + " " + text + Environment.NewLine);
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is UnauthorizedAccessException)) throw;
            }
        }
    }

    public sealed class LauncherWindow : Form
    {
        private const int MessageMilliseconds = 4000;
        private const double BytesPerMegabyte = 1048576.0;

        // The palette of the game: see Assets/_Arena/UI/Arena.uss.
        private static readonly Color Ink = Color.FromArgb(18, 17, 22);
        private static readonly Color Raised = Color.FromArgb(46, 48, 55);
        private static readonly Color Light = Color.FromArgb(232, 238, 236);
        private static readonly Color Muted = Color.FromArgb(164, 174, 176);
        private static readonly Color Accent = Color.FromArgb(150, 236, 206);

        private readonly string _root;
        private readonly string[] _arguments;
        private readonly Updater _updater;
        private readonly Label _status;
        private readonly Label _detail;
        private readonly Panel _track;
        private readonly Panel _fill;
        private readonly Button _skip;
        private volatile bool _isSkipped;
        private int _lastReport;

        public LauncherWindow(string root, string releaseUrl, string downloadPrefix, string[] arguments)
        {
            _root = root.TrimEnd(Path.DirectorySeparatorChar);
            _arguments = arguments;
            _updater = new Updater(_root, releaseUrl, downloadPrefix, Report, () => _isSkipped);

            Text = "Arena 2.0";
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 220);
            BackColor = Ink;
            ForeColor = Light;
            Font = new Font("Segoe UI", 10f);

            var title = new Label { Text = "ARENA 2.0", Font = new Font("Segoe UI", 22f, FontStyle.Bold), AutoSize = true, Location = new Point(28, 22) };
            _status = new Label { Text = "Cerco aggiornamenti", Font = new Font("Segoe UI", 12f), AutoSize = false, Size = new Size(504, 46), Location = new Point(30, 84) };
            _track = new Panel { BackColor = Raised, Size = new Size(500, 8), Location = new Point(30, 134), Visible = false };
            _fill = new Panel { BackColor = Accent, Size = new Size(0, 8), Location = new Point(0, 0) };
            _track.Controls.Add(_fill);
            _detail = new Label { ForeColor = Muted, AutoSize = false, Size = new Size(270, 24), Location = new Point(30, 168) };
            _skip = new Button
            {
                Text = "Gioca senza aggiornare", FlatStyle = FlatStyle.Flat, BackColor = Raised, Size = new Size(210, 36),
                Location = new Point(320, 162), Visible = false
            };
            _skip.FlatAppearance.BorderSize = 0;
            _skip.Click += (sender, click) =>
            {
                _isSkipped = true;
                _skip.Enabled = false;
            };
            Controls.AddRange(new Control[] { title, _status, _track, _detail, _skip });
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            new Thread(Work) { IsBackground = true }.Start();
        }

        /// <summary>Closing the window with the keyboard means giving up, not leaving files halfway.</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && !_isDone)
            {
                _isSkipped = true;
                e.Cancel = true;
            }
            base.OnFormClosing(e);
        }

        private volatile bool _isDone;

        private void Work()
        {
            string message;
            try
            {
                Outcome outcome = _updater.Run();
                if (_updater.Problem != null) Program.Log(_root, outcome + ": " + _updater.Problem);
                message = Describe(outcome);
            }
            catch (Exception error)
            {
                Program.Log(_root, error.ToString());
                message = Describe(Outcome.Failed);
            }

            if (message != null)
            {
                Show(message);
                Thread.Sleep(MessageMilliseconds);
            }
            bool isOpen = OpenGame();
            if (!isOpen)
            {
                Show("Il gioco non si apre. Scarica di nuovo lo zip da GitHub.");
                Thread.Sleep(MessageMilliseconds * 2);
            }
            _isDone = true;
            BeginInvoke(new Action(Close));
        }

        private bool OpenGame()
        {
            if (!File.Exists(_updater.GamePath)) return false;
            try
            {
                using (Process.Start(new ProcessStartInfo(_updater.GamePath, string.Join(" ", _arguments.Select(item => "\"" + item + "\"")))
                {
                    WorkingDirectory = Path.GetDirectoryName(_updater.GamePath),
                    UseShellExecute = false
                })) return true;
            }
            catch (Win32Exception error)
            {
                Program.Log(_root, error.Message);
                return false;
            }
        }

        private static string Describe(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Failed: return "Aggiornamento non riuscito: apro la versione che hai già.";
                case Outcome.FolderProtected: return "Non posso aggiornare il gioco in questa cartella. Spostala, per esempio in Documenti.";
                default: return null;
            }
        }

        private void Show(string message)
        {
            BeginInvoke(new Action(() =>
            {
                _status.Text = message;
                _detail.Text = "";
                _track.Visible = _skip.Visible = false;
            }));
        }

        private void Report(Progress progress)
        {
            bool isDownloading = progress.Total > 0;
            // Thousands of blocks arrive each second: the window needs only a few.
            int now = Environment.TickCount;
            if (isDownloading && progress.Received > 0 && progress.Received < progress.Total && now - _lastReport < 60) return;
            _lastReport = now;
            BeginInvoke(new Action(() =>
            {
                _status.Text = progress.Text;
                _track.Visible = _skip.Visible = isDownloading;
                _detail.Text = isDownloading
                    ? string.Format("{0:0.0} di {1:0.0} MB", progress.Received / BytesPerMegabyte, progress.Total / BytesPerMegabyte)
                    : "";
                if (isDownloading) _fill.Width = (int)(_track.Width * progress.Received / progress.Total);
            }));
        }
    }
}
