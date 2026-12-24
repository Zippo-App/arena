using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using Arena.Settings;
using NUnit.Framework;
using UnityEditor;

namespace Arena.Tests
{
    public sealed class SettingsServiceTests
    {
        private sealed class MemoryStorage : ISettingsStorage
        {
            public string Content;
            public int Writes;
            public bool WasSetAside;

            public string Read() => Content;

            public void Write(string content)
            {
                Content = content;
                Writes++;
            }

            public void SetAside() => WasSetAside = true;
        }

        private sealed class FakeMonitor : ISystemChoices
        {
            public List<string> Resolutions = new List<string> { "1280x720", "1920x1080" };

            public IReadOnlyList<SettingChoice> GetChoices(string settingId) =>
                Resolutions.Select(id => new SettingChoice(id, id)).ToList();

            public string GetDefault(string settingId) => Resolutions.Last();
        }

        private SettingsData _data;
        private MemoryStorage _storage;
        private FakeMonitor _monitor;
        private List<string> _changes;

        [SetUp]
        public void SetUp()
        {
            _data = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset").Settings;
            _storage = new MemoryStorage();
            _monitor = new FakeMonitor();
            _changes = new List<string>();
        }

        private GameSettingsService Create()
        {
            var events = new EventBus();
            events.Subscribe<SettingChanged>(changed => _changes.Add(changed.SettingId));
            return new GameSettingsService(_data, _monitor, _storage, events);
        }

        [Test]
        public void FirstStart_UsesDefaults()
        {
            GameSettingsService settings = Create();
            Assert.AreEqual("borderless", settings.GetOption(SettingIds.DisplayMode));
            Assert.AreEqual("1920x1080", settings.GetOption(SettingIds.Resolution));
            Assert.AreEqual(1f, settings.GetNumber(SettingIds.CameraSensitivity));
            Assert.AreEqual(75f, settings.GetNumber(SettingIds.CameraFov));
            Assert.AreEqual("dot", settings.GetOption(SettingIds.Crosshair));
            Assert.AreEqual("white", settings.GetOption(SettingIds.CrosshairColor));
            Assert.AreEqual(1f, settings.GetNumber(SettingIds.MasterVolume));
        }

        [Test]
        public void SavedValues_AreRestored()
        {
            GameSettingsService settings = Create();
            settings.SetNumber(SettingIds.CameraFov, 90f);
            settings.SetOption(SettingIds.DisplayMode, "fullscreen");
            settings.SetOption(SettingIds.Resolution, "1280x720");
            settings.Save();

            GameSettingsService restored = Create();
            Assert.AreEqual(90f, restored.GetNumber(SettingIds.CameraFov));
            Assert.AreEqual("fullscreen", restored.GetOption(SettingIds.DisplayMode));
            Assert.AreEqual("1280x720", restored.GetOption(SettingIds.Resolution));
        }

        [Test]
        public void Save_WritesOnlyWhenSomethingChanged()
        {
            GameSettingsService settings = Create();
            settings.SetNumber(SettingIds.CameraFov, 75f);
            settings.Save();
            Assert.AreEqual(0, _storage.Writes);
            Assert.IsEmpty(_changes);

            settings.SetNumber(SettingIds.CameraFov, 80f);
            settings.Save();
            settings.Save();
            Assert.AreEqual(1, _storage.Writes);
            CollectionAssert.AreEqual(new[] { SettingIds.CameraFov }, _changes);
        }

        [Test]
        public void DiscardChanges_GoesBackToTheLastSave()
        {
            GameSettingsService settings = Create();
            settings.SetNumber(SettingIds.CameraFov, 80f);
            settings.Save();
            settings.SetNumber(SettingIds.CameraFov, 95f);
            settings.SetOption(SettingIds.Crosshair, "cross");
            _changes.Clear();

            settings.DiscardChanges();
            settings.Save();

            Assert.AreEqual(80f, settings.GetNumber(SettingIds.CameraFov));
            Assert.AreEqual("dot", settings.GetOption(SettingIds.Crosshair));
            CollectionAssert.AreEquivalent(new[] { SettingIds.CameraFov, SettingIds.Crosshair }, _changes);
            Assert.AreEqual(1, _storage.Writes);
        }

        [TestCase(500f, 100f)]
        [TestCase(-5f, 60f)]
        [TestCase(82.4f, 82f)]
        public void Numbers_StayInRangeAndOnStep(float value, float expected)
        {
            GameSettingsService settings = Create();
            settings.SetNumber(SettingIds.CameraFov, value);
            Assert.AreEqual(expected, settings.GetNumber(SettingIds.CameraFov));
        }

        [Test]
        public void ResolutionOfAnotherMonitor_FallsBackToTheCurrentOne()
        {
            _monitor.Resolutions.Add("3840x2160");
            GameSettingsService settings = Create();
            settings.SetOption(SettingIds.Resolution, "1280x720");
            settings.SetOption(SettingIds.Resolution, "3840x2160");
            settings.Save();

            _monitor.Resolutions.Remove("3840x2160");
            Assert.AreEqual("1920x1080", Create().GetOption(SettingIds.Resolution));
        }

        [TestCase("non è json")]
        [TestCase("{\"formatVersion\": 999, \"values\": []}")]
        public void UnreadableFile_IsKeptAsideAndDefaultsAreUsed(string content)
        {
            _storage.Content = content;
            Assert.AreEqual(75f, Create().GetNumber(SettingIds.CameraFov));
            Assert.IsTrue(_storage.WasSetAside);
        }

        [Test]
        public void FileWithMissingAndUnknownEntries_StillLoads()
        {
            _storage.Content = "{\"formatVersion\": 1, \"values\": [{\"id\": \"rimossa\", \"number\": 5}, {\"id\": \"camera.fov\", \"number\": 95}]}";
            GameSettingsService settings = Create();
            Assert.AreEqual(95f, settings.GetNumber(SettingIds.CameraFov));
            Assert.AreEqual("dot", settings.GetOption(SettingIds.Crosshair));
            Assert.IsFalse(_storage.WasSetAside);
        }

        [Test]
        public void Reset_RestoresDefaults()
        {
            GameSettingsService settings = Create();
            settings.SetNumber(SettingIds.MasterVolume, 0.2f);
            settings.SetOption(SettingIds.Crosshair, "cross");

            settings.ResetToDefaults();

            Assert.AreEqual(1f, settings.GetNumber(SettingIds.MasterVolume));
            Assert.AreEqual("dot", settings.GetOption(SettingIds.Crosshair));
        }
    }
}
