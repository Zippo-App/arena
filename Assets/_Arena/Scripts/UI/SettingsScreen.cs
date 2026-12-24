using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>Builds one row per entry of <see cref="SettingsData"/>, grouped by category.</summary>
    public sealed class SettingsScreen : UiScreen
    {
        private readonly ISettingsService _settings;
        private readonly CrosshairView _crosshair = new CrosshairView();
        private readonly Dictionary<string, Action> _refreshRow = new Dictionary<string, Action>();

        public SettingsScreen(VisualTreeAsset layout, VisualElement parent, SettingsData data, ISettingsService settings, Action close)
            : base(layout, parent)
        {
            _settings = settings;
            Get<VisualElement>("crosshair-preview").Add(_crosshair);
            Get<Button>("reset-button").clicked += settings.ResetToDefaults;
            Get<Button>("discard-button").clicked += () =>
            {
                settings.DiscardChanges();
                close();
            };
            Get<Button>("save-button").clicked += () =>
            {
                settings.Save();
                close();
            };

            VisualElement categories = Get<VisualElement>("categories");
            foreach (IGrouping<string, SettingDefinition> category in data.Settings.GroupBy(setting => setting.Category))
            {
                VisualElement group = CreateElement("setting-group", categories);
                CreateLabel("section-title", group, category.Key);
                foreach (SettingDefinition setting in category) CreateRow(setting, group);
            }

            foreach (Action refresh in _refreshRow.Values) refresh();
            RefreshCrosshair();
        }

        public void Refresh(string settingId)
        {
            _refreshRow[settingId]();
            if (settingId == SettingIds.Crosshair || settingId == SettingIds.CrosshairColor) RefreshCrosshair();
        }

        private void RefreshCrosshair() =>
            _crosshair.Show(_settings.GetOption(SettingIds.Crosshair), _settings.GetOption(SettingIds.CrosshairColor));

        private void CreateRow(SettingDefinition setting, VisualElement group)
        {
            VisualElement row = CreateElement("setting-row", group);
            CreateLabel("setting-name", row, setting.DisplayName);
            VisualElement control = CreateElement("setting-control", row);
            _refreshRow.Add(setting.Id, setting.Kind == SettingKind.Slider
                ? CreateSlider(setting, control)
                : CreateStepper(setting, control));
        }

        private Action CreateSlider(SettingDefinition setting, VisualElement control)
        {
            var slider = new Slider(setting.Min, setting.Max);
            slider.AddToClassList("setting-slider");
            slider.RegisterValueChangedCallback(change =>
            {
                _settings.SetNumber(setting.Id, change.newValue);
                // The service rounds to the step, which may leave the stored value unchanged.
                slider.SetValueWithoutNotify(_settings.GetNumber(setting.Id));
            });
            control.Add(slider);
            Label value = CreateLabel("setting-value", control);

            return () =>
            {
                float number = _settings.GetNumber(setting.Id);
                slider.SetValueWithoutNotify(number);
                value.text = number.ToString(setting.NumberFormat, CultureInfo.InvariantCulture);
            };
        }

        /// <summary>Previous and next buttons around the current option.</summary>
        private Action CreateStepper(SettingDefinition setting, VisualElement control)
        {
            var previous = new Button(() => Step(setting.Id, -1)) { text = "<" };
            var next = new Button(() => Step(setting.Id, 1)) { text = ">" };
            previous.AddToClassList("stepper-button");
            next.AddToClassList("stepper-button");
            control.Add(previous);
            Label value = CreateLabel("stepper-value", control);
            control.Add(next);

            return () =>
            {
                IReadOnlyList<SettingChoice> choices = _settings.GetChoices(setting.Id);
                int index = IndexOfCurrent(setting.Id, choices);
                value.text = choices[index].DisplayName;
                previous.SetEnabled(index > 0);
                next.SetEnabled(index < choices.Count - 1);
            };
        }

        private void Step(string settingId, int direction)
        {
            IReadOnlyList<SettingChoice> choices = _settings.GetChoices(settingId);
            _settings.SetOption(settingId, choices[IndexOfCurrent(settingId, choices) + direction].Id);
        }

        private int IndexOfCurrent(string settingId, IReadOnlyList<SettingChoice> choices)
        {
            string current = _settings.GetOption(settingId);
            return choices.ToList().FindIndex(choice => choice.Id == current);
        }
    }
}
