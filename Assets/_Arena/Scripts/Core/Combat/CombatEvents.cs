namespace Arena.Core
{
    public readonly struct HitLanded : IGameEvent
    {
        public HitLanded(string attackerId, string targetId, float damage, bool isHeadShot)
        {
            AttackerId = attackerId;
            TargetId = targetId;
            Damage = damage;
            IsHeadShot = isHeadShot;
        }

        public string AttackerId { get; }
        public string TargetId { get; }
        /// <summary>With every bonus already in it.</summary>
        public float Damage { get; }
        public bool IsHeadShot { get; }
    }

    /// <summary>The first hit of a chain landed: the combo is running.</summary>
    public readonly struct ComboStarted : IGameEvent
    {
        public ComboStarted(string playerId) => PlayerId = playerId;

        public string PlayerId { get; }
    }

    /// <summary>A hit after a valid combo, without a pause. If it completes another combo, that event follows.</summary>
    public readonly struct ComboContinued : IGameEvent
    {
        public ComboContinued(string playerId, float fatigueRecovered)
        {
            PlayerId = playerId;
            FatigueRecovered = fatigueRecovered;
        }

        public string PlayerId { get; }
        public float FatigueRecovered { get; }
    }

    /// <summary>All the hits landed. The recovery is zero when <see cref="ComboContinued"/> has already told it.</summary>
    public readonly struct ComboCompleted : IGameEvent
    {
        public ComboCompleted(string playerId, string comboId, float fatigueRecovered)
        {
            PlayerId = playerId;
            ComboId = comboId;
            FatigueRecovered = fatigueRecovered;
        }

        public string PlayerId { get; }
        public string ComboId { get; }
        public float FatigueRecovered { get; }
    }

    /// <summary>The combo broke. The penalty is above zero only for a heavy finisher.</summary>
    public readonly struct ComboMissed : IGameEvent
    {
        public ComboMissed(string playerId, float fatiguePenalty)
        {
            PlayerId = playerId;
            FatiguePenalty = fatiguePenalty;
        }

        public string PlayerId { get; }
        public float FatiguePenalty { get; }
    }

    /// <summary>A valid combo was closed with E.</summary>
    public readonly struct SignatureCancelUsed : IGameEvent
    {
        public SignatureCancelUsed(string playerId, string comboId)
        {
            PlayerId = playerId;
            ComboId = comboId;
        }

        public string PlayerId { get; }
        public string ComboId { get; }
    }

    public readonly struct BurnoutChanged : IGameEvent
    {
        public BurnoutChanged(string playerId, bool active)
        {
            PlayerId = playerId;
            Active = active;
        }

        public string PlayerId { get; }
        public bool Active { get; }
    }

    public readonly struct FighterEliminated : IGameEvent
    {
        public FighterEliminated(string playerId, string attackerId)
        {
            PlayerId = playerId;
            AttackerId = attackerId;
        }

        public string PlayerId { get; }
        public string AttackerId { get; }
    }

    public readonly struct MatchEnded : IGameEvent
    {
        /// <summary>Used when the last fighters fall together.</summary>
        public const int NoTeam = -1;

        public MatchEnded(int winningTeam) => WinningTeam = winningTeam;

        public int WinningTeam { get; }
    }

    /// <summary>While the in-match menu is open the player does not control the fighter.</summary>
    public readonly struct MatchMenuChanged : IGameEvent
    {
        public MatchMenuChanged(bool isOpen) => IsOpen = isOpen;

        public bool IsOpen { get; }
    }
}
