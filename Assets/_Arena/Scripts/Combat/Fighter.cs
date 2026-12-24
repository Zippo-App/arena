using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Data;

namespace Arena.Combat
{
    /// <summary>An ability that leaves the fighter now. The world decides what it hits.</summary>
    public readonly struct AbilityRelease
    {
        public AbilityRelease(AbilityData ability, int comboAttackId)
        {
            Ability = ability;
            ComboAttackId = comboAttackId;
        }

        public AbilityData Ability { get; }
        /// <summary>To pass back to <see cref="Fighter.ResolveAttack"/>, or <see cref="Fighter.NoComboAttack"/>.</summary>
        public int ComboAttackId { get; }
    }

    /// <summary>
    /// The rules of one fighter, without movement or physics. Online it runs on the host,
    /// while the other players only see it through <see cref="IFighterView"/>.
    /// </summary>
    public sealed class Fighter : IFighterView
    {
        public const int NoComboAttack = 0;
        private const float FullCharge = 100f;

        private enum Phase
        {
            Idle,
            Windup,
            Recovery
        }

        private readonly MatchPlayer _player;
        private readonly CharacterData _character;
        private readonly FatigueRuleset _fatigueRules;
        private readonly ComboRuleset _comboRules;
        private readonly UltimateRuleset _ultimateRules;
        private readonly IEventBus _events;
        private readonly FatigueMeter _fatigue;
        private readonly ComboTracker _combo;

        private Phase _phase;
        private float _phaseSecondsLeft;
        private AbilityData _current;
        private int _currentAttackId;
        private CombatInput? _buffered;
        private float _bufferSecondsLeft;
        private float _cancelSecondsLeft;

        public Fighter(
            MatchPlayer player, bool isLocal, CharacterData character,
            FatigueRuleset fatigueRules, ComboRuleset comboRules, UltimateRuleset ultimateRules, IEventBus events)
        {
            _player = player;
            _character = character;
            _fatigueRules = fatigueRules;
            _comboRules = comboRules;
            _ultimateRules = ultimateRules;
            _events = events;
            _fatigue = new FatigueMeter(fatigueRules, player.Fatigue);
            _combo = new ComboTracker(comboRules);
            _combo.Started += () => _events.Publish(new ComboStarted(PlayerId));
            _combo.Completed += OnComboCompleted;
            _combo.Missed += OnComboMissed;

            IsLocal = isLocal;
            Health = character.MaxHealth;
            UltimatePercent = player.UltimatePercent;
        }

        public event Action<AbilityRelease> Released;

        public string PlayerId => _player.PlayerId;
        public string DisplayName => _player.DisplayName;
        public string CharacterId => _player.CharacterId;
        public int Team => _player.Team;
        public bool IsLocal { get; }
        public bool IsAlive => Health > 0f;
        public float Health { get; private set; }
        public float MaxHealth => _character.MaxHealth;
        public float Fatigue => _fatigue.Value;
        public float MaxFatigue => _fatigueRules.MaxFatigue;
        public bool IsInBurnout => _fatigue.IsInBurnout;
        public float UltimatePercent { get; private set; }
        public IReadOnlyList<CombatInput> ComboHits => _combo.Hits;
        public string CancellableComboId { get; private set; }

        public bool IsBusy => _phase != Phase.Idle;
        public float MoveSpeed => _character.MoveSpeed * _fatigue.MoveSpeedMultiplier;

        /// <summary>
        /// Uses a command now, or keeps it for a moment if the fighter is still busy.
        /// Returns true only when the move starts.
        /// </summary>
        public bool TryUse(CombatInput input)
        {
            if (!CanEverUse(input)) return false;

            if (CanStartNow(input))
            {
                Begin(input);
                return true;
            }

            _buffered = input;
            _bufferSecondsLeft = _comboRules.InputBufferSeconds;
            return false;
        }

        /// <summary>Every light or heavy attack must be resolved exactly once.</summary>
        public void ResolveAttack(int comboAttackId, bool hit)
        {
            if (comboAttackId != NoComboAttack) ChangeFatigue(() => _combo.Resolve(comboAttackId, hit));
        }

        public void OnDamageDealt(float damage) => Charge(damage * _ultimateRules.PercentPerDamage);

