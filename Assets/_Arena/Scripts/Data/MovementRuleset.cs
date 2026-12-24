using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>Movement rules shared by every character.</summary>
    [CreateAssetMenu(menuName = "Arena/Regole/Movimento", fileName = "RUL_Movement")]
    public sealed class MovementRuleset : DataDefinition
    {
        [SerializeField, Min(0.1f)] private float jumpHeightMeters = 1.2f;
        [Tooltip("Accelerazione verso il basso. Più è alta, più il salto è breve.")]
        [SerializeField, Min(0.1f)] private float gravity = 20f;

        public float Gravity => gravity;
        public float JumpHeightMeters => jumpHeightMeters;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(jumpHeightMeters > 0, name, "jumpHeightMeters deve essere maggiore di 0");
            report.Require(gravity > 0, name, "gravity deve essere maggiore di 0");
        }
    }
}
