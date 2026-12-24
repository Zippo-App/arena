using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    public enum SettingKind
    {
        /// <summary>A number between min and max.</summary>
        Slider = 0,
        /// <summary>One of the options listed in the asset.</summary>
        Choice = 1,
        /// <summary>One of the options the machine reports at runtime, such as resolutions.</summary>
        SystemChoice = 2
    }

    [Serializable]
    public struct SettingOption
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;

        public string Id => id;
        public string DisplayName => displayName;
    }

    [Serializable]
    public sealed class SettingDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private string category;
        [SerializeField] private SettingKind kind;

        [Header("Slider")]
        [SerializeField] private float min;
        [SerializeField] private float max = 1;
        [SerializeField] private float step = 0.05f;
        [SerializeField] private float defaultValue;
        [Tooltip("Formato del numero mostrato: 0, 0.0, 0% (moltiplica per 100).")]
        [SerializeField] private string numberFormat = "0.0";

        [Header("Choice")]
        [SerializeField] private List<SettingOption> options = new List<SettingOption>();
        [SerializeField] private string defaultOptionId;

        public string Id => id;
        public string DisplayName => displayName;
        public string Category => category;
        public SettingKind Kind => kind;
        public float Min => min;
        public float Max => max;
        public float Step => step;
        public float DefaultValue => defaultValue;
        public string NumberFormat => numberFormat;
        public IReadOnlyList<SettingOption> Options => options;
        public string DefaultOptionId => defaultOptionId;

        public void Validate(ValidationReport report, string source)
        {
            report.Require(DataDefinition.IsValidId(id), source, $"id impostazione '{id}' non valido");
            report.Require(!string.IsNullOrWhiteSpace(displayName), source, $"{id}: displayName mancante");
            report.Require(!string.IsNullOrWhiteSpace(category), source, $"{id}: categoria mancante");

            if (kind == SettingKind.Slider)
            {
                report.Require(max > min && step > 0, source, $"{id}: intervallo dello slider non valido");
                report.Require(defaultValue >= min && defaultValue <= max, source, $"{id}: valore predefinito fuori intervallo");
            }
            else if (kind == SettingKind.Choice)
            {
                report.Require(options.All(option => DataDefinition.IsValidId(option.Id)), source, $"{id}: id opzione non valido");
                report.Require(options.Select(option => option.Id).Distinct().Count() == options.Count, source, $"{id}: opzioni duplicate");
                report.Require(options.Any(option => option.Id == defaultOptionId), source, $"{id}: opzione predefinita inesistente");
            }
        }
    }

    /// <summary>
    /// Describes which settings exist and their defaults. The player's values are saved
    /// separately by setting id, together with <see cref="SaveFormatVersion"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Arena/Impostazioni", fileName = "SET_Default")]
    public sealed class SettingsData : DataDefinition
    {
        [Tooltip("Aumentala solo se cambia il formato del file salvato, non quando aggiungi una voce.")]
        [SerializeField, Min(1)] private int saveFormatVersion = 1;
        [SerializeField] private List<SettingDefinition> settings = new List<SettingDefinition>();

        public int SaveFormatVersion => saveFormatVersion;
        public IReadOnlyList<SettingDefinition> Settings => settings;

        public bool TryGetSetting(string settingId, out SettingDefinition setting)
        {
            setting = settings.Find(candidate => candidate.Id == settingId);
            return setting != null;
        }

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(saveFormatVersion >= 1, name, "saveFormatVersion deve essere almeno 1");
            report.Require(settings.Select(setting => setting.Id).Distinct().Count() == settings.Count, name, "id impostazione duplicati");
            foreach (SettingDefinition setting in settings) setting.Validate(report, name);
        }
    }
}
