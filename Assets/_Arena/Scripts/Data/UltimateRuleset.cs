using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    [CreateAssetMenu(menuName = "Arena/Regole/Ultimate", fileName = "RUL_Ultimate")]
    public sealed class UltimateRuleset : DataDefinition
    {
        [Tooltip("Carica guadagnata ogni secondo, in percentuale.")]
        [SerializeField, Min(0)] private float passivePercentPerSecond = 1;
        [Tooltip("Carica guadagnata per ogni punto di danno inflitto, in percentuale.")]
        [SerializeField, Min(0)] private float percentPerDamage = 0.05f;

        public float PassivePercentPerSecond => passivePercentPerSecond;
        public float PercentPerDamage => percentPerDamage;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(passivePercentPerSecond > 0 || percentPerDamage > 0, name, "la Ultimate non si caricherebbe mai");
        }
    }
}
