using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>Where a shot lands on the body, and what it changes.</summary>
    [CreateAssetMenu(menuName = "Arena/Regole/Colpi", fileName = "RUL_Hits")]
    public sealed class HitRuleset : DataDefinition
    {
        [Tooltip("Danno in più quando un proiettile colpisce la testa, in percentuale.")]
        [SerializeField, Min(0)] private float headDamageBonusPercent = 25;
        [Tooltip("Da questa altezza in su, dai piedi, un proiettile colpisce la testa.")]
        [SerializeField, Min(0.1f)] private float headHeightMeters = 1.45f;

        public float HeadDamageMultiplier => 1f + headDamageBonusPercent / 100f;
        public float HeadHeightMeters => headHeightMeters;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(headDamageBonusPercent >= 0, name, "il danno in più alla testa non può essere negativo");
            report.Require(headHeightMeters > 0, name, "l'altezza della testa deve essere maggiore di 0");
        }
    }
}
