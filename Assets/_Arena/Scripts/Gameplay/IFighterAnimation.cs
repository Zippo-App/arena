using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>What a fighter does in a frame, the same on every machine.</summary>
    public readonly struct FighterPose
    {
        public FighterPose(Vector3 velocity, float pitch, bool isTired, float depthMeters)
        {
            Velocity = velocity;
            Pitch = pitch;
            IsTired = isTired;
            DepthMeters = depthMeters;
        }

        /// <summary>Meters per second, in world space.</summary>
        public Vector3 Velocity { get; }
        /// <summary>Of the aim, in degrees. Positive looks up.</summary>
        public float Pitch { get; }
        public bool IsTired { get; }
        /// <summary>How far below the ground the model is, during a dash under it.</summary>
        public float DepthMeters { get; }
    }

    /// <summary>Implemented by character models that can move. Models without it stay still.</summary>
    public interface IFighterAnimation
    {
        /// <summary>The palm that points forward the most, for the elements that start from the hands. Null for the others.</summary>
        Vector3? Palm { get; }

        void Tick(FighterPose pose, float deltaSeconds);

        /// <summary>The hit of the gesture falls at the end of the windup of the ability.</summary>
        void Play(AbilityData ability);

        /// <summary>Reacts to a hit that comes from the given horizontal direction. Only what is seen: the body does not move.</summary>
        void React(Vector3 direction, HitFeel feel, float flashStrength);

        /// <summary>A somersault in the air, towards where the body moves.</summary>
        void Flip(Vector3 velocity);

        /// <summary>The match is won.</summary>
        void Celebrate();

        /// <summary>Falls and stays on the ground, which is at the given distance below, until the next Tick.</summary>
        void Die(float metersAboveGround);
    }
}
