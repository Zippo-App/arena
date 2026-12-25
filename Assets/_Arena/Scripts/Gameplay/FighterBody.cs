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
        private static readonly Vector3 MuzzleOffset = new Vector3(0.35f, 1.3f, 0.4f);

        private readonly CharacterController _collider;
        private readonly MovementRuleset _movement;
        private Vector3 _dashVelocity;
        private float _dashSecondsLeft;
        private float _verticalSpeed;
        private float _liftSpeed;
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
            if (animation != null) fighter.MoveStarted += animation.Play;
            Animation = animation;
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

        public void Tick(float deltaSeconds)
        {
            Transform.rotation = Quaternion.Euler(0f, Controller.Yaw, 0f);

            Vector3 horizontal = _dashSecondsLeft > 0f ? _dashVelocity : Controller.MoveDirection * Fighter.MoveSpeed;
            _dashSecondsLeft -= deltaSeconds;
            _verticalSpeed = NextVerticalSpeed(deltaSeconds);

            _collider.Move((horizontal + Vector3.up * _verticalSpeed) * deltaSeconds);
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
            if (meters > 0f) MoveFast(direction, meters, PushMetersPerSecond);
            if (liftMeters > 0f) _liftSpeed = SpeedToReach(liftMeters);
        }

        /// <summary>To call once per frame, after every movement.</summary>
        public void Animate(float deltaSeconds)
        {
            Vector3 position = Transform.position;
            if (deltaSeconds > 0f)
            {
                Vector3 velocity = (position - _lastPosition) / deltaSeconds;
                Animation?.Tick(new FighterPose(velocity, Controller.Pitch, Fighter.IsInBurnout), deltaSeconds);
                Moved?.Invoke(velocity, deltaSeconds);
            }
            _lastPosition = position;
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
            if (Animation == null) Transform.gameObject.SetActive(false);
            else Animation.Die(MetersAboveGround());
        }

        /// <summary>Back on its feet after <see cref="Remove"/>, or simply back in its place.</summary>
        public void Return(Vector3 position)
        {
            Transform.gameObject.SetActive(true);
            Teleport(position);
            _dashSecondsLeft = 0f;
            _lastPosition = position;
        }

        private float MetersAboveGround()
        {
            bool isAboveGround = Physics.Raycast(Transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit ground, 20f);
            return isAboveGround ? Mathf.Max(0f, ground.distance - 0.2f) : 0f;
        }
    }
}
