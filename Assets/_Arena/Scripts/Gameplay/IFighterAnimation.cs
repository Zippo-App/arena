using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Implemented by character models that can move. Models without it stay still.</summary>
    public interface IFighterAnimation
    {
        /// <summary>The velocity is in meters per second, in world space.</summary>
        void Tick(Vector3 velocity, float deltaSeconds);

        /// <summary>The hit of the gesture falls at the end of the windup of the ability.</summary>
        void Play(AbilityData ability);

        /// <summary>Reacts to a hit that comes from the given horizontal direction. Only what is seen: the body does not move.</summary>
        void React(Vector3 direction, HitFeel feel, float flashStrength);

        /// <summary>Falls and stays on the ground, which is at the given distance below. Tick is not called anymore.</summary>
        void Die(float metersAboveGround);
    }
}
