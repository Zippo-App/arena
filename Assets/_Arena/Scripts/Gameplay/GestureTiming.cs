using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Stretches the clip of a gesture on the times of its ability. Every clip has the hit at the same point,
    /// so the times can change in the data without touching the clip.
    /// </summary>
    public static class GestureTiming
    {
        /// <summary>Part of the clip that comes before the hit.</summary>
        public const float HitPoint = 0.4f;
        /// <summary>After the hit the clip plays a little faster than it was made, to keep the fight quick.</summary>
        private const float FollowThroughSpeed = 1.4f;

        /// <summary>Second of the clip to show. With no windup the clip fills the whole ability.</summary>
        public static float ClipSeconds(float elapsed, float windup, float recovery, float clipLength)
        {
            if (windup <= 0f) return clipLength * Mathf.Clamp01(elapsed / Mathf.Max(recovery, 0.01f));

            float hit = clipLength * HitPoint;
            float seconds = elapsed < windup
                ? hit * Mathf.Max(elapsed, 0f) / windup
                : hit + (elapsed - windup) * FollowThroughSpeed;
            return Mathf.Min(seconds, clipLength);
        }
    }
}
