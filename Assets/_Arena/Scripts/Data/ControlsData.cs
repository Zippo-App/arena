using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    [Serializable]
    public struct CombatBinding
    {
        [SerializeField] private CombatInput input;
        [SerializeField] private KeyCode key;
        [Tooltip("Se attivo, tenendo premuto il tasto il comando si ripete.")]
        [SerializeField] private bool repeatWhileHeld;

        public CombatInput Input => input;
        public KeyCode Key => key;
        public bool RepeatWhileHeld => repeatWhileHeld;
    }

    [CreateAssetMenu(menuName = "Arena/Comandi", fileName = "CTL_Default")]
    public sealed class ControlsData : DataDefinition
    {
        [SerializeField] private KeyCode forward = KeyCode.W;
        [SerializeField] private KeyCode back = KeyCode.S;
        [SerializeField] private KeyCode left = KeyCode.A;
        [SerializeField] private KeyCode right = KeyCode.D;
        [SerializeField] private KeyCode jump = KeyCode.Space;
        [SerializeField] private KeyCode menu = KeyCode.Escape;
        [SerializeField] private List<CombatBinding> combat = new List<CombatBinding>();

        public KeyCode Forward => forward;
        public KeyCode Back => back;
        public KeyCode Left => left;
        public KeyCode Right => right;
        public KeyCode Jump => jump;
        public KeyCode Menu => menu;
        public IReadOnlyList<CombatBinding> Combat => combat;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            foreach (CombatInput input in Enum.GetValues(typeof(CombatInput)))
                report.Require(combat.Count(binding => binding.Input == input) == 1, name, $"serve esattamente un tasto per {input}");

            List<KeyCode> keys = combat.Select(binding => binding.Key).Concat(new[] { forward, back, left, right, jump, menu }).ToList();
            report.Require(keys.Distinct().Count() == keys.Count, name, "lo stesso tasto è usato per due comandi");
        }
    }
}
