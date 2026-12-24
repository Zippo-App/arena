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
        private readonly FighterBody _body;
        private readonly IReadOnlyList<FighterBody> _bodies;
        private readonly BotData _data;
        private readonly IReadOnlyList<ComboDefinition> _combos;
        private readonly Vector2 _engagementRange;
        private IReadOnlyList<CombatInput> _sequence;
        private int _nextInput;
        private float _pauseSecondsLeft;
        private float _strafeSecondsLeft;
        private float _strafeSide = 1f;
        private Vector3 _aimError;

        public BotController(
            FighterBody body, IReadOnlyList<FighterBody> bodies, BotData data,
            IReadOnlyList<ComboDefinition> combos, Vector2 engagementRange)
        {
            _body = body;
            _bodies = bodies;
            _data = data;
            _combos = combos;
            _engagementRange = engagementRange;
            Yaw = body.Transform.eulerAngles.y;
            _pauseSecondsLeft = RandomIn(data.PauseSeconds);
        }

        private bool IsCautious => _body.Fighter.Fatigue > _data.CautiousFatigue;

        public override void Tick(float deltaSeconds)
        {
            FighterBody target = NearestEnemy();
            if (target == null)
            {
                Stop();
                return;
            }

            Vector3 toTarget = target.Transform.position - _body.Transform.position;
            toTarget.y = 0f;
            Yaw = Quaternion.LookRotation(toTarget).eulerAngles.y;
            AimPoint = target.Chest + _aimError;
            bool seesTarget = Sees(target);

            Move(toTarget, seesTarget, deltaSeconds);
            _pauseSecondsLeft -= deltaSeconds;
            if (seesTarget && _pauseSecondsLeft <= 0f && !_body.Fighter.IsBusy) Attack();
        }

        private void Move(Vector3 toTarget, bool seesTarget, float deltaSeconds)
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
            float approach = !seesTarget || distance > comfortable ? 1f : distance < _engagementRange.x ? -1f : 0f;
            Vector3 forward = toTarget / distance;
            Vector3 side = Vector3.Cross(Vector3.up, forward) * _strafeSide;
            MoveDirection = (forward * approach + side).normalized;
        }

        private void Attack()
        {
            IFighter fighter = _body.Fighter;
            _aimError = Random.insideUnitSphere * _data.AimErrorMeters;

            if (fighter.UltimatePercent >= 100f && fighter.TryUse(CombatInput.Ultimate)) return;
            if (!IsCautious && fighter.CancellableComboId != null && fighter.TryUse(CombatInput.Signature)) return;

            if (_sequence == null)
            {
                if (!IsCautious && Random.value < _data.AbilityChance)
                {
                    fighter.TryUse(Random.value < 0.5f ? CombatInput.Signature : CombatInput.Utility);
                    return;
                }
                ChooseSequence();
            }
            if (!fighter.TryUse(_sequence[_nextInput])) _nextInput = _sequence.Count;
            else _nextInput++;
            if (_nextInput < _sequence.Count) return;

            _sequence = null;
            _pauseSecondsLeft = RandomIn(_data.PauseSeconds);
        }

        private void ChooseSequence()
        {
            List<ComboDefinition> usable = _combos
                .Where(combo => !IsCautious || combo.Inputs.All(input => input == CombatInput.Light))
                .ToList();
            _sequence = usable.Count > 0 ? usable[Random.Range(0, usable.Count)].Inputs : new[] { CombatInput.Light };
            _nextInput = 0;
        }

        private FighterBody NearestEnemy() =>
            _bodies.Where(body => body.Fighter.IsAlive && body.Fighter.Team != _body.Fighter.Team)
                .OrderBy(body => (body.Transform.position - _body.Transform.position).sqrMagnitude)
                .FirstOrDefault();

        private bool Sees(FighterBody target) =>
            !Physics.Linecast(_body.Chest, target.Chest, out RaycastHit hit) || hit.collider == target.Collider;

        private static float RandomIn(Vector2 range) => Random.Range(range.x, range.y);
    }
}
