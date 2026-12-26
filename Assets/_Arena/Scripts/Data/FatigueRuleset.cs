using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>When fatigue goes back to zero during Burnout.</summary>
    public enum BurnoutRecovery
    {
        /// <summary>Stays at the maximum, then drops to 0 when Burnout ends.</summary>
        ResetAtEnd = 0,
        /// <summary>Falls linearly and reaches 0 when Burnout ends.</summary>
        DrainOverDuration = 1
    }

    [Serializable]
    public struct FatigueCost
    {
        [SerializeField] private CombatInput input;
        [SerializeField, Min(0)] private float cost;

        public CombatInput Input => input;
        public float Cost => cost;
    }

    [CreateAssetMenu(menuName = "Arena/Regole/Fatica", fileName = "RUL_Fatigue")]
    public sealed class FatigueRuleset : DataDefinition
    {
        [Header("Costi")]
        [SerializeField, Min(1)] private float maxFatigue = 100;
        [SerializeField] private List<FatigueCost> costs = new List<FatigueCost>();
        [Tooltip("Costo dell'abilità E usata come cancel di una combo valida.")]
        [SerializeField, Min(0)] private float signatureCancelCost = 12;

        [Header("Anti-spam Shift")]
        [SerializeField, Min(0)] private float dodgeRepeatWindowSeconds = 5;
        [SerializeField, Min(1)] private float dodgeRepeatCostMultiplier = 2;

        [Header("Combo")]
        [Tooltip("Sommata al costo base quando il finale MD va a vuoto.")]
        [SerializeField, Min(0)] private float heavyFinisherWhiffPenalty = 16;
        [Tooltip("Fatica recuperata quando la combo è valida.")]
        [SerializeField, Min(0)] private float comboCompletionRecovery = 15;
        [Tooltip("Fatica recuperata da ogni colpo a segno dopo una combo valida, finché la serie non si interrompe.")]
        [SerializeField, Min(0)] private float consecutiveHitRecovery = 5;

        [Header("Recupero passivo")]
        [SerializeField, Min(0)] private float passiveRecoveryPerSecond = 1;
        [SerializeField, Min(0)] private float passiveRecoveryDelaySeconds = 3;
        [Tooltip("Comandi che azzerano l'attesa del recupero passivo.")]
        [SerializeField] private List<CombatInput> inputsInterruptingRecovery = new List<CombatInput>();
        [SerializeField] private bool damageTakenInterruptsRecovery = true;

        [Header("Burnout")]
        [SerializeField, Min(0)] private float burnoutDurationSeconds = 3;
        [SerializeField, Range(0, 1)] private float burnoutMoveSpeedMultiplier = 0.6f;
        [SerializeField] private List<CombatInput> inputsAllowedInBurnout = new List<CombatInput>();
        [SerializeField] private BurnoutRecovery burnoutRecovery = BurnoutRecovery.ResetAtEnd;

        public float MaxFatigue => maxFatigue;
        public float SignatureCancelCost => signatureCancelCost;
        public float DodgeRepeatWindowSeconds => dodgeRepeatWindowSeconds;
        public float DodgeRepeatCostMultiplier => dodgeRepeatCostMultiplier;
        public float HeavyFinisherWhiffPenalty => heavyFinisherWhiffPenalty;
        public float ComboCompletionRecovery => comboCompletionRecovery;
        public float ConsecutiveHitRecovery => consecutiveHitRecovery;
        public float PassiveRecoveryPerSecond => passiveRecoveryPerSecond;
        public float PassiveRecoveryDelaySeconds => passiveRecoveryDelaySeconds;
        public IReadOnlyList<CombatInput> InputsInterruptingRecovery => inputsInterruptingRecovery;
        public bool DamageTakenInterruptsRecovery => damageTakenInterruptsRecovery;
        public float BurnoutDurationSeconds => burnoutDurationSeconds;
        public float BurnoutMoveSpeedMultiplier => burnoutMoveSpeedMultiplier;
        public IReadOnlyList<CombatInput> InputsAllowedInBurnout => inputsAllowedInBurnout;
        public BurnoutRecovery BurnoutRecovery => burnoutRecovery;

        /// <summary>Base cost of a command, before repeat or whiff modifiers.</summary>
        public float GetBaseCost(CombatInput input)
        {
            foreach (FatigueCost entry in costs)
                if (entry.Input == input) return entry.Cost;
            throw new KeyNotFoundException($"{name}: nessun costo di Fatica per {input}");
        }

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            foreach (CombatInput input in Enum.GetValues(typeof(CombatInput)))
            {
                int count = costs.Count(entry => entry.Input == input);
                report.Require(count == 1, name, $"serve esattamente un costo per {input}, trovati {count}");
            }

            report.Require(costs.All(entry => entry.Cost >= 0), name, "i costi non possono essere negativi");
            report.Require(maxFatigue > 0, name, "maxFatigue deve essere maggiore di 0");
            report.Require(burnoutDurationSeconds > 0, name, "la durata del Burnout deve essere maggiore di 0");
            report.Require(inputsAllowedInBurnout.Count > 0, name, "nessun comando consentito in Burnout");
        }
    }
}
