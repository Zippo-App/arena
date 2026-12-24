using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Guests move their own fighter, so the host checks that they do not go faster than the
    /// rules allow. The margin absorbs positions that arrive in bursts.
    /// </summary>
    public sealed class MovementBudget
    {
        private const float SpeedMargin = 1.5f;
        private const float MaxSavedMeters = 8f;

        private readonly float _metersPerSecond;
        private float _available = MaxSavedMeters;

        public MovementBudget(float moveSpeed) => _metersPerSecond = moveSpeed * SpeedMargin;

        public void Tick(float deltaSeconds)
        {
            if (_available < MaxSavedMeters)
                _available = Mathf.Min(MaxSavedMeters, _available + _metersPerSecond * deltaSeconds);
        }

        /// <summary>For dashes, which are faster than running.</summary>
        public void Grant(float meters) => _available += meters;

        public bool TrySpend(float meters)
        {
            if (meters > _available) return false;
            _available -= meters;
            return true;
        }
    }
}
