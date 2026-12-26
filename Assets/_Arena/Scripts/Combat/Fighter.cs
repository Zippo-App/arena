using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Data;

namespace Arena.Combat
{
    /// <summary>
    /// The rules of one fighter, without movement or physics. Online it runs on the host,
    /// while the other machines follow it with a <see cref="GuestFighter"/>.
    /// </summary>
    public sealed class Fighter : IFighter
    {
        public const int NoComboAttack = 0;
        private const float FullCharge = 100f;

        private readonly MatchPlayer _player;
        private readonly CharacterData _character;
        private readonly FatigueRuleset _fatigueRules;
        private readonly ComboRuleset _comboRules;
        private readonly UltimateRuleset _ultimateRules;
        private readonly IEventBus _events;
        private FatigueMeter _fatigue;
        private readonly ComboTracker _combo;
        private readonly StatusMeter _statuses = new StatusMeter();

        private readonly MoveSequence _moves;
        private int _currentAttackId;
        private float _cancelSecondsLeft;
        private bool _keepsUltimate;
        private float _minHealth;

        public Fighter(
            MatchPlayer player, bool isLocal, CharacterData character,
            FatigueRuleset fatigueRules, ComboRuleset comboRules, UltimateRuleset ultimateRules, IEventBus events,
            float? maxHealth = null)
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
            _combo.Continued += () => _events.Publish(new ComboContinued(PlayerId, _fatigue.RecoverFromConsecutiveHit()));
            _combo.Completed += OnComboCompleted;
            _combo.Missed += OnComboMissed;

            _moves = new MoveSequence(character, comboRules, CanUse, () => CancellableComboId);
            _moves.Started += OnMoveStarted;
            _moves.Released += ability => Released?.Invoke(new AbilityRelease(ability, _currentAttackId));

            _statuses.Damaged += (sourceId, damage) => StatusDamaged?.Invoke(sourceId, damage);

            IsLocal = isLocal;
            MaxHealth = maxHealth ?? character.MaxHealth;
            Health = MaxHealth;
            UltimatePercent = player.UltimatePercent;
        }

        public event Action<AbilityData> MoveStarted;
        public event Action<AbilityRelease> Released;
        /// <summary>A status effect wants to deal damage: who caused it and how much.</summary>
        public event Action<string, float> StatusDamaged;

        public string PlayerId => _player.PlayerId;
        public string DisplayName => _player.DisplayName;
        public string CharacterId => _player.CharacterId;
        public int Team => _player.Team;
        public bool IsLocal { get; }
        public bool IsAlive => Health > 0f;
        public float Health { get; private set; }
        public float MaxHealth { get; }
        public float Fatigue => _fatigue.Value;
        public float MaxFatigue => _fatigueRules.MaxFatigue;
        public bool IsInBurnout => _fatigue.IsInBurnout;
        public float UltimatePercent { get; private set; }
        public float DodgeSurchargeLeft => _fatigue.DodgeSurchargeLeft;
        public IReadOnlyList<CombatInput> ComboHits => _combo.Hits;
        public string CancellableComboId { get; private set; }
        public IReadOnlyList<StatusStacks> Statuses => _statuses.Stacks;

        public bool IsBusy => _moves.IsBusy;
        public float MoveSpeed => _character.MoveSpeed * _fatigue.MoveSpeedMultiplier * _statuses.MoveSpeedMultiplier;

        public bool IsStunned => _statuses.IsStunned;

        public bool TryUse(CombatInput input) => _moves.TryUse(input);

        public void ResolveAttack(int comboAttackId, bool hit)
        {
            if (comboAttackId != NoComboAttack) ChangeFatigue(() => _combo.Resolve(comboAttackId, hit));
        }

        public void OnDamageDealt(float damage) => Charge(damage * _ultimateRules.PercentPerDamage);

        /// <summary>Returns the damage after the effects on this fighter.</summary>
        public float TakeDamage(float damage)
        {
            if (!IsAlive || damage <= 0f) return 0f;
            float taken = damage * _statuses.DamageTakenMultiplier;
            Health = Math.Max(_minHealth, Health - taken);
            _fatigue.OnDamageTaken();
            return taken;
        }

