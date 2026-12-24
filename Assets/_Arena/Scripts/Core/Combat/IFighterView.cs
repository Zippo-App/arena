using System.Collections.Generic;

namespace Arena.Core
{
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
        /// <summary>Hits landed so far in the current combo.</summary>
        IReadOnlyList<CombatInput> ComboHits { get; }
        /// <summary>The valid combo that E can close right now, or null.</summary>
        string CancellableComboId { get; }
    }
}
