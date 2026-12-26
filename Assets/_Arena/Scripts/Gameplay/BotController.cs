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
        private const float LookAheadMeters = 1.5f;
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
        private IReadOnlyList<CombatInput> _sequence;
        private int _nextInput;
        private float _pauseSecondsLeft;
        private float _strafeSecondsLeft;
        private float _strafeSide = 1f;
        private Vector3 _aimError;

        public BotController(
            FighterBody body, IReadOnlyList<FighterBody> bodies, CharacterData character, BotData data,
            IReadOnlyList<ComboDefinition> combos, Vector2 engagementRange)
        {
            _body = body;
            _bodies = bodies;
            _data = data;
            _combos = combos;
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
        }

        public override void Tick(float deltaSeconds)
        {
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

            Move(toTarget, seesTarget, isOnOtherFloor, deltaSeconds);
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
                if (!IsCautious && Random.value < _data.DodgeChance) _body.Fighter.TryUse(CombatInput.Dodge);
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
            MoveDirection = AroundObstacles((forward * approach + side).normalized);
        }

        private Vector3 AroundObstacles(Vector3 direction)
        {
            foreach (float degrees in DetourDegrees)
            {
                // The side of the strafe comes first, so the bot goes around instead of shaking in place.
                Vector3 detour = Quaternion.Euler(0f, degrees * _strafeSide, 0f) * direction;
                if (!Physics.SphereCast(_body.Chest, LookAheadRadius, detour, out _, LookAheadMeters)) return detour;
            }
            return direction;
        }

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
