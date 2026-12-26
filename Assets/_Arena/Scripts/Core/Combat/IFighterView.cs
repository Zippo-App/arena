using System.Collections.Generic;

namespace Arena.Core
{
    public readonly struct StatusStacks
    {
        public StatusStacks(string statusId, int stacks)
        {
            StatusId = statusId;
            Stacks = stacks;
        }

        public string StatusId { get; }
        public int Stacks { get; }
    }

    /// <summary>What HUD, VFX and audio can read about a fighter.</summary>
    public interface IFighterView
    {
        string PlayerId { get; }
        string DisplayName { get; }
        string CharacterId { get; }
        int Team { get; }
        bool IsLocal { get; }
        bool IsAlive { get; }
        float Health { get; }
        float MaxHealth { get; }
        float Fatigue { get; }
        float MaxFatigue { get; }
        bool IsInBurnout { get; }
        float UltimatePercent { get; }
        /// <summary>Time left in which another Dodge costs more: 1 just after a Dodge, 0 when the cost is the usual one.</summary>
        float DodgeSurchargeLeft { get; }
        /// <summary>Hits landed so far in the current combo.</summary>
        IReadOnlyList<CombatInput> ComboHits { get; }
        /// <summary>The valid combo that E can close right now, or null.</summary>
        string CancellableComboId { get; }
        /// <summary>Marks left by the opponents, such as Crepa or Bruciatura.</summary>
        IReadOnlyList<StatusStacks> Statuses { get; }
    }
}
