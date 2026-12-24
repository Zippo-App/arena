using System;
using Arena.Core;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Finds steps, jumps and landings of a fighter from how it moves, so they are the same for the local
    /// player, the bots and who plays on another machine.
    /// </summary>
    public sealed class StepTracker
    {
        private const float AirborneSpeed = 2.2f;
        private const float GroundedSpeed = 0.8f;
        private const float RunningSpeed = 1.5f;
        /// <summary>Slopes also move a fighter up and down, but never this fast.</summary>
        private const float JumpSpeed = 3f;

        private readonly float _strideMeters;
        private readonly Action<StepKind, float> _onStep;
        private float _meters;
        private float _fallSpeed;
        private bool _isAirborne;

        /// <summary>The callback also receives the speed of the fall, for landings.</summary>
        public StepTracker(float strideMeters, Action<StepKind, float> onStep)
        {
            _strideMeters = strideMeters;
            _onStep = onStep;
        }

        public void Tick(Vector3 velocity, float deltaSeconds)
        {
            float vertical = Mathf.Abs(velocity.y);
            if (_isAirborne)
            {
                _fallSpeed = Mathf.Max(_fallSpeed, -velocity.y);
                // At the top of a jump the speed is also low, but the fall has not begun.
                if (vertical > GroundedSpeed || _fallSpeed < AirborneSpeed) return;
                _isAirborne = false;
                _meters = 0f;
                _onStep(StepKind.Land, _fallSpeed);
                return;
            }

            if (velocity.y > JumpSpeed || velocity.y < -JumpSpeed)
            {
                _isAirborne = true;
                _fallSpeed = 0f;
                if (velocity.y > 0f) _onStep(StepKind.Jump, 0f);
                return;
            }

            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            if (speed < RunningSpeed)
            {
                // The first step comes soon after leaving.
                _meters = _strideMeters * 0.6f;
                return;
            }
            _meters += speed * deltaSeconds;
            if (_meters < _strideMeters) return;
            _meters -= _strideMeters;
            _onStep(StepKind.Run, 0f);
        }
    }
}
