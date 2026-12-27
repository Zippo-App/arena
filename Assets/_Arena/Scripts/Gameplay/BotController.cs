using System.Collections.Generic;
using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// A simulated opponent. It uses the same commands as a player, so it pays Fatigue,
    /// enters Burnout and has to land its combos like everyone else.
    /// </summary>
    public sealed class BotController : FighterController
    {
        /// <summary>Above this difference the target is on another floor.</summary>
        private const float FloorHeight = 2f;
        /// <summary>Above this difference the bot looks for a way, and follows it until almost at the same height.</summary>
        private const float WayBeginsHeight = 1.2f;
        private const float WayEndsHeight = 0.4f;
        private const float LookAheadMeters = 1.5f;
        /// <summary>On a known way the walls are already avoided: only what has just appeared matters.</summary>
        private const float LookAheadOnTheWayMeters = 0.6f;
        /// <summary>Vertical part of the normal: what is flatter than this is a slope, not a wall.</summary>
        private const float WalkableNormal = 0.7f;
        private const float DropAheadMeters = 1f;
        private const float DropHeight = 1f;
        /// <summary>At the height of the target, or lower, even a slope down would only lead away.</summary>
        private const float KeptDropHeight = 0.3f;
        private const float MinDropHeight = 0.15f;
        /// <summary>As far as a dodge can go.</summary>
        private const float DodgeMeters = 4f;
        /// <summary>What stops the legs can be too low for the chest.</summary>
        private const float KneeMeters = 0.6f;
        private const float KneeRadius = 0.2f;
        /// <summary>Who has gone nowhere for this long tries something else.</summary>
        private const float StuckSeconds = 1f;
        private const float StuckMeters = 0.5f;
        /// <summary>Within these the bot is standing on the head of the target.</summary>
        private const float OnTopMeters = 1f;
        private const float OnTopHeight = 1.2f;
        private const float OverheadHeight = 2.6f;
        private const float SecondsBetweenWays = 0.3f;
        private const int GroundPointsPerFrame = 150;
        /// <summary>Not the next point but one further, or every corner of the squares would be followed.</summary>
        private const int WayPointsAhead = 2;
        private const float LookAheadRadius = 0.3f;
        /// <summary>Directions to try, nearest first, when something is in the way.</summary>
        private static readonly float[] DetourDegrees = { 0f, 40f, -40f, 80f, -80f, 120f, -120f };

        private readonly FighterBody _body;
        private readonly IReadOnlyList<FighterBody> _bodies;
        private readonly BotData _data;
        private readonly IReadOnlyList<ComboDefinition> _combos;
        private readonly AbilityData _utility;
        /// <summary>Zero when the heavy attack goes as far as the arena.</summary>
        private readonly float _heavyReach;
        private readonly Vector2 _engagementRange;
        private readonly WalkableGround _ground;
        private readonly List<Vector3> _way = new List<Vector3>();
        private float _wayAge = float.PositiveInfinity;
        private bool _isChangingFloor;
        private float _allowedDrop = DropHeight;
        private Vector3 _lastProgress;
        private float _secondsWithoutProgress;
        private float _freeingSecondsLeft;
        private IReadOnlyList<CombatInput> _sequence;
        private int _nextInput;
        private float _pauseSecondsLeft;
        private float _strafeSecondsLeft;
        private float _strafeSide = 1f;
        private Vector3 _aimError;

        public BotController(
            FighterBody body, IReadOnlyList<FighterBody> bodies, CharacterData character, BotData data,
            IReadOnlyList<ComboDefinition> combos, Vector2 engagementRange, WalkableGround ground)
        {
            _body = body;
            _bodies = bodies;
            _data = data;
            _combos = combos;
            _ground = ground;
            _utility = character.GetAbility(CombatInput.Utility);
            AbilityData heavy = character.GetAbility(CombatInput.Heavy);
            _heavyReach = heavy.Shape == AreaShape.Cone ? heavy.RangeMeters : 0f;
            // Who has a short heavy attack fights nearer.
            _engagementRange = _heavyReach > 0f
                ? new Vector2(Mathf.Min(engagementRange.x, _heavyReach * 0.5f), Mathf.Min(engagementRange.y, _heavyReach)) : engagementRange;
            Yaw = body.Transform.eulerAngles.y;
            _pauseSecondsLeft = RandomIn(data.PauseSeconds);
        }

        private bool IsCautious => _body.Fighter.Fatigue > _data.CautiousFatigue;

        public override void Restart(Vector3 position, float yaw)
        {
            base.Restart(position, yaw);
            _sequence = null;
            _pauseSecondsLeft = RandomIn(_data.PauseSeconds);
            _isChangingFloor = false;
            _lastProgress = position;
            _secondsWithoutProgress = _freeingSecondsLeft = 0f;
            ForgetWay();
        }

        public override void Tick(float deltaSeconds)
        {
            if (!_ground.IsComplete) _ground.Grow(_body.Transform.position, GroundPointsPerFrame);
            FighterBody target = NearestEnemy();
            if (target == null)
            {
                Stop();
                return;
            }

            Vector3 toTarget = target.Transform.position - _body.Transform.position;
            bool isOnOtherFloor = Mathf.Abs(toTarget.y) > FloorHeight;
            toTarget.y = 0f;
            // One can be exactly above the other.
            if (toTarget.sqrMagnitude < 0.01f) toTarget = _body.Transform.forward * 0.1f;
            Yaw = Quaternion.LookRotation(toTarget).eulerAngles.y;
            AimOrigin = _body.Chest;
            AimPoint = target.Chest + _aimError;
            bool seesTarget = Sees(target);

            // Who jumps has not changed floor.
            Vector3 targetGround = target.Transform.position + Vector3.down * target.MetersAboveGround();
            float climb = targetGround.y - _body.Transform.position.y;
            _allowedDrop = Mathf.Clamp(KeptDropHeight - climb, MinDropHeight, DropHeight);
            Move(toTarget, seesTarget, isOnOtherFloor, deltaSeconds);
            _isChangingFloor = Mathf.Abs(climb) > (_isChangingFloor ? WayEndsHeight : WayBeginsHeight);
            NoticeWhenStuck(deltaSeconds);
            if (_isChangingFloor || !seesTarget || _freeingSecondsLeft > 0f) FollowWay(targetGround, deltaSeconds);
            else ForgetWay();
            if (IsOnTopOf(target)) StepDown(target);
            _pauseSecondsLeft -= deltaSeconds;
            if (seesTarget && _pauseSecondsLeft <= 0f && !_body.Fighter.IsBusy) Attack(toTarget.magnitude);
        }

        private void Move(Vector3 toTarget, bool seesTarget, bool isOnOtherFloor, float deltaSeconds)
        {
            _strafeSecondsLeft -= deltaSeconds;
            if (_strafeSecondsLeft <= 0f)
            {
                _strafeSecondsLeft = RandomIn(_data.StrafeSeconds);
                _strafeSide = Random.value < 0.5f ? -1f : 1f;
                if (!IsCautious && Random.value < _data.DodgeChance && CanDodge()) _body.Fighter.TryUse(CombatInput.Dodge);
            }

            float distance = toTarget.magnitude;
            float comfortable = (_engagementRange.x + _engagementRange.y) / 2f;
            bool isTooClose = distance < _engagementRange.x;
            // Right under a raised floor the target can not be seen: stepping back opens the view.
            float approach = isTooClose && (seesTarget || isOnOtherFloor) ? -1f
                : !seesTarget || distance > comfortable ? 1f
                : 0f;
            Vector3 forward = toTarget / distance;
            Vector3 side = Vector3.Cross(Vector3.up, forward) * _strafeSide;
            MoveDirection = AroundObstacles((forward * approach + side).normalized, LookAheadMeters);
        }

        private bool IsOnTopOf(FighterBody target)
        {
            float height = _body.Transform.position.y - target.Transform.position.y;
            return height > OnTopHeight && height < OverheadHeight
                && FlatDistance(_body.Transform.position, target.Transform.position) < OnTopMeters;
        }

        /// <summary>A head is not a floor. Every side is a drop, so this looks at nothing else.</summary>
        private void StepDown(FighterBody target)
        {
            Vector3 away = _body.Transform.position - target.Transform.position;
            away.y = 0f;
            MoveDirection = away.sqrMagnitude > 0.0001f ? away.normalized : _body.Transform.right * _strafeSide;
            WantsToJump = false;
        }

        /// <summary>A jump, and for a moment the way to the target: both leave a corner where every step is closed.</summary>
        private void NoticeWhenStuck(float deltaSeconds)
        {
            WantsToJump = false;
            _freeingSecondsLeft -= deltaSeconds;
            Vector3 place = _body.Transform.position;
            // A move that is under way slows the body, and says nothing about the ground.
            if (!_body.Fighter.IsBusy) _secondsWithoutProgress += deltaSeconds;
            if (FlatDistance(place, _lastProgress) > StuckMeters)
            {
                _lastProgress = place;
                _secondsWithoutProgress = 0f;
            }
            if (_secondsWithoutProgress < StuckSeconds) return;
            _secondsWithoutProgress = 0f;
            _freeingSecondsLeft = StuckSeconds;
            WantsToJump = true;
        }

        /// <summary>False when the dodge would end off the floor of the target.</summary>
        private bool CanDodge()
        {
            for (float meters = DropAheadMeters; meters <= DodgeMeters; meters += DropAheadMeters)
            {
                if (IsWall(MoveDirection, meters)) return true;
                if (IsDrop(MoveDirection, meters)) return false;
            }
            return true;
        }

        /// <summary>When the target is on another floor, or hidden, the way there replaces the straight line.</summary>
        private void FollowWay(Vector3 targetGround, float deltaSeconds)
        {
            Vector3 place = _body.Transform.position;
            _allowedDrop = DropHeight;
            _wayAge += deltaSeconds;
            if (_wayAge >= SecondsBetweenWays)
            {
                _wayAge = 0f;
                _ground.TryFindWay(place, targetGround, _way);
            }
            // The points that have been reached, or passed.
            while (_way.Count > 1 && FlatDistance(place, _way[1]) <= FlatDistance(_way[0], _way[1])) _way.RemoveAt(0);
            if (_way.Count == 0) return;

            Vector3 next = _way[Mathf.Min(WayPointsAhead, _way.Count) - 1] - place;
            next.y = 0f;
            if (next.sqrMagnitude > 0.01f) MoveDirection = AroundObstacles(next.normalized, LookAheadOnTheWayMeters);
        }

        private void ForgetWay()
        {
            _way.Clear();
            _wayAge = float.PositiveInfinity;
        }

        private static float FlatDistance(Vector3 from, Vector3 to) => new Vector2(to.x - from.x, to.z - from.z).magnitude;

        private Vector3 AroundObstacles(Vector3 direction, float meters)
        {
            bool isOnGround = !_body.IsAirborne;
            foreach (float degrees in DetourDegrees)
            {
                // The side of the strafe comes first, so the bot goes around instead of shaking in place.
                Vector3 detour = Quaternion.Euler(0f, degrees * _strafeSide, 0f) * direction;
                if (!IsWall(detour, meters) && !(isOnGround && IsDrop(detour, DropAheadMeters))) return detour;
            }
            return isOnGround && IsDrop(direction, DropAheadMeters) ? Vector3.zero : direction;
        }

        /// <summary>A slope in front is not in the way.</summary>
        private bool IsWall(Vector3 direction, float meters) =>
            IsWall(_body.Chest, LookAheadRadius, direction, meters)
            || IsWall(_body.Transform.position + Vector3.up * KneeMeters, KneeRadius, direction, meters);

        private static bool IsWall(Vector3 from, float radius, Vector3 direction, float meters) =>
            Physics.SphereCast(from, radius, direction, out RaycastHit hit, meters) && hit.normal.y < WalkableNormal;

        /// <summary>Nobody walks off a floor by mistake: to go down there is a way.</summary>
        private bool IsDrop(Vector3 direction, float meters) =>
            !Physics.Raycast(_body.Transform.position + Vector3.up * 0.5f + direction * meters, Vector3.down, 0.5f + _allowedDrop);

        private void Attack(float distance)
        {
            IFighter fighter = _body.Fighter;
            _aimError = Random.insideUnitSphere * _data.AimErrorMeters;

            if (fighter.UltimatePercent >= 100f && fighter.TryUse(CombatInput.Ultimate)) return;
            if (!IsCautious && fighter.CancellableComboId != null && fighter.TryUse(CombatInput.Signature)) return;

            if (_sequence == null)
            {
                if (!IsCautious && Random.value < _data.AbilityChance)
                {
                    CombatInput input = Random.value < 0.5f ? CombatInput.Signature : CombatInput.Utility;
                    if (input == CombatInput.Signature || Reaches(_utility, distance))
                    {
                        fighter.TryUse(input);
                        return;
                    }
                }
                ChooseSequence(distance);
            }
            if (!fighter.TryUse(_sequence[_nextInput])) _nextInput = _sequence.Count;
            else _nextInput++;
            if (_nextInput < _sequence.Count) return;

            _sequence = null;
            _pauseSecondsLeft = RandomIn(_data.PauseSeconds);
        }

        /// <summary>What stays around the bot is wasted on a distant target, unless it heals.</summary>
        private static bool Reaches(AbilityData ability, float distance) =>
            !ability.IsAroundUser || ability.Lingering.HealPercent > 0f || distance <= ability.RadiusMeters;

        private void ChooseSequence(float distance)
        {
            bool heavyReaches = _heavyReach <= 0f || distance <= _heavyReach;
            List<ComboDefinition> usable = _combos
                .Where(combo => (!IsCautious && heavyReaches) || combo.Inputs.All(input => input == CombatInput.Light))
                .ToList();
            _sequence = usable.Count > 0 ? usable[Random.Range(0, usable.Count)].Inputs : new[] { CombatInput.Light };
            _nextInput = 0;
        }

        private FighterBody NearestEnemy()
        {
            FighterBody nearest = null;
            float nearestDistance = float.PositiveInfinity;
            foreach (FighterBody body in _bodies)
            {
                if (!body.Fighter.IsAlive || body.Fighter.Team == _body.Fighter.Team) continue;
                float distance = (body.Transform.position - _body.Transform.position).sqrMagnitude;
                if (distance >= nearestDistance) continue;
                nearest = body;
                nearestDistance = distance;
            }
            return nearest;
        }

        private bool Sees(FighterBody target) =>
            !Physics.Linecast(_body.Chest, target.Chest, out RaycastHit hit) || hit.collider == target.Collider;

        private static float RandomIn(Vector2 range) => Random.Range(range.x, range.y);
    }
}
