using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Arena.Core;
using Arena.Data;

namespace Arena.Updates
{
    /// <summary>
    /// Before the home screen: looks for a newer version, downloads it and restarts the game with it.
    /// Whatever goes wrong, the player enters the game with the version that is already there.
    /// </summary>
    public sealed class UpdateService : IUpdateControls
    {
        private readonly UpdateData _data;
        private readonly string _currentVersion;
        private readonly IReadOnlyCollection<string> _arguments;
        private readonly IReleaseSource _source;
        private readonly IUpdateInstaller _installer;
        private readonly IEventBus _events;
        private readonly Action _quit;
        private bool _isSkipped;

        public UpdateService(
            UpdateData data, string currentVersion, IReadOnlyCollection<string> arguments,
            IReleaseSource source, IUpdateInstaller installer, IEventBus events, Action quit)
        {
            _data = data;
            _currentVersion = currentVersion;
            _arguments = arguments;
            _source = source;
            _installer = installer;
            _events = events;
            _quit = quit;
        }

        public void Skip() => _isSkipped = true;

        public IEnumerator Run()
        {
            // Just opened by the script: checking again could restart the game without end.
            if (_arguments.Contains(SwapScript.UpdatedArgument) || _arguments.Contains(SwapScript.FailedArgument))
            {
                _installer.Clean();
                Finish(_arguments.Contains(SwapScript.UpdatedArgument) ? UpdateOutcome.Updated : UpdateOutcome.Failed);
                yield break;
            }

            _installer.Clean();
            _events.Publish(new UpdateProgressed(UpdatePhase.Checking));
            string answer = null;
            yield return _source.FetchLatest(text => answer = text);
            if (_isSkipped || answer == null)
            {
                Finish(_isSkipped ? UpdateOutcome.Skipped : UpdateOutcome.CheckFailed);
                yield break;
            }

            Release release = Release.Parse(answer, _data);
            bool isKnown = GameVersion.TryParse(_currentVersion, out GameVersion current);
            if (release == null || !isKnown || release.Version.CompareTo(current) <= 0)
            {
                Finish(UpdateOutcome.UpToDate);
                yield break;
            }
            if (!_installer.TryBegin())
            {
                Finish(UpdateOutcome.FolderProtected);
                yield break;
            }

            string version = release.Version.ToString();
            bool Report(long received)
            {
                _events.Publish(new UpdateProgressed(UpdatePhase.Downloading, version, received, release.Size));
                return !_isSkipped;
            }

            bool isDownloaded = false;
            Report(0);
            yield return _source.Download(release.Url, _installer.ArchivePath, Report, complete => isDownloaded = complete);
            if (_isSkipped || !isDownloaded)
            {
                GiveUp(_isSkipped ? UpdateOutcome.Skipped : UpdateOutcome.Failed);
                yield break;
            }

            _events.Publish(new UpdateProgressed(UpdatePhase.Preparing, version));
            Task<bool> preparation = _installer.Prepare(release.Hash);
            while (!preparation.IsCompleted) yield return null;
            if (preparation.IsFaulted || !preparation.Result)
            {
                GiveUp(UpdateOutcome.Failed);
                yield break;
            }

            _events.Publish(new UpdateProgressed(UpdatePhase.Restarting, version));
            // One frame, so the player reads why the game closes.
            yield return null;
            if (_installer.TryLaunch()) _quit();
            else GiveUp(UpdateOutcome.Failed);
        }

        private void GiveUp(UpdateOutcome outcome)
        {
            _installer.Clean();
            Finish(outcome);
        }

        private void Finish(UpdateOutcome outcome) => _events.Publish(new UpdateFinished(outcome));
    }
}
