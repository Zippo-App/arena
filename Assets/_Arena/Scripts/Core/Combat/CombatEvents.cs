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

    /// <summary>MS and MD that land in a row give Fatigue back. If the hit also completes a combo, that event follows.</summary>
    public readonly struct FatigueRecovered : IGameEvent
    {
        public FatigueRecovered(string playerId, float amount)
        {
            PlayerId = playerId;
            Amount = amount;
        }

        public string PlayerId { get; }
        public float Amount { get; }
    }

    /// <summary>All the hits landed: E can close the combo.</summary>
    public readonly struct ComboCompleted : IGameEvent
    {
        public ComboCompleted(string playerId, string comboId)
        {
            PlayerId = playerId;
            ComboId = comboId;
        }

        public string PlayerId { get; }
        public string ComboId { get; }
    }

    /// <summary>An attack missed and the combo broke.</summary>
    public readonly struct ComboMissed : IGameEvent
    {
        public ComboMissed(string playerId) => PlayerId = playerId;

        public string PlayerId { get; }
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

    /// <summary>A round is over and another one follows. After the last one there is only <see cref="MatchEnded"/>.</summary>
    public readonly struct RoundEnded : IGameEvent
    {
        public RoundEnded(int winningTeam) => WinningTeam = winningTeam;

        /// <summary><see cref="MatchEnded.NoTeam"/> for a draw.</summary>
        public int WinningTeam { get; }
    }

    /// <summary>Everybody is back in place. Not published for the first round, which begins with <see cref="MatchStarted"/>.</summary>
    public readonly struct RoundStarted : IGameEvent
    {
        public RoundStarted(int number) => Number = number;

        public int Number { get; }
    }

    /// <summary>Published once per second while a round has a time limit.</summary>
    public readonly struct RoundTimeChanged : IGameEvent
    {
        public RoundTimeChanged(int secondsLeft) => SecondsLeft = secondsLeft;

        public int SecondsLeft { get; }
    }

    /// <summary>While the in-match menu is open the player does not control the fighter.</summary>
    public readonly struct MatchMenuChanged : IGameEvent
    {
        public MatchMenuChanged(bool isOpen) => IsOpen = isOpen;

        public bool IsOpen { get; }
    }
}
