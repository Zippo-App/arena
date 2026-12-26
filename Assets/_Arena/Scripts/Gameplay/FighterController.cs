using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Decides what a fighter does. A remote player will be one more implementation.</summary>
    public abstract class FighterController
    {
        /// <summary>On the ground, at most 1 long.</summary>
        public Vector3 MoveDirection { get; protected set; }
        public float Yaw { get; protected set; }
        /// <summary>True only in the frame in which the jump is asked.</summary>
        public bool WantsToJump { get; protected set; }
        /// <summary>Where the look starts: for a player it is on the line of the crosshair, not in the fighter.</summary>
        public Vector3 AimOrigin { get; protected set; }
        public Vector3 AimPoint { get; protected set; }

        /// <summary>How much the look goes up, in degrees.</summary>
        public float Pitch
        {
            get
            {
                Vector3 look = AimPoint - AimOrigin;
                return Mathf.Atan2(look.y, new Vector2(look.x, look.z).magnitude) * Mathf.Rad2Deg;
            }
        }

        public abstract void Tick(float deltaSeconds);

        /// <summary>A new round begins from this place.</summary>
        public virtual void Restart(Vector3 position, float yaw)
        {
            Stop();
            Yaw = yaw;
            AimOrigin = position;
            AimPoint = position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        }

        /// <summary>Called instead of Tick while the fighter must stand still.</summary>
        public void Stop()
        {
            MoveDirection = Vector3.zero;
            WantsToJump = false;
        }
    }
}
