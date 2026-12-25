using System;
using Arena.Core;
using Arena.Data;

namespace Arena.Combat
{
    /// <summary>
    /// The timing of the moves: windup, release, recovery, and commands pressed a little early.
    /// It runs on the host for every fighter and on each guest for their own, which is
    /// why a guest sees their moves start without waiting for the network.
    /// </summary>
    public sealed class MoveSequence
    {
        private enum Phase
        {
            Idle,
            Windup,
            Recovery
        }

        private readonly CharacterData _character;
        private readonly ComboRuleset _rules;
        private readonly Func<CombatInput, bool> _isAllowed;
        private readonly Func<string> _cancellableCombo;
        private Phase _phase;
        private float _phaseSecondsLeft;
        private AbilityData _current;
        private CombatInput? _buffered;
        private float _bufferSecondsLeft;

        /// <param name="isAllowed">Whether the state of the fighter permits a command.</param>
        /// <param name="cancellableCombo">The combo that E can close right now, or null.</param>
        public MoveSequence(CharacterData character, ComboRuleset rules, Func<CombatInput, bool> isAllowed, Func<string> cancellableCombo)
        {
            _character = character;
            _rules = rules;
            _isAllowed = isAllowed;
            _cancellableCombo = cancellableCombo;
        }

        /// <summary>The second argument is the combo closed by this move, or null.</summary>
        public event Action<AbilityData, string> Started;
        public event Action<AbilityData> Released;

        public bool IsBusy => _phase != Phase.Idle;

        /// <summary>See <see cref="IFighter.TryUse"/>.</summary>
        public bool TryUse(CombatInput input)
        {
            if (!_isAllowed(input)) return false;

            if (CanStartNow(input))
            {
                Begin(input);
                return true;
            }

            _buffered = input;
            _bufferSecondsLeft = _rules.InputBufferSeconds;
            return false;
        }

        /// <summary>The fighter is free again. True when a move was cut before its release.</summary>
        public bool Interrupt()
        {
            bool wasWindup = _phase == Phase.Windup;
            _phase = Phase.Idle;
            _buffered = null;
            return wasWindup;
        }

        public void Tick(float deltaSeconds)
        {
            TickPhase(deltaSeconds);
            TickBuffer(deltaSeconds);
        }

        private bool CanStartNow(CombatInput input)
        {
            if (_phase == Phase.Idle) return true;
            // Closing a combo with E also skips the recovery of its last hit.
            return _phase == Phase.Recovery && input == CombatInput.Signature && _cancellableCombo() != null;
        }

        private void Begin(CombatInput input)
        {
            _buffered = null;
            string cancelledCombo = input == CombatInput.Signature ? _cancellableCombo() : null;
            _current = cancelledCombo != null ? _character.GetSignatureCancel(cancelledCombo) : _character.GetAbility(input);
            _phase = Phase.Windup;
            _phaseSecondsLeft = _current.WindupSeconds;
            Started?.Invoke(_current, cancelledCombo);
        }

        private void TickPhase(float deltaSeconds)
        {
            if (_phase == Phase.Idle) return;

            _phaseSecondsLeft -= deltaSeconds;
            if (_phaseSecondsLeft > 0f) return;

            if (_phase == Phase.Recovery)
            {
                _phase = Phase.Idle;
                return;
            }

            _phase = Phase.Recovery;
            _phaseSecondsLeft += _current.RecoverySeconds;
            Released?.Invoke(_current);
        }

        private void TickBuffer(float deltaSeconds)
        {
            if (_buffered == null) return;

            CombatInput input = _buffered.Value;
            if (!_isAllowed(input)) _buffered = null;
            else if (CanStartNow(input)) Begin(input);
            else if ((_bufferSecondsLeft -= deltaSeconds) <= 0f) _buffered = null;
        }
    }
}
