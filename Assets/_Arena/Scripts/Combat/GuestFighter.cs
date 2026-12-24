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
            float health, float fatigue, float ultimatePercent, bool isInBurnout,
            IReadOnlyList<CombatInput> comboHits, string cancellableComboId)
        {
            Health = health;
            Fatigue = fatigue;
            UltimatePercent = ultimatePercent;
            IsInBurnout = isInBurnout;
            ComboHits = comboHits;
            CancellableComboId = cancellableComboId;
        }

        public float Health { get; }
        public float Fatigue { get; }
        public float UltimatePercent { get; }
        public bool IsInBurnout { get; }
        public IReadOnlyList<CombatInput> ComboHits { get; }
        public string CancellableComboId { get; }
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
        private readonly FatigueRuleset _fatigueRules;
        private readonly MoveSequence _moves;
        private FighterState _state;
        private bool _isDefeated;
        private float _hideCancelSeconds;
        private float _hideUltimateSeconds;

        public GuestFighter(MatchPlayer player, bool isLocal, CharacterData character, FatigueRuleset fatigueRules, ComboRuleset comboRules)
        {
            _player = player;
            _character = character;
            _fatigueRules = fatigueRules;
            IsLocal = isLocal;
            _state = new FighterState(character.MaxHealth, player.Fatigue, player.UltimatePercent, false, Array.Empty<CombatInput>(), null);

            _moves = new MoveSequence(character, comboRules, CanUse, () => CancellableComboId);
            _moves.Started += OnMoveStarted;
            _moves.Released += ability => Released?.Invoke(new AbilityRelease(ability, Fighter.NoComboAttack));
        }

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
        public float MaxFatigue => _fatigueRules.MaxFatigue;
        public bool IsInBurnout => _state.IsInBurnout;
        public float UltimatePercent => _hideUltimateSeconds > 0f ? 0f : _state.UltimatePercent;
        public IReadOnlyList<CombatInput> ComboHits => _state.ComboHits;
        public string CancellableComboId => _hideCancelSeconds > 0f ? null : _state.CancellableComboId;
        public bool IsBusy => _moves.IsBusy;
        public float MoveSpeed => _character.MoveSpeed * (IsInBurnout ? _fatigueRules.BurnoutMoveSpeedMultiplier : 1f);

        public void Apply(FighterState state)
        {
            _state = state;
            if (state.CancellableComboId == null) _hideCancelSeconds = 0f;
            if (state.UltimatePercent < FullCharge) _hideUltimateSeconds = 0f;
        }

        /// <summary>Final: values that were still travelling cannot bring the fighter back.</summary>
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

        private bool CanUse(CombatInput input) =>
            IsAlive
            && (!IsInBurnout || _fatigueRules.InputsAllowedInBurnout.Contains(input))
            && (input != CombatInput.Ultimate || UltimatePercent >= FullCharge);

        private void OnMoveStarted(CombatInput input, string cancelledCombo)
        {
            if (cancelledCombo != null) _hideCancelSeconds = ConfirmationSeconds;
            if (input == CombatInput.Ultimate) _hideUltimateSeconds = ConfirmationSeconds;
            Used?.Invoke(input);
        }
    }
}
