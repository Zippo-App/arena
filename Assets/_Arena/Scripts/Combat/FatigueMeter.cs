using System;
using System.Linq;
using Arena.Core;
using Arena.Data;

namespace Arena.Combat
{
    /// <summary>Fatigue from 0 to the maximum, and the Burnout that starts at the maximum.</summary>
    public sealed class FatigueMeter
    {
        private readonly FatigueRuleset _rules;
        private float _secondsSinceInterruption;
        private float _secondsSinceDodge = float.PositiveInfinity;
        private float _burnoutElapsed;

        public FatigueMeter(FatigueRuleset rules, float startingValue)
        {
            _rules = rules;
            Value = startingValue;
        }

        public float Value { get; private set; }
        public bool IsInBurnout { get; private set; }
        /// <summary>From 1, just after a Dodge, to 0, when the next one has its usual cost again.</summary>
        public float DodgeSurchargeLeft => IsFree ? 0f : Math.Max(0f, 1f - _secondsSinceDodge / _rules.DodgeRepeatWindowSeconds);
        /// <summary>Only for training: nothing costs Fatigue.</summary>
        public bool IsFree { get; set; }
        public float MoveSpeedMultiplier => IsInBurnout ? _rules.BurnoutMoveSpeedMultiplier : 1f;

        public bool Allows(CombatInput input) => !IsInBurnout || _rules.InputsAllowedInBurnout.Contains(input);

        public float CostOf(CombatInput input)
        {
            if (IsFree) return 0f;
            float cost = _rules.GetBaseCost(input);
            bool isRepeatedDodge = input == CombatInput.Dodge && _secondsSinceDodge <= _rules.DodgeRepeatWindowSeconds;
            return isRepeatedDodge ? cost * _rules.DodgeRepeatCostMultiplier : cost;
        }

        /// <summary>A move is never refused for its cost: going over the maximum causes Burnout.</summary>
        public void Spend(CombatInput input)
        {
            float cost = CostOf(input);
            if (input == CombatInput.Dodge) _secondsSinceDodge = 0f;
            SpendAs(input, cost);
        }

        public void SpendSignatureCancel() => SpendAs(CombatInput.Signature, IsFree ? 0f : _rules.SignatureCancelCost);

        /// <summary>Returns what the miss costs.</summary>
        public float AddWhiffPenalty()
        {
            float penalty = IsFree ? 0f : _rules.HeavyFinisherWhiffPenalty;
            Add(penalty);
            return penalty;
        }

        /// <summary>Returns what the hit is worth: nothing during Burnout.</summary>
        public float RecoverFromCombo() => Recover(_rules.ComboCompletionRecovery);

        /// <summary>For each hit that follows a valid combo without a pause.</summary>
        public float RecoverFromConsecutiveHit() => Recover(_rules.ConsecutiveHitRecovery);

        public void OnDamageTaken()
        {
            if (_rules.DamageTakenInterruptsRecovery) _secondsSinceInterruption = 0f;
        }

        /// <summary>Only for training. It also ends a Burnout, unless the value is the maximum.</summary>
        public void Set(float value)
        {
            IsInBurnout = false;
            Value = 0f;
            _secondsSinceInterruption = 0f;
            Add(Math.Max(0f, value));
        }

        public void Tick(float deltaSeconds)
        {
            _secondsSinceDodge += deltaSeconds;
            if (IsInBurnout)
            {
                TickBurnout(deltaSeconds);
                return;
            }

            float secondsBefore = _secondsSinceInterruption;
            _secondsSinceInterruption += deltaSeconds;
            // Only the part of this frame after the delay counts, whatever the frame rate.
            float recovering = _secondsSinceInterruption - Math.Max(secondsBefore, _rules.PassiveRecoveryDelaySeconds);
            if (recovering > 0f) Value = Math.Max(0f, Value - recovering * _rules.PassiveRecoveryPerSecond);
        }

        private float Recover(float fatigue)
        {
            if (IsInBurnout) return 0f;
            Value = Math.Max(0f, Value - fatigue);
            return fatigue;
        }

        private void SpendAs(CombatInput input, float cost)
        {
            if (_rules.InputsInterruptingRecovery.Contains(input)) _secondsSinceInterruption = 0f;
            Add(cost);
        }

        private void Add(float amount)
        {
            if (IsInBurnout) return;
            Value = Math.Min(_rules.MaxFatigue, Value + amount);
            if (Value < _rules.MaxFatigue) return;

            IsInBurnout = true;
            _burnoutElapsed = 0f;
        }

        private void TickBurnout(float deltaSeconds)
        {
            _burnoutElapsed += deltaSeconds;
            if (_burnoutElapsed >= _rules.BurnoutDurationSeconds)
            {
                IsInBurnout = false;
                Value = 0f;
                _secondsSinceInterruption = 0f;
            }
            else if (_rules.BurnoutRecovery == BurnoutRecovery.DrainOverDuration)
            {
                Value = _rules.MaxFatigue * (1f - _burnoutElapsed / _rules.BurnoutDurationSeconds);
            }
        }
    }
}
