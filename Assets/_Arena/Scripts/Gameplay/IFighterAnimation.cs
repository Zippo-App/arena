using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>What a fighter does in a frame, the same on every machine.</summary>
    public readonly struct FighterPose
    {
        public FighterPose(Vector3 velocity, float pitch, bool isTired)
        {
            Velocity = velocity;
            Pitch = pitch;
            IsTired = isTired;
        }

        /// <summary>Meters per second, in world space.</summary>
        public Vector3 Velocity { get; }
        /// <summary>Of the aim, in degrees. Positive looks up.</summary>
        public float Pitch { get; }
        public bool IsTired { get; }
    }

    /// <summary>Implemented by character models that can move. Models without it stay still.</summary>
    public interface IFighterAnimation
    {
        void Tick(FighterPose pose, float deltaSeconds);

        /// <summary>The hit of the gesture falls at the end of the windup of the ability.</summary>
        void Play(AbilityData ability);

        /// <summary>Reacts to a hit that comes from the given horizontal direction. Only what is seen: the body does not move.</summary>
        void React(Vector3 direction, HitFeel feel, float flashStrength);

        /// <summary>The match is won.</summary>
        void Celebrate();

        /// <summary>Falls and stays on the ground, which is at the given distance below, until the next Tick.</summary>
        void Die(float metersAboveGround);
    }
}
