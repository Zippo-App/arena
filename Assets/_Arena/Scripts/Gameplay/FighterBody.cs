using System;
using Arena.Combat;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Moves a fighter in the arena.</summary>
    public sealed class FighterBody
    {
        private const float Height = 1.8f;
        private const float Radius = 0.35f;
        /// <summary>Keeps the body pressed to the ground on slopes and steps.</summary>
        private const float GroundedSpeed = -2f;
        private const float PushMetersPerSecond = 14f;
        /// <summary>Enough to hide the whole model.</summary>
        private const float UndergroundMeters = 2.1f;
        /// <summary>Part of a dash under the ground spent going down, and then again coming up.</summary>
        private const float DiggingPart = 0.3f;
        private static readonly Vector3 MuzzleOffset = new Vector3(0.35f, 1.3f, 0.4f);

        private readonly CharacterController _collider;
        private readonly MovementRuleset _movement;
        private Vector3 _dashVelocity;
        private float _dashSecondsLeft;
        private float _verticalSpeed;
        private float _liftSpeed;
        private float _undergroundSeconds;
        private float _undergroundSecondsLeft;
        private AbilityData _leap;
        private float _leapSeconds;
        private Vector3 _diveVelocity;
        private Vector3 _lastPosition;

        public FighterBody(IFighter fighter, MovementRuleset movement, GameObject model)
        {
            _movement = movement;
            Fighter = fighter;
            Transform = model.transform;
            _collider = model.AddComponent<CharacterController>();
            _collider.height = Height;
            _collider.radius = Radius;
            _collider.center = new Vector3(0f, Height / 2f, 0f);
            _lastPosition = Transform.position;

            var animation = model.GetComponentInChildren<IFighterAnimation>();
            Animation = animation;
            fighter.MoveStarted += Play;
        }

        /// <summary>Raised once per frame with the velocity and the seconds of the frame, on every machine.</summary>
        public event Action<Vector3, float> Moved;

        public IFighter Fighter { get; }
        public FighterController Controller { get; set; }
        /// <summary>Null for placeholder models.</summary>
        public IFighterAnimation Animation { get; }
        public Transform Transform { get; }
        public Collider Collider => _collider;
        public Vector3 Chest => Transform.position + Vector3.up * (Height * 0.6f);
        public Vector3 Muzzle => Transform.TransformPoint(MuzzleOffset);
        public float BodyRadius => Radius;
        /// <summary>From the line between the feet and the top of the head.</summary>
        public float MetersFrom(Vector3 point)
        {
            Vector3 offset = point - Transform.position;
            offset.y -= Mathf.Clamp(offset.y, 0f, Height);
            return offset.magnitude;
        }

        /// <summary>During a dash under the ground nothing can hit it.</summary>
        public bool IsUnderground => _undergroundSecondsLeft > 0f;

        public bool CanBeHitBy(FighterBody attacker) =>
            Fighter.IsAlive && !IsUnderground && Fighter.Team != attacker.Fighter.Team;

        /// <summary>A move begins: the gesture, and what the body does during its windup. Called on every machine.</summary>
        public void Play(AbilityData ability)
        {
            Animation?.Play(ability);
            if (ability.IsUnderground)
                _undergroundSeconds = _undergroundSecondsLeft = ability.WindupSeconds + ability.RangeMeters / ability.MetersPerSecond;
            if (ability.Delivery != AbilityDelivery.Dive) return;
            _leap = ability;
            _leapSeconds = 0f;
            _dashSecondsLeft = 0f;
        }

        /// <summary>From the top of the leap. It lasts until something is in the way or <see cref="EndDive"/>.</summary>
        public void Dive(Vector3 direction, float metersPerSecond)
        {
            _leap = null;
            _diveVelocity = direction * metersPerSecond;
        }

        public void EndDive()
        {
            _diveVelocity = Vector3.zero;
            _verticalSpeed = 0f;
        }

        public void Tick(float deltaSeconds)
        {
            Transform.rotation = Quaternion.Euler(0f, Controller.Yaw, 0f);
            if (_leap != null)
            {
                TickLeap(deltaSeconds);
                return;
            }
            if (_diveVelocity != Vector3.zero)
            {
                if (_collider.Move(_diveVelocity * deltaSeconds) != CollisionFlags.None) EndDive();
                return;
            }

            Vector3 horizontal = _dashSecondsLeft > 0f ? _dashVelocity : Controller.MoveDirection * Fighter.MoveSpeed;
            _dashSecondsLeft -= deltaSeconds;
            _verticalSpeed = NextVerticalSpeed(deltaSeconds);

            _collider.Move((horizontal + Vector3.up * _verticalSpeed) * deltaSeconds);
        }

        /// <summary>Up, then still in the air until the dive. If the dive never comes, it falls.</summary>
        private void TickLeap(float deltaSeconds)
        {
            float risingSeconds = Mathf.Clamp(_leap.LeapSeconds - _leapSeconds, 0f, deltaSeconds);
            _collider.Move(Vector3.up * (_leap.LeapMeters / _leap.LeapSeconds * risingSeconds));
            _leapSeconds += deltaSeconds;
            _verticalSpeed = 0f;
            // The release is decided elsewhere and can be a frame late.
            if (_leapSeconds > _leap.WindupSeconds + 0.1f) _leap = null;
        }

        private float NextVerticalSpeed(float deltaSeconds)
        {
            if (_liftSpeed > 0f)
            {
                float speed = _liftSpeed;
                _liftSpeed = 0f;
                return speed;
            }
            if (_collider.isGrounded)
                return Controller.WantsToJump ? SpeedToReach(_movement.JumpHeightMeters) : GroundedSpeed;

            bool hitsCeiling = _verticalSpeed > 0f && (_collider.collisionFlags & CollisionFlags.Above) != 0;
            return (hitsCeiling ? 0f : _verticalSpeed) - _movement.Gravity * deltaSeconds;
        }

        private float SpeedToReach(float meters) => Mathf.Sqrt(2f * _movement.Gravity * meters);

        public void Dash(AbilityData ability)
        {
            Vector3 direction = ability.DashDirection == DashDirection.Backward ? Transform.forward * -1f
                : Controller.MoveDirection.sqrMagnitude > 0.01f ? Controller.MoveDirection.normalized
                : Transform.forward;
            MoveFast(direction, ability.RangeMeters, ability.MetersPerSecond);
        }

        /// <summary>Thrown by a hit. The direction is horizontal.</summary>
        public void Push(Vector3 direction, float meters, float liftMeters)
        {
            // Nothing stops a leap or a dive.
            if (_leap != null || _diveVelocity != Vector3.zero) return;
            if (meters > 0f) MoveFast(direction, meters, PushMetersPerSecond);
            if (liftMeters > 0f) _liftSpeed = SpeedToReach(liftMeters);
        }

        /// <summary>To call once per frame, after every movement.</summary>
        public void Animate(float deltaSeconds)
        {
            Vector3 position = Transform.position;
            _undergroundSecondsLeft = Mathf.Max(0f, _undergroundSecondsLeft - deltaSeconds);
            if (deltaSeconds > 0f)
            {
                Vector3 velocity = (position - _lastPosition) / deltaSeconds;
                Animation?.Tick(new FighterPose(velocity, Controller.Pitch, Fighter.IsInBurnout, DepthMeters()), deltaSeconds);
                Moved?.Invoke(velocity, deltaSeconds);
            }
            _lastPosition = position;
        }

        /// <summary>Quickly down, along the way, and quickly up.</summary>
        private float DepthMeters()
        {
            if (!IsUnderground) return 0f;
            float left = _undergroundSecondsLeft / _undergroundSeconds;
            return UndergroundMeters * Mathf.SmoothStep(0f, 1f, Mathf.Min(left, 1f - left) / DiggingPart);
        }

        private void MoveFast(Vector3 direction, float meters, float metersPerSecond)
        {
            _dashVelocity = direction * metersPerSecond;
            _dashSecondsLeft = meters / metersPerSecond;
        }

        /// <summary>For a body moved by another machine. Physics.SyncTransforms has to follow.</summary>
        public void Follow(Vector3 position, float yaw) =>
            Transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

        public void Teleport(Vector3 position)
        {
            // While enabled, the CharacterController would bring the body back.
            _collider.enabled = false;
            Transform.position = position;
            _collider.enabled = true;
        }

        /// <summary>Models that can move fall and stay in the arena, without blocking anything.</summary>
        public void Remove()
        {
            _collider.enabled = false;
            StopMoving();
            if (Animation == null) Transform.gameObject.SetActive(false);
            else Animation.Die(MetersAboveGround());
        }

        /// <summary>Back on its feet after <see cref="Remove"/>, or simply back in its place.</summary>
        public void Return(Vector3 position)
        {
            Transform.gameObject.SetActive(true);
            Teleport(position);
            StopMoving();
            _lastPosition = position;
        }

        private void StopMoving()
        {
            _dashSecondsLeft = 0f;
            _undergroundSecondsLeft = 0f;
            _leap = null;
            EndDive();
        }

        private float MetersAboveGround()
        {
            bool isAboveGround = Physics.Raycast(Transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit ground, 20f);
            return isAboveGround ? Mathf.Max(0f, ground.distance - 0.2f) : 0f;
        }
    }
}
