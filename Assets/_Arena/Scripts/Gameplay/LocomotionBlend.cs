using System;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Decides how much of each run to show and at which point of the cycle, so the feet stay on the ground.
    /// All the runs share one cycle: changing direction never changes the foot that is down.
    /// </summary>
    public sealed class LocomotionBlend
    {
        /// <summary>How fast the legs follow a change of the velocity, per second.</summary>
        private const float Sharpness = 16f;
        /// <summary>Under this part of the full speed the steps get shorter instead of slower.</summary>
        private const float FullStride = 0.55f;
        private const float DegreesBetweenRuns = 360f / MotionData.Directions;

        private readonly float _metersPerSecond;
        private readonly float _cycleSeconds;
        private readonly float[] _weights = new float[MotionData.Directions];

        public LocomotionBlend(float metersPerSecond, float cycleSeconds)
        {
            _metersPerSecond = metersPerSecond;
            _cycleSeconds = cycleSeconds;
            _weights[0] = 1f;
        }

        /// <summary>Of each run, clockwise from the one that goes forward. They add up to 1.</summary>
        public ReadOnlySpan<float> Weights => _weights;
        /// <summary>How much of the runs against standing still.</summary>
        public float RunWeight { get; private set; }
        /// <summary>From 0 to 1. Zero is when the left foot lands.</summary>
        public float Phase { get; private set; }
        /// <summary>What the legs show now, right and forward.</summary>
        public Vector2 Velocity { get; private set; }

        /// <summary>The velocity is seen by the fighter: right and forward.</summary>
        public void Tick(Vector2 velocity, float deltaSeconds)
        {
            Velocity = Vector2.Lerp(velocity, Velocity, Mathf.Exp(-Sharpness * deltaSeconds));
            float speed = Velocity.magnitude / _metersPerSecond;
            RunWeight = Mathf.Clamp01(speed / FullStride);
            if (RunWeight < 0.01f)
            {
                // Every start begins with a step, not in the middle of one.
                RunWeight = 0f;
                Phase = 0f;
                return;
            }

            Phase = Mathf.Repeat(Phase + deltaSeconds / _cycleSeconds * (speed / RunWeight), 1f);

            float angle = Mathf.Repeat(Mathf.Atan2(Velocity.x, Velocity.y) * Mathf.Rad2Deg, 360f) / DegreesBetweenRuns;
            int first = Mathf.FloorToInt(angle) % MotionData.Directions;
            float next = angle - Mathf.Floor(angle);
            Array.Clear(_weights, 0, _weights.Length);
            _weights[first] = 1f - next;
            _weights[(first + 1) % MotionData.Directions] += next;
        }
    }
}
