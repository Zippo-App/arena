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
        private static readonly Vector3 MuzzleOffset = new Vector3(0.35f, 1.3f, 0.4f);

        private readonly CharacterController _collider;
        private readonly MovementRuleset _movement;
        private Vector3 _dashVelocity;
        private float _dashSecondsLeft;
        private float _verticalSpeed;

        public FighterBody(IFighter fighter, MovementRuleset movement, GameObject model)
        {
            _movement = movement;
            Fighter = fighter;
            Transform = model.transform;
            _collider = model.AddComponent<CharacterController>();
            _collider.height = Height;
            _collider.radius = Radius;
            _collider.center = new Vector3(0f, Height / 2f, 0f);
        }

        public IFighter Fighter { get; }
        public FighterController Controller { get; set; }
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
            if (_collider.isGrounded)
                return Controller.WantsToJump ? Mathf.Sqrt(2f * _movement.Gravity * _movement.JumpHeightMeters) : GroundedSpeed;

            bool hitsCeiling = _verticalSpeed > 0f && (_collider.collisionFlags & CollisionFlags.Above) != 0;
            return (hitsCeiling ? 0f : _verticalSpeed) - _movement.Gravity * deltaSeconds;
        }

        /// <summary>Goes where the fighter is moving, or forward when standing still.</summary>
        public void Dash(AbilityData ability)
        {
            Vector3 direction = Controller.MoveDirection.sqrMagnitude > 0.01f
                ? Controller.MoveDirection.normalized
                : Transform.forward;
            _dashVelocity = direction * ability.MetersPerSecond;
            _dashSecondsLeft = ability.RangeMeters / ability.MetersPerSecond;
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

        public void Remove() => Transform.gameObject.SetActive(false);
    }
}
