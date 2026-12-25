using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Arena.Core;
using Arena.Data;
using Arena.Updates;
using NUnit.Framework;
using UnityEditor;

namespace Arena.Tests
{
    public sealed class UpdateTests
    {
        private const string Address = "https://example.com/gioco.zip";
        private static readonly string Hash = new string('a', 64);

        private sealed class FakeSource : IReleaseSource
        {
            public string Answer;
            public bool IsComplete = true;
            public Action WhileDownloading = () => { };
            public string AskedUrl;

            public IEnumerator FetchLatest(Action<string> answer)
            {
                yield return null;
                answer(Answer);
            }

            public IEnumerator Download(string url, string path, Func<long, bool> report, Action<bool> finished)
            {
                AskedUrl = url;
                WhileDownloading();
                bool goesOn = report(50);
                yield return null;
                finished(goesOn && IsComplete);
            }
        }

        private sealed class FakeInstaller : IUpdateInstaller
        {
            public bool CanWrite = true;
            public bool IsUsable = true;
            public bool Launches = true;
            public string CheckedHash;
            public int Cleanings;

            public string ArchivePath => "nuovo.zip";
            public void Clean() => Cleanings++;
            public bool TryBegin() => CanWrite;

            public Task<bool> Prepare(string expectedHash)
            {
                CheckedHash = expectedHash;
                return Task.FromResult(IsUsable);
            }

            public bool TryLaunch() => Launches;
        }

        private UpdateData _data;
        private FakeSource _source;
        private FakeInstaller _installer;
        private List<UpdatePhase> _phases;
        private List<UpdateOutcome> _outcomes;
        private int _quits;
        private bool _skips;

        [SetUp]
        public void SetUp()
        {
            _data = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset").Updates;
            _source = new FakeSource { Answer = Describe("v0.9.1", _data.FileNameOf("0.9.1")) };
            _installer = new FakeInstaller();
            _phases = new List<UpdatePhase>();
            _outcomes = new List<UpdateOutcome>();
            _quits = 0;
            _skips = false;
        }

        private static string Describe(string tag, string fileName, string url = Address, string digest = null) =>
            $"{{\"tag_name\":\"{tag}\",\"assets\":[{{\"name\":\"note.txt\",\"size\":1}}," +
            $"{{\"name\":\"{fileName}\",\"size\":100,\"digest\":\"{digest ?? "sha256:" + Hash}\",\"browser_download_url\":\"{url}\"}}]}}";

        private void Run(string version = "0.9.0", params string[] arguments)
        {
            var events = new EventBus();
            events.Subscribe<UpdateProgressed>(progress => _phases.Add(progress.Phase));
            events.Subscribe<UpdateFinished>(finished => _outcomes.Add(finished.Outcome));
            var service = new UpdateService(_data, version, arguments, _source, _installer, events, () => _quits++);
            if (_skips) _source.WhileDownloading = service.Skip;
            Finish(service.Run());
        }

        private static void Finish(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator inner) Finish(inner);
        }

        private void AssertEntersTheGame(UpdateOutcome outcome)
        {
            Assert.That(_outcomes, Is.EqualTo(new[] { outcome }));
            Assert.That(_quits, Is.Zero);
        }

        [Test]
        public void NewerVersionIsInstalledAndTheGameRestarts()
        {
            Run();

            Assert.That(_quits, Is.EqualTo(1));
            Assert.That(_outcomes, Is.Empty);
            Assert.That(_source.AskedUrl, Is.EqualTo(Address));
            Assert.That(_installer.CheckedHash, Is.EqualTo(Hash));
            Assert.That(_phases.Distinct(), Is.EqualTo(new[] { UpdatePhase.Checking, UpdatePhase.Downloading, UpdatePhase.Preparing, UpdatePhase.Restarting }));
        }

        [TestCase("0.9.1")]
        [TestCase("0.10.0")]
        [TestCase("1.0.0")]
        public void SameOrOlderReleaseIsIgnored(string version)
        {
            Run(version);
            AssertEntersTheGame(UpdateOutcome.UpToDate);
        }

        [Test]
        public void WithoutInternetTheGameStarts()
        {
            _source.Answer = null;
            Run();
            AssertEntersTheGame(UpdateOutcome.CheckFailed);
        }

        [Test]
        public void InterruptedDownloadLeavesTheGameAsItIs()
        {
            _source.IsComplete = false;
            Run();
            AssertEntersTheGame(UpdateOutcome.Failed);
            Assert.That(_installer.CheckedHash, Is.Null);
            Assert.That(_installer.Cleanings, Is.EqualTo(2));
        }

        [Test]
        public void DamagedFileLeavesTheGameAsItIs()
        {
            _installer.IsUsable = false;
            Run();
            AssertEntersTheGame(UpdateOutcome.Failed);
        }

        [Test]
        public void ScriptThatDoesNotStartLeavesTheGameOpen()
        {
            _installer.Launches = false;
            Run();
            AssertEntersTheGame(UpdateOutcome.Failed);
        }

        [Test]
        public void ProtectedFolderIsReportedBeforeTheDownload()
        {
            _installer.CanWrite = false;
            Run();
            AssertEntersTheGame(UpdateOutcome.FolderProtected);
            Assert.That(_source.AskedUrl, Is.Null);
        }

        [Test]
        public void PlayerCanSkipTheDownload()
        {
            _skips = true;
            Run();
            AssertEntersTheGame(UpdateOutcome.Skipped);
        }

        [TestCase(SwapScript.UpdatedArgument, UpdateOutcome.Updated)]
        [TestCase(SwapScript.FailedArgument, UpdateOutcome.Failed)]
        public void AfterARestartItDoesNotCheckAgain(string argument, UpdateOutcome outcome)
        {
            Run("0.9.0", "Arena2.0.exe", argument);
            AssertEntersTheGame(outcome);
            Assert.That(_phases, Is.Empty);
            Assert.That(_installer.Cleanings, Is.EqualTo(1));
        }

        [Test]
        public void ReleaseWithoutAUsableFileIsIgnored()
        {
            string name = _data.FileNameOf("0.9.1");
            string[] answers =
            {
                "",
                "<html>",
                "{}",
                Describe("prova", name),
                Describe("v0.9.1", _data.FileNameOf("0.9.0")),
                Describe("v0.9.1", name, "http://example.com/gioco.zip"),
                Describe("v0.9.1", name, digest: ""),
                Describe("v0.9.1", name, digest: "sha256:1234")
            };
            foreach (string answer in answers) Assert.That(Release.Parse(answer, _data), Is.Null, answer);
        }

        [Test]
        public void ScriptHasWindowsLineEndings()
        {
            Assert.That(SwapScript.Text.Replace("\r\n", ""), Does.Not.Contain("\n"));
            Assert.That(SwapScript.Text.All(character => character < 128));
        }
    }
}
