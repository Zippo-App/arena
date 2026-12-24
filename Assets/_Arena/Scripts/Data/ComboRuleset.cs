using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    [Serializable]
    public sealed class ComboDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private List<CombatInput> inputs = new List<CombatInput>();
        [Tooltip("Se attivo, una combo valida può essere chiusa con E.")]
        [SerializeField] private bool signatureCancellable;

        public string Id => id;
        public string DisplayName => displayName;
        public IReadOnlyList<CombatInput> Inputs => inputs;
        public bool SignatureCancellable => signatureCancellable;
    }

    [CreateAssetMenu(menuName = "Arena/Regole/Combo", fileName = "RUL_Combo")]
    public sealed class ComboRuleset : DataDefinition
    {
        [Tooltip("Colpi a segno necessari perché la combo sia valida.")]
        [SerializeField, Min(1)] private int hitsRequired = 3;
        [Tooltip("Oltre questo intervallo tra due attacchi la combo ricomincia.")]
        [SerializeField, Min(0.1f)] private float maxSecondsBetweenAttacks = 1.5f;
        [Tooltip("Tempo per premere E dopo una combo valida cancellabile.")]
        [SerializeField, Min(0.1f)] private float signatureCancelWindowSeconds = 1f;
        [Tooltip("Un comando premuto in anticipo resta valido per questo tempo.")]
        [SerializeField, Min(0)] private float inputBufferSeconds = 0.3f;
        [SerializeField] private List<ComboDefinition> combos = new List<ComboDefinition>();

        public int HitsRequired => hitsRequired;
        public float MaxSecondsBetweenAttacks => maxSecondsBetweenAttacks;
        public float SignatureCancelWindowSeconds => signatureCancelWindowSeconds;
        public float InputBufferSeconds => inputBufferSeconds;
        public IReadOnlyList<ComboDefinition> Combos => combos;

        public bool TryGetCombo(string comboId, out ComboDefinition combo)
        {
            combo = combos.Find(candidate => candidate.Id == comboId);
            return combo != null;
        }

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(combos.Count > 0, name, "nessuna combo definita");
            report.Require(combos.Select(combo => combo.Id).Distinct().Count() == combos.Count, name, "id combo duplicati");
            report.Require(
                combos.Select(combo => string.Join("-", combo.Inputs)).Distinct().Count() == combos.Count,
                name, "due combo hanno la stessa sequenza");

            foreach (ComboDefinition combo in combos)
            {
                report.Require(IsValidId(combo.Id), name, $"id combo '{combo.Id}' non valido");
                report.Require(!string.IsNullOrWhiteSpace(combo.DisplayName), name, $"{combo.Id}: displayName mancante");
                report.Require(combo.Inputs.Count == hitsRequired, name, $"{combo.Id}: servono esattamente {hitsRequired} input");
            }
        }
    }
}
