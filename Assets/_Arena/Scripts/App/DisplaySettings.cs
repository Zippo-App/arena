using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Settings;
using UnityEngine;

namespace Arena.App
{
    /// <summary>
    /// Lists the resolutions of the monitor and applies screen settings.
    /// The Editor ignores them: they take effect only in a build.
    /// </summary>
    public sealed class DisplaySettings : ISystemChoices, IDisposable
    {
        private const string FullscreenOption = "fullscreen";

        private readonly List<Vector2Int> _resolutions;
        private readonly List<SettingChoice> _choices;
        private readonly string _native;
        private ISettingsService _settings;
        private IDisposable _subscription;

        public DisplaySettings()
        {
            var native = new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
            _native = IdOf(native);
            // The same size is listed once per refresh rate.
            _resolutions = Screen.resolutions
                .Select(resolution => new Vector2Int(resolution.width, resolution.height))
                .Append(native)
                .Distinct()
                .OrderBy(size => size.x)
                .ThenBy(size => size.y)
                .ToList();
            _choices = _resolutions.Select(size => new SettingChoice(IdOf(size), $"{size.x} x {size.y}")).ToList();
        }

        public IReadOnlyList<SettingChoice> GetChoices(string settingId)
        {
            if (settingId != SettingIds.Resolution) throw new ArgumentException($"Nessuna opzione di sistema per '{settingId}'");
            return _choices;
        }

        public string GetDefault(string settingId) => _native;

        public void Start(ISettingsService settings, IEventBus events)
        {
            _settings = settings;
            _subscription = events.Subscribe<SettingChanged>(changed =>
            {
                if (changed.SettingId == SettingIds.DisplayMode || changed.SettingId == SettingIds.Resolution) Apply();
            });
            Apply();
        }

        public void Dispose() => _subscription?.Dispose();

        private void Apply()
        {
            Vector2Int size = _resolutions.First(resolution => IdOf(resolution) == _settings.GetOption(SettingIds.Resolution));
            FullScreenMode mode = _settings.GetOption(SettingIds.DisplayMode) == FullscreenOption
                ? FullScreenMode.ExclusiveFullScreen
                : FullScreenMode.FullScreenWindow;
            Screen.SetResolution(size.x, size.y, mode);
        }

        private static string IdOf(Vector2Int size) => $"{size.x}x{size.y}";
    }
}
