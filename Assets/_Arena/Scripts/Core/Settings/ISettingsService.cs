using System.Collections.Generic;

namespace Arena.Core
{
    /// <summary>Ids of the settings that code reacts to. They match the entries of SET_Default.</summary>
    public static class SettingIds
    {
        public const string DisplayMode = "display.mode";
        public const string Resolution = "display.resolution";
        public const string CameraSensitivity = "camera.sensitivity";
        public const string CameraFov = "camera.fov";
        public const string Crosshair = "hud.crosshair";
        public const string CrosshairColor = "hud.crosshair_color";
        public const string MasterVolume = "audio.master";
        public const string MusicVolume = "audio.music";
        public const string EffectsVolume = "audio.sfx";
        public const string Quality = "display.graphics";
        public const string FrameLimit = "display.fps";
        public const string CameraShake = "camera.shake";
        public const string Statistics = "display.stats";
        public const string Flashes = "hud.flashes";
    }

    /// <summary>Options that code reacts to.</summary>
    public static class SettingOptions
    {
        public const string StatisticsOn = "on";
        public const string ReducedFlashes = "reduced";
        /// <summary>The game chooses the graphics level and lowers it when a match is slow.</summary>
        public const string AutomaticQuality = "auto";
    }

    public readonly struct SettingChoice
    {
        public SettingChoice(string id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }

        public string Id { get; }
        public string DisplayName { get; }
    }

    /// <summary>
    /// The player's settings. Values are always valid: anything out of range or
    /// no longer available falls back to an allowed value.
    /// </summary>
    public interface ISettingsService
    {
        float GetNumber(string settingId);
        string GetOption(string settingId);
        IReadOnlyList<SettingChoice> GetChoices(string settingId);
        void SetNumber(string settingId, float value);
        void SetOption(string settingId, string optionId);
        void ResetToDefaults();
        /// <summary>Goes back to the values of the last save.</summary>
        void DiscardChanges();
        /// <summary>Writes the changes to disk, if there are any.</summary>
        void Save();
    }

    public readonly struct SettingChanged : IGameEvent
    {
        public SettingChanged(string settingId) => SettingId = settingId;

        public string SettingId { get; }
    }
}
