namespace Arena.Core
{
    /// <summary>Enters and leaves the training area. The result arrives as an event.</summary>
    public interface ITrainingService
    {
        /// <param name="characterId">Null for the usual character.</param>
        void Enter(string characterId = null);
        void Leave();
    }

    /// <summary>Rules that the training area can suspend for the player.</summary>
    public enum TrainingAid
    {
        /// <summary>No move costs Fatigue.</summary>
        FreeMoves = 0,
        /// <summary>The Ultimate is always charged.</summary>
        UltimateReady = 1,
        /// <summary>Every hit that lands is already a valid combo, so E can always close it.</summary>
        InstantCombo = 2
    }

    /// <summary>What the menu of the training area can change while the player fights.</summary>
    public interface ITrainingControls
    {
        /// <summary>Keeps the place in the area. Everything else starts again.</summary>
        void SelectCharacter(string characterId);
        void StartBurnout();
        /// <summary>It also ends a Burnout.</summary>
        void ResetFatigue();
        bool IsOn(TrainingAid aid);
        /// <summary>It stays on also when the character changes.</summary>
        void Set(TrainingAid aid, bool on);
    }

    /// <summary>The player is entering the training area: until <see cref="TrainingEnded"/> nothing else can start.</summary>
    public readonly struct TrainingStarted : IGameEvent { }

    /// <summary>Published when the player leaves the training area, or when it could not be opened.</summary>
    public readonly struct TrainingEnded : IGameEvent
    {
        public TrainingEnded(bool hasFailed) => HasFailed = hasFailed;

        public bool HasFailed { get; }
    }

    /// <summary>The player now controls another fighter, which replaces the one before.</summary>
    public readonly struct LocalFighterChanged : IGameEvent
    {
        public LocalFighterChanged(IFighterView fighter) => Fighter = fighter;

        public IFighterView Fighter { get; }
    }
}
