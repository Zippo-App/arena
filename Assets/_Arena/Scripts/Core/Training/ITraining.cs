namespace Arena.Core
{
    /// <summary>Enters and leaves the training area. The result arrives as an event.</summary>
    public interface ITrainingService
    {
        void Enter();
        void Leave();
    }

    /// <summary>What the menu of the training area can change while the player fights.</summary>
    public interface ITrainingControls
    {
        /// <summary>Keeps the place in the area. Everything else starts again.</summary>
        void SelectCharacter(string characterId);
        /// <summary>The maximum starts Burnout, like in a match.</summary>
        void SetFatigue(float value);
        void StartBurnout();
        void EndBurnout();
        void FillUltimate();
        void RestoreDummies();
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
