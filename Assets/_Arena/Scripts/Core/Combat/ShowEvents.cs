namespace Arena.Core
{
    // What can be seen and heard. Every machine publishes these on its own while it draws the match:
    // they never travel on the network and nothing in the rules depends on them.

    /// <summary>A place in the arena, in meters. This module does not know the engine.</summary>
    public readonly struct WorldPoint
    {
        public WorldPoint(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float X { get; }
        public float Y { get; }
        public float Z { get; }
    }

    /// <summary>Where the fighters are on the screen of this machine.</summary>
    public interface IFighterPlaces
    {
        /// <summary>Just over the head. False when nobody could see it: under the ground, eliminated or behind something.</summary>
        bool TryGetOverhead(IFighterView fighter, out WorldPoint point);
    }

    public enum EffectMoment
    {
        /// <summary>It leaves the fighter, or its signal appears on the ground.</summary>
        Launch = 0,
        /// <summary>It explodes, strikes or hits something.</summary>
        Impact = 1
    }

    public readonly struct EffectShown : IGameEvent
    {
        public EffectShown(string ownerId, string abilityId, EffectMoment moment, WorldPoint point)
        {
            OwnerId = ownerId;
            AbilityId = abilityId;
            Moment = moment;
            Point = point;
        }

        public string OwnerId { get; }
        public string AbilityId { get; }
        public EffectMoment Moment { get; }
        public WorldPoint Point { get; }
    }

    /// <summary>A fighter begins the gesture of an ability.</summary>
    public readonly struct GestureShown : IGameEvent
    {
        public GestureShown(string playerId, string abilityId, WorldPoint point)
        {
            PlayerId = playerId;
            AbilityId = abilityId;
            Point = point;
        }

        public string PlayerId { get; }
        public string AbilityId { get; }
        public WorldPoint Point { get; }
    }

    /// <summary>A hit with the place where it landed and the place it came from.</summary>
    public readonly struct HitShown : IGameEvent
    {
        public HitShown(string attackerId, string targetId, float damage, bool isHeadShot, WorldPoint point, WorldPoint from)
        {
            AttackerId = attackerId;
            TargetId = targetId;
            Damage = damage;
            IsHeadShot = isHeadShot;
            Point = point;
            From = from;
        }

        public string AttackerId { get; }
        public string TargetId { get; }
        public float Damage { get; }
        public bool IsHeadShot { get; }
        public WorldPoint Point { get; }
        public WorldPoint From { get; }
    }

    public enum StepKind
    {
        Run = 0,
        Jump = 1,
        Land = 2
    }

    public readonly struct StepShown : IGameEvent
    {
        public StepShown(string playerId, StepKind kind, WorldPoint point)
        {
            PlayerId = playerId;
            Kind = kind;
            Point = point;
        }

        public string PlayerId { get; }
        public StepKind Kind { get; }
        public WorldPoint Point { get; }
    }

    /// <summary>Published once per second before the fight, and with zero when it begins.</summary>
    public readonly struct CountdownChanged : IGameEvent
    {
        public CountdownChanged(int secondsLeft) => SecondsLeft = secondsLeft;

        public int SecondsLeft { get; }
    }

    /// <summary>The crosshair of the local player has just moved on or off a structure that MD can throw.</summary>
    public readonly struct StructureAimed : IGameEvent
    {
        public StructureAimed(bool isAimed) => IsAimed = isAimed;

        public bool IsAimed { get; }
    }

    public enum InterfaceTouch
    {
        Hover = 0,
        Click = 1
    }

    /// <summary>The pointer is on a button, or has pressed it.</summary>
    public readonly struct InterfaceTouched : IGameEvent
    {
        public InterfaceTouched(InterfaceTouch touch) => Touch = touch;

        public InterfaceTouch Touch { get; }
    }
}