        public void Heal(float health)
        {
            if (IsAlive && health > 0f) Health = Math.Min(MaxHealth, Health + health);
        }

        public void AddStatus(StatusEffectData status, int stacks, string sourceId)
        {
            _statuses.Add(status, stacks, sourceId);
            // An attack that never leaves is a miss.
            if (status.Stuns && _moves.Interrupt()) ResolveAttack(_currentAttackId, false);
        }

        /// <summary>Only for training: full Health and no status effects, also after being eliminated.</summary>
        public void Restore()
        {
            Health = MaxHealth;
            _statuses.Clear();
        }

        /// <summary>Everything as at the start of the match, also after being eliminated.</summary>
        public void BeginRound()
        {
            Restore();
            _moves.Interrupt();
            _combo.Reset();
            CloseCancelWindow();
            ChangeFatigue(() => _fatigue = new FatigueMeter(_fatigueRules, _player.Fatigue));
            UltimatePercent = _player.UltimatePercent;
        }

        /// <summary>Only for training. The maximum starts Burnout, any other value ends it.</summary>
        public void SetFatigue(float value) => ChangeFatigue(() => _fatigue.Set(value));

        /// <summary>Only for training: damage never eliminates this fighter.</summary>
        public void Survive() => _minHealth = 1f;

        /// <summary>Only for training.</summary>
        public void Set(TrainingAid aid, bool on)
        {
            switch (aid)
            {
                case TrainingAid.FreeMoves:
                    _fatigue.IsFree = on;
                    break;
                case TrainingAid.UltimateReady:
                    _keepsUltimate = on;
                    if (on) UltimatePercent = FullCharge;
                    break;
                case TrainingAid.InstantCombo:
                    _combo.IsInstant = on;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(aid), aid, null);
            }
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
            _moves.Tick(deltaSeconds);
            _statuses.Tick(deltaSeconds);
        }

        private bool CanUse(CombatInput input) =>
            IsAlive && !IsStunned && _fatigue.Allows(input) && (input != CombatInput.Ultimate || UltimatePercent >= FullCharge);

        private void OnMoveStarted(AbilityData ability, string cancelledCombo)
        {
            CombatInput input = ability.Input;
            // Attacking again, for example with the button held, still leaves the time to press E.
            if (!ComboTracker.Follows(input)) CloseCancelWindow();

            _currentAttackId = ComboTracker.Follows(input) ? _combo.RegisterAttack(input) : NoComboAttack;
            if (input == CombatInput.Ultimate && !_keepsUltimate) UltimatePercent = 0f;

            if (cancelledCombo == null)
            {
                ChangeFatigue(() => _fatigue.Spend(input));
            }
            else
            {
                ChangeFatigue(_fatigue.SpendSignatureCancel);
                _events.Publish(new SignatureCancelUsed(PlayerId, cancelledCombo));
            }
            MoveStarted?.Invoke(ability);
        }

        private void TickCancelWindow(float deltaSeconds)
        {
            if (CancellableComboId == null) return;
            _cancelSecondsLeft -= deltaSeconds;
            if (_cancelSecondsLeft <= 0f || IsInBurnout) CloseCancelWindow();
        }

        private void CloseCancelWindow() => CancellableComboId = null;

        private void OnComboCompleted(ComboDefinition combo, bool isFirst)
        {
            // Later in a streak the last hit has already recovered its part.
            float recovered = isFirst ? _fatigue.RecoverFromCombo() : 0f;
            CancellableComboId = combo.SignatureCancellable ? combo.Id : null;
            _cancelSecondsLeft = _comboRules.SignatureCancelWindowSeconds;
            _events.Publish(new ComboCompleted(PlayerId, combo.Id, recovered));
        }

        private void OnComboMissed(bool wasHeavyFinisher)
        {
            _events.Publish(new ComboMissed(PlayerId, wasHeavyFinisher ? _fatigue.AddWhiffPenalty() : 0f));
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
