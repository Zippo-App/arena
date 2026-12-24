using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Settings
{
    /// <summary>
    /// Keeps the values of every entry in <see cref="SettingsData"/> and saves them by id.
    /// A new entry in the asset needs no change here and does not invalidate existing saves.
    /// </summary>
    public sealed class GameSettingsService : ISettingsService
    {
        [Serializable]
        private sealed class SaveFile
        {
            public int formatVersion;
            public List<SavedValue> values = new List<SavedValue>();
        }

        [Serializable]
        private sealed class SavedValue
        {
            public string id;
            public float number;
            public string option;
        }

        private readonly SettingsData _data;
        private readonly ISystemChoices _systemChoices;
        private readonly ISettingsStorage _storage;
        private readonly IEventBus _events;
        private readonly Dictionary<string, float> _numbers = new Dictionary<string, float>();
        private readonly Dictionary<string, string> _options = new Dictionary<string, string>();
        private Dictionary<string, float> _savedNumbers;
        private Dictionary<string, string> _savedOptions;
        private bool _hasUnsavedChanges;

        public GameSettingsService(SettingsData data, ISystemChoices systemChoices, ISettingsStorage storage, IEventBus events)
        {
            _data = data;
            _systemChoices = systemChoices;
            _storage = storage;
            _events = events;

            foreach (SettingDefinition setting in data.Settings) Assign(setting, setting.DefaultValue, DefaultOption(setting));
            Load();
            RememberAsSaved();
        }

        public float GetNumber(string settingId) => _numbers[settingId];

        public string GetOption(string settingId) => _options[settingId];

        public IReadOnlyList<SettingChoice> GetChoices(string settingId) => ChoicesOf(Find(settingId));

        public void SetNumber(string settingId, float value) => Change(Find(settingId), value, null);

        public void SetOption(string settingId, string optionId) => Change(Find(settingId), 0f, optionId);

        public void ResetToDefaults()
        {
            foreach (SettingDefinition setting in _data.Settings)
                Change(setting, setting.DefaultValue, DefaultOption(setting));
        }

        public void Save()
        {
            if (!_hasUnsavedChanges) return;

            var file = new SaveFile { formatVersion = _data.SaveFormatVersion };
            foreach (SettingDefinition setting in _data.Settings)
            {
                bool isNumber = setting.Kind == SettingKind.Slider;
                file.values.Add(new SavedValue
                {
                    id = setting.Id,
                    number = isNumber ? _numbers[setting.Id] : 0f,
                    option = isNumber ? "" : _options[setting.Id]
                });
            }
            _storage.Write(JsonUtility.ToJson(file, true));
            RememberAsSaved();
        }

        public void DiscardChanges()
        {
            foreach (SettingDefinition setting in _data.Settings)
            {
                _savedNumbers.TryGetValue(setting.Id, out float number);
                _savedOptions.TryGetValue(setting.Id, out string option);
                Change(setting, number, option);
            }
            _hasUnsavedChanges = false;
        }

        private void RememberAsSaved()
        {
            _savedNumbers = new Dictionary<string, float>(_numbers);
            _savedOptions = new Dictionary<string, string>(_options);
            _hasUnsavedChanges = false;
        }

        private void Load()
        {
            string content = _storage.Read();
            if (content == null) return;

            SaveFile file = Parse(content);
            // When the format changes, convert older versions here before using the values.
            if (file == null || file.formatVersion != _data.SaveFormatVersion)
            {
                Debug.LogWarning("[Arena] File delle impostazioni non riconosciuto: uso i valori predefiniti e ne conservo una copia .bak.");
                _storage.SetAside();
                return;
            }

            foreach (SavedValue saved in file.values)
                if (_data.TryGetSetting(saved.id, out SettingDefinition setting))
                    Assign(setting, saved.number, saved.option);
        }

        private static SaveFile Parse(string content)
        {
            try
            {
                return JsonUtility.FromJson<SaveFile>(content);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private void Change(SettingDefinition setting, float number, string option)
        {
            if (!Assign(setting, number, option)) return;
            _hasUnsavedChanges = true;
            _events.Publish(new SettingChanged(setting.Id));
        }

        /// <summary>Stores a valid value and tells whether it is different from the previous one.</summary>
        private bool Assign(SettingDefinition setting, float number, string option)
        {
            if (setting.Kind == SettingKind.Slider)
            {
                float valid = SnapToStep(setting, number);
                if (_numbers.TryGetValue(setting.Id, out float current) && current == valid) return false;
                _numbers[setting.Id] = valid;
                return true;
            }

            string validOption = ChoicesOf(setting).Any(choice => choice.Id == option) ? option : DefaultOption(setting);
            if (_options.TryGetValue(setting.Id, out string currentOption) && currentOption == validOption) return false;
            _options[setting.Id] = validOption;
            return true;
        }

        private static float SnapToStep(SettingDefinition setting, float value)
        {
            double steps = Math.Round((value - setting.Min) / setting.Step);
            // Rounded to hide the error of adding decimal steps, such as 0.1 + 0.1 + 0.1.
            double snapped = Math.Round(setting.Min + steps * setting.Step, 4);
            return (float)Math.Max(setting.Min, Math.Min(setting.Max, snapped));
        }

        private IReadOnlyList<SettingChoice> ChoicesOf(SettingDefinition setting) =>
            setting.Kind == SettingKind.SystemChoice
                ? _systemChoices.GetChoices(setting.Id)
                : setting.Options.Select(option => new SettingChoice(option.Id, option.DisplayName)).ToList();

        private string DefaultOption(SettingDefinition setting) =>
            setting.Kind == SettingKind.SystemChoice ? _systemChoices.GetDefault(setting.Id) : setting.DefaultOptionId;

        private SettingDefinition Find(string settingId) =>
            _data.TryGetSetting(settingId, out SettingDefinition setting)
                ? setting
                : throw new KeyNotFoundException($"Impostazione '{settingId}' inesistente");
    }
}
