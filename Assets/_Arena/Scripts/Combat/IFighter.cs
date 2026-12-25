using System;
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
        /// <summary>To pass back to <see cref="IFighter.ResolveAttack"/>, or <see cref="Fighter.NoComboAttack"/>.</summary>
        public int ComboAttackId { get; }
    }

    /// <summary>A fighter that can receive commands on this machine.</summary>
    public interface IFighter : IFighterView
    {
        /// <summary>The fighter begins the gesture of an ability.</summary>
        event Action<AbilityData> MoveStarted;
        event Action<AbilityRelease> Released;

        bool IsBusy { get; }
        float MoveSpeed { get; }
        /// <summary>It can neither move nor act.</summary>
        bool IsStunned { get; }

        /// <summary>
        /// Uses a command now, or keeps it for a moment if the fighter is still busy.
        /// Returns true only when the move starts.
        /// </summary>
        bool TryUse(CombatInput input);

        /// <summary>Every light or heavy attack must be resolved exactly once.</summary>
        void ResolveAttack(int comboAttackId, bool hit);
    }
}
