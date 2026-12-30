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
        public const float EyesMeters = 1.65f;
        /// <summary>Inside the body, so a search from here does not find it.</summary>
        private const float GroundSearchHeight = 0.2f;
        /// <summary>Keeps the body pressed to the ground on slopes and steps.</summary>
        private const float GroundedSpeed = -2f;
        public const float PushMetersPerSecond = 14f;
        /// <summary>Enough to hide the whole model.</summary>
        private const float UndergroundMeters = 2.1f;
        /// <summary>Part of a dash under the ground spent going down, and then again coming up.</summary>
        private const float DiggingPart = 0.3f;
        /// <summary>Higher than a step. Nearer to the ground it is running, not flying.</summary>
        private const float AirborneMeters = 0.4f;
        private const float SlamMetersPerSecond = 24f;
        /// <summary>Running down a slope the body often leaves the ground for a moment. It can still jump for this long.</summary>
        private const float JumpToleranceSeconds = 0.15f;
        private static readonly Vector3 MuzzleOffset = new Vector3(0.35f, 1.3f, 0.4f);

        private readonly CharacterController _collider;
        private readonly MovementRuleset _movement;
        private Vector3 _dashVelocity;
        private float _dashSecondsLeft;
        private float _verticalSpeed;
        private float _liftSpeed;
        private float _secondsLeftToJump;
        private float _undergroundSeconds;
        private float _undergroundSecondsLeft;
        private AbilityData _leap;
        private float _leapSeconds;
        private Vector3 _diveVelocity;
        /// <summary>A dash that stays at the same height.</summary>
        private bool _isGliding;
        /// <summary>Decided when a dash begins in the air: at the end it jumps to this height.</summary>
        private float _jumpAfterDashMeters;
        private float _secondsToFlip = float.PositiveInfinity;
        private bool _isSlammed;
        /// <summary>How fast it falls until the ground: 1 is normal.</summary>
        private float _fallMultiplier = 1f;
        private Vector3 _pullCenter;
        private float _pullMetersPerSecond;
        private float _pullRadius;
        private float _pullHeight;
        private float _pullSecondsLeft;
        private Vector3 _lastPosition;
        private bool _wasStunned;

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
        /// <summary>Where a shot is seen to start. Aim and hits always use <see cref="Muzzle"/>, the same on every machine.</summary>
        public Vector3 VisibleMuzzle => Animation?.Palm ?? Muzzle;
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

        /// <summary>Lifted, jumping or falling. It looks at the ground, so it is the same on every machine.</summary>
        public bool IsAirborne =>
            !IsUnderground && !Physics.Raycast(
                Transform.position + Vector3.up * GroundSearchHeight, Vector3.down, GroundSearchHeight + AirborneMeters, Physics.AllLayers);

        public bool CanBeHitBy(FighterBody attacker) =>
            Fighter.IsAlive && !IsUnderground && Fighter.Team != attacker.Fighter.Team;

        /// <summary>A move begins: the gesture, and what the body does during its windup. Called on every machine.</summary>
        public void Play(AbilityData ability)
        {
            Animation?.Play(ability);
            bool dashesInAir = ability.HasAirDash && IsAirborne;
            _jumpAfterDashMeters = dashesInAir ? ability.AirJumpMeters : 0f;
            _secondsToFlip = dashesInAir ? ability.WindupSeconds + ability.DashMeters(true) / ability.MetersPerSecond : float.PositiveInfinity;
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
                _secondsLeftToJump = 0f;
                TickLeap(deltaSeconds);
                return;
            }
            if (_diveVelocity != Vector3.zero)
            {
                _secondsLeftToJump = 0f;
                if (_collider.Move(_diveVelocity * deltaSeconds) != CollisionFlags.None) EndDive();
                return;
            }

            bool isDashing = _dashSecondsLeft > 0f;
            Vector3 horizontal = isDashing ? _dashVelocity : _isSlammed ? Vector3.zero : Controller.MoveDirection * Fighter.MoveSpeed;
            _dashSecondsLeft -= deltaSeconds;
            _verticalSpeed = NextVerticalSpeed(deltaSeconds);
            if (_isGliding && isDashing) _verticalSpeed = 0f;
            if (_isGliding && _dashSecondsLeft <= 0f) EndGlide();

            float vertical = _verticalSpeed < 0f && !_isSlammed ? _verticalSpeed * _fallMultiplier : _verticalSpeed;
            _collider.Move((horizontal + PullVelocity(deltaSeconds) + Vector3.up * vertical) * deltaSeconds);
        }

        private void EndGlide()
        {
            _isGliding = false;
            if (_jumpAfterDashMeters > 0f) _liftSpeed = SpeedToReach(_jumpAfterDashMeters);
            _jumpAfterDashMeters = 0f;
        }

        /// <summary>Added to the steps of the player, who can resist but not ignore it.</summary>
        private Vector3 PullVelocity(float deltaSeconds)
        {
            if (_pullSecondsLeft <= 0f) return Vector3.zero;
            _pullSecondsLeft -= deltaSeconds;
            Vector3 toCenter = _pullCenter - Transform.position;
            float height = Mathf.Abs(toCenter.y);
            toCenter.y = 0f;
            float distance = toCenter.magnitude;
            if (height > _pullHeight || distance > _pullRadius + Radius || distance < 0.01f || deltaSeconds <= 0f) return Vector3.zero;
            return toCenter / distance * Mathf.Min(_pullMetersPerSecond, distance / deltaSeconds);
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
                _secondsLeftToJump = 0f;
                return speed;
            }
            if (_collider.isGrounded)
            {
                _isSlammed = false;
                _fallMultiplier = 1f;
            }
            if (_isSlammed) return -SlamMetersPerSecond;

            _secondsLeftToJump = _collider.isGrounded ? JumpToleranceSeconds : _secondsLeftToJump - deltaSeconds;
            if (_secondsLeftToJump > 0f && Controller.WantsToJump && !Fighter.IsStunned)
            {
                _secondsLeftToJump = 0f;
                return SpeedToReach(_movement.JumpHeightMeters);
            }
            if (_collider.isGrounded) return GroundedSpeed;

            bool hitsCeiling = _verticalSpeed > 0f && (_collider.collisionFlags & CollisionFlags.Above) != 0;
            return (hitsCeiling ? 0f : _verticalSpeed) - _movement.Gravity * deltaSeconds;
        }

        private float SpeedToReach(float meters) => Mathf.Sqrt(2f * _movement.Gravity * meters);

        public void Dash(AbilityData ability)
        {
            Vector3 direction = ability.DashDirection == DashDirection.Backward ? Transform.forward * -1f
                : Controller.MoveDirection.sqrMagnitude > 0.01f ? Controller.MoveDirection.normalized
                : Transform.forward;
            float jumpMeters = _jumpAfterDashMeters;
            _secondsLeftToJump = 0f;
            MoveFast(direction, ability.DashMeters(jumpMeters > 0f), ability.MetersPerSecond);
            _isGliding = jumpMeters > 0f;
            _jumpAfterDashMeters = jumpMeters;
        }

        /// <summary>Thrown by a hit, or carried by a wave at its speed. The direction is horizontal. With a fall multiplier it comes down more slowly, once.</summary>
        public void Push(Vector3 direction, float meters, float liftMeters, float fallMultiplier = 1f, float metersPerSecond = PushMetersPerSecond)
        {
            // Nothing stops a leap or a dive.
            if (_leap != null || _diveVelocity != Vector3.zero) return;
            if (meters > 0f) MoveFast(direction, meters, metersPerSecond);
            if (liftMeters <= 0f) return;
            StopGliding();
            _isSlammed = false;
            _liftSpeed = SpeedToReach(liftMeters);
            // Another throw while it is still up does not take the slow fall away.
            _fallMultiplier = Mathf.Min(_fallMultiplier, fallMultiplier);
        }

        /// <summary>Straight down, until the ground.</summary>
        public void Slam()
        {
            if (_leap != null || _diveVelocity != Vector3.zero) return;
            StopGliding();
            _dashSecondsLeft = 0f;
            _liftSpeed = 0f;
            _pullSecondsLeft = 0f;
            _isSlammed = !_collider.isGrounded;
        }

        /// <summary>Drawn to a place for some time, as long as it stays within the radius and the height.</summary>
        public void Pull(Vector3 center, float metersPerSecond, float radius, float height, float seconds)
        {
            _pullCenter = center;
            _pullMetersPerSecond = metersPerSecond;
            _pullRadius = radius;
            _pullHeight = height;
            _pullSecondsLeft = seconds;
        }

        private void StopGliding()
        {
            _isGliding = false;
            _jumpAfterDashMeters = 0f;
            _secondsToFlip = float.PositiveInfinity;
        }

        /// <summary>To call once per frame, after every movement.</summary>
        public void Animate(float deltaSeconds)
        {
            if (Fighter.IsStunned && !_wasStunned) StopDashing();
            _wasStunned = Fighter.IsStunned;
            Vector3 position = Transform.position;
            _undergroundSecondsLeft = Mathf.Max(0f, _undergroundSecondsLeft - deltaSeconds);
            if (deltaSeconds > 0f)
            {
                Vector3 velocity = (position - _lastPosition) / deltaSeconds;
                TickFlip(velocity, deltaSeconds);
                Animation?.Tick(new FighterPose(velocity, Controller.Pitch, Fighter.IsInBurnout, DepthMeters()), deltaSeconds);
                Moved?.Invoke(velocity, deltaSeconds);
            }
            _lastPosition = position;
        }

        /// <summary>Also the dash and the leap that are about to begin. A dive that has begun goes on.</summary>
        private void StopDashing()
        {
            _dashSecondsLeft = 0f;
            _undergroundSecondsLeft = 0f;
            _leap = null;
            StopGliding();
        }

        /// <summary>From the gesture and not from the jump, which happens only on the machine of the player.</summary>
        private void TickFlip(Vector3 velocity, float deltaSeconds)
        {
            _secondsToFlip -= deltaSeconds;
            if (_secondsToFlip > 0f) return;
            _secondsToFlip = float.PositiveInfinity;
            Animation?.Flip(velocity);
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
            _isGliding = false;
            _jumpAfterDashMeters = 0f;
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
            _liftSpeed = 0f;
            _secondsLeftToJump = 0f;
            _undergroundSecondsLeft = 0f;
            _pullSecondsLeft = 0f;
            _isSlammed = false;
            _fallMultiplier = 1f;
            StopGliding();
            _leap = null;
            EndDive();
        }

        public float MetersAboveGround()
        {
            bool isAboveGround = Physics.Raycast(Transform.position + Vector3.up * GroundSearchHeight, Vector3.down, out RaycastHit ground, 20f);
            return isAboveGround ? Mathf.Max(0f, ground.distance - GroundSearchHeight) : 0f;
        }
    }
}
