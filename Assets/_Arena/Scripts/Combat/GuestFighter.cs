using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;

namespace Arena.Combat
{
    /// <summary>What the host tells about a fighter many times per second.</summary>
    public readonly struct FighterState
    {
        public FighterState(
            float health, float fatigue, float dodgeSurchargeLeft, float ultimatePercent, bool isInBurnout,
            IReadOnlyList<CombatInput> comboHits, string cancellableComboId, IReadOnlyList<StatusStacks> statuses)
        {
            Health = health;
            Fatigue = fatigue;
            DodgeSurchargeLeft = dodgeSurchargeLeft;
            UltimatePercent = ultimatePercent;
            IsInBurnout = isInBurnout;
            ComboHits = comboHits;
            CancellableComboId = cancellableComboId;
            Statuses = statuses;
        }

        public float Health { get; }
        public float Fatigue { get; }
        public float DodgeSurchargeLeft { get; }
        public float UltimatePercent { get; }
        public bool IsInBurnout { get; }
        public IReadOnlyList<CombatInput> ComboHits { get; }
        public string CancellableComboId { get; }
        public IReadOnlyList<StatusStacks> Statuses { get; }
    }

    /// <summary>
    /// A fighter on a guest's machine. Its values come from the host. Only the timing of
    /// the moves runs here, so the local player does not feel the delay of the network.
    /// </summary>
    public sealed class GuestFighter : IFighter
    {
        private const float FullCharge = 100f;
        /// <summary>
        /// A combo or an Ultimate just used here still looks available in the values of the host.
        /// It is hidden until they catch up, but not forever, because the host may refuse the move.
        /// </summary>
        private const float ConfirmationSeconds = 1f;

        private readonly MatchPlayer _player;
        private readonly CharacterData _character;
        private readonly GameCatalog _catalog;
        private readonly MoveSequence _moves;
        private FighterState _state;
        private bool _isDefeated;
        private float _hideCancelSeconds;
        private float _hideUltimateSeconds;

        public GuestFighter(MatchPlayer player, bool isLocal, CharacterData character, GameCatalog catalog)
        {
            _player = player;
            _character = character;
            _catalog = catalog;
            IsLocal = isLocal;
            _state = StartingState();

            _moves = new MoveSequence(character, catalog.Combos, CanUse, () => CancellableComboId);
            _moves.Started += OnMoveStarted;
            _moves.Released += ability => Released?.Invoke(new AbilityRelease(ability, Fighter.NoComboAttack));
        }

        public event Action<AbilityData> MoveStarted;
        public event Action<AbilityRelease> Released;
        /// <summary>A move started here and the host has to be told.</summary>
        public event Action<CombatInput> Used;

        public string PlayerId => _player.PlayerId;
        public string DisplayName => _player.DisplayName;
        public string CharacterId => _player.CharacterId;
        public int Team => _player.Team;
        public bool IsLocal { get; }
        public bool IsAlive => !_isDefeated;
        public float Health => _isDefeated ? 0f : _state.Health;
        public float MaxHealth => _character.MaxHealth;
        public float Fatigue => _state.Fatigue;
        public float MaxFatigue => _catalog.Fatigue.MaxFatigue;
        public float DodgeSurchargeLeft => _state.DodgeSurchargeLeft;
        public bool IsInBurnout => _state.IsInBurnout;
        public float UltimatePercent => _hideUltimateSeconds > 0f ? 0f : _state.UltimatePercent;
        public IReadOnlyList<CombatInput> ComboHits => _state.ComboHits;
        public string CancellableComboId => _hideCancelSeconds > 0f ? null : _state.CancellableComboId;
        public IReadOnlyList<StatusStacks> Statuses => _state.Statuses;
        public bool IsBusy => _moves.IsBusy;
        public float MoveSpeed => _character.MoveSpeed * (IsInBurnout ? _catalog.Fatigue.BurnoutMoveSpeedMultiplier : 1f) * StatusSpeedMultiplier;

        // Read many times per frame, so without garbage.
        public bool IsStunned
        {
            get
            {
                for (int index = 0; index < _state.Statuses.Count; index++)
                    if (_catalog.TryGetStatus(_state.Statuses[index].StatusId, out StatusEffectData status) && status.Stuns) return true;
                return false;
            }
        }

        private float StatusSpeedMultiplier
        {
            get
            {
                float speed = 1f;
                for (int index = 0; index < _state.Statuses.Count; index++)
                {
                    StatusStacks active = _state.Statuses[index];
                    if (_catalog.TryGetStatus(active.StatusId, out StatusEffectData status)) speed *= StatusMeter.SpeedMultiplier(status, active.Stacks);
                }
                return speed;
            }
        }

        public void Apply(FighterState state)
        {
            _state = state;
            if (IsStunned) _moves.Interrupt();
            if (state.CancellableComboId == null) _hideCancelSeconds = 0f;
            if (state.UltimatePercent < FullCharge) _hideUltimateSeconds = 0f;
        }

        /// <summary>Everything as at the start of the match, also after being defeated.</summary>
        public void BeginRound()
        {
            _isDefeated = false;
            _hideCancelSeconds = 0f;
            _hideUltimateSeconds = 0f;
            _moves.Interrupt();
            _state = StartingState();
        }

        /// <summary>Until the next round: values that were still travelling cannot bring the fighter back.</summary>
        public void Defeat() => _isDefeated = true;

        public bool TryUse(CombatInput input) => _moves.TryUse(input);

        /// <summary>Only the host decides what was hit.</summary>
        public void ResolveAttack(int comboAttackId, bool hit)
        {
        }

        public void Tick(float deltaSeconds)
        {
            _hideCancelSeconds -= deltaSeconds;
            _hideUltimateSeconds -= deltaSeconds;
            if (IsAlive) _moves.Tick(deltaSeconds);
        }

        private FighterState StartingState() =>
            new FighterState(_character.MaxHealth, _player.Fatigue, 0f, _player.UltimatePercent, false,
                Array.Empty<CombatInput>(), null, Array.Empty<StatusStacks>());

        private bool CanUse(CombatInput input) =>
            IsAlive
            && !IsStunned
            && (!IsInBurnout || _catalog.Fatigue.InputsAllowedInBurnout.Contains(input))
            && (input != CombatInput.Ultimate || UltimatePercent >= FullCharge);

        private void OnMoveStarted(AbilityData ability, string cancelledCombo)
        {
            CombatInput input = ability.Input;
            if (cancelledCombo != null) _hideCancelSeconds = ConfirmationSeconds;
            if (input == CombatInput.Ultimate) _hideUltimateSeconds = ConfirmationSeconds;
            Used?.Invoke(input);
            MoveStarted?.Invoke(ability);
        }
    }
}