        public void TakeDamage(float damage)
        {
            if (!IsAlive) return;
            Health = Math.Max(0f, Health - damage);
            _fatigue.OnDamageTaken();
        }

        public void Tick(float deltaSeconds)
        {
            if (!IsAlive) return;

            bool wasInBurnout = IsInBurnout;
            _fatigue.Tick(deltaSeconds);
            AnnounceBurnout(wasInBurnout);
            Charge(_ultimateRules.PassivePercentPerSecond * deltaSeconds);
            _combo.Tick(deltaSeconds);
            TickCancelWindow(deltaSeconds);
            TickPhase(deltaSeconds);
            TickBuffer(deltaSeconds);
        }

        private bool CanEverUse(CombatInput input) =>
            IsAlive && _fatigue.Allows(input) && (input != CombatInput.Ultimate || UltimatePercent >= FullCharge);

        private bool CanStartNow(CombatInput input)
        {
            if (_phase == Phase.Idle) return true;
            // Closing a combo with E also skips the recovery of its last hit.
            return _phase == Phase.Recovery && input == CombatInput.Signature && CancellableComboId != null;
        }

        private void Begin(CombatInput input)
        {
            _buffered = null;
            string cancelledCombo = input == CombatInput.Signature ? CancellableComboId : null;
            // Attacking again, for example with the button held, still leaves the time to press E.
            if (!ComboTracker.Follows(input)) CloseCancelWindow();

            _current = cancelledCombo != null ? _character.GetSignatureCancel(cancelledCombo) : _character.GetAbility(input);
            _currentAttackId = ComboTracker.Follows(input) ? _combo.RegisterAttack(input) : NoComboAttack;
            if (input == CombatInput.Ultimate) UltimatePercent = 0f;
            _phase = Phase.Windup;
            _phaseSecondsLeft = _current.WindupSeconds;

            if (cancelledCombo == null)
            {
                ChangeFatigue(() => _fatigue.Spend(input));
                return;
            }
            ChangeFatigue(_fatigue.SpendSignatureCancel);
            _events.Publish(new SignatureCancelUsed(PlayerId, cancelledCombo));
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
            Released?.Invoke(new AbilityRelease(_current, _currentAttackId));
        }

        private void TickBuffer(float deltaSeconds)
        {
            if (_buffered == null) return;

            CombatInput input = _buffered.Value;
            if (!CanEverUse(input)) _buffered = null;
            else if (CanStartNow(input)) Begin(input);
            else if ((_bufferSecondsLeft -= deltaSeconds) <= 0f) _buffered = null;
        }

        private void TickCancelWindow(float deltaSeconds)
        {
            if (CancellableComboId == null) return;
            _cancelSecondsLeft -= deltaSeconds;
            if (_cancelSecondsLeft <= 0f || IsInBurnout) CloseCancelWindow();
        }

        private void CloseCancelWindow() => CancellableComboId = null;

        private void OnComboCompleted(ComboDefinition combo)
        {
            _fatigue.RecoverFromCombo();
            CancellableComboId = combo.SignatureCancellable ? combo.Id : null;
            _cancelSecondsLeft = _comboRules.SignatureCancelWindowSeconds;
            _events.Publish(new ComboCompleted(PlayerId, combo.Id));
        }

        private void OnComboMissed(bool wasHeavyFinisher)
        {
            if (wasHeavyFinisher) _fatigue.AddWhiffPenalty();
            _events.Publish(new ComboMissed(PlayerId, wasHeavyFinisher ? _fatigueRules.HeavyFinisherWhiffPenalty : 0f));
        }

        private void Charge(float percent) => UltimatePercent = Math.Min(FullCharge, UltimatePercent + percent);

        /// <summary>Runs a change and announces it when Burnout starts or ends because of it.</summary>
        private void ChangeFatigue(Action change)
        {
            bool wasInBurnout = IsInBurnout;
            change();
            AnnounceBurnout(wasInBurnout);
        }

        private void AnnounceBurnout(bool wasInBurnout)
        {
            if (IsInBurnout != wasInBurnout) _events.Publish(new BurnoutChanged(PlayerId, IsInBurnout));
        }
    }
}
