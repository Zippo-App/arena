using System.Text.RegularExpressions;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>
    /// Base of every data asset. The id is what saves, netcode and other assets refer to:
    /// it never changes once published, while the display name can.
    /// </summary>
    public abstract class DataDefinition : ScriptableObject
    {
        private static readonly Regex IdPattern = new Regex("^[a-z][a-z0-9]*([._][a-z0-9]+)*$");

        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [Tooltip("Aumentala a ogni modifica di bilanciamento: client con versioni diverse non devono giocare insieme.")]
        [SerializeField, Min(1)] private int dataVersion = 1;

        public string Id => id;
        public string DisplayName => displayName;
        public int DataVersion => dataVersion;

        public virtual void Validate(ValidationReport report)
        {
            report.Require(IsValidId(id), name, $"id '{id}' non valido (usa minuscole, cifre, '_' e '.')");
            report.Require(!string.IsNullOrWhiteSpace(displayName), name, "displayName mancante");
            report.Require(dataVersion >= 1, name, "dataVersion deve essere almeno 1");
        }

        public static bool IsValidId(string value) => value != null && IdPattern.IsMatch(value);
    }
}
