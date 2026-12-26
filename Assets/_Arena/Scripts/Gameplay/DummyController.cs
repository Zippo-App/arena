using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>A training target. It goes back to its place when it is thrown away, and can shoot straight ahead.</summary>
    public sealed class DummyController : FighterController
    {
        private const float ArrivalMeters = 0.15f;

        private readonly FighterBody _body;
        private readonly Vector3 _side;
        private readonly float _patrolSpeed;
        private readonly bool _patrols;
        private readonly float _secondsBetweenShots;
        private float _end = 1f;
        private float _shotSecondsLeft;

        public DummyController(FighterBody body, TrainingDummy dummy)
        {
            _body = body;
            Home = body.Transform.position;
            Yaw = body.Transform.eulerAngles.y;
            _side = body.Transform.right * dummy.PatrolMeters;
            _patrols = dummy.PatrolMeters > 0f;
            _patrolSpeed = dummy.PatrolSpeed;
            _secondsBetweenShots = dummy.SecondsBetweenShots;
            _shotSecondsLeft = _secondsBetweenShots;
        }

        public Vector3 Home { get; }

        public override void Tick(float deltaSeconds)
        {
            AimOrigin = _body.Chest;
            AimPoint = _body.Muzzle + _body.Transform.forward;
            Vector3 toGoal = Home + _side * _end - _body.Transform.position;
            toGoal.y = 0f;

            bool hasArrived = toGoal.magnitude <= ArrivalMeters;
            if (hasArrived) _end = -_end;
            MoveDirection = hasArrived ? Vector3.zero : toGoal.normalized * (_patrols ? _patrolSpeed : 1f);
            Shoot(deltaSeconds);
        }

        private void Shoot(float deltaSeconds)
        {
            if (_secondsBetweenShots <= 0f) return;
            _shotSecondsLeft -= deltaSeconds;
            if (_shotSecondsLeft > 0f) return;
            _shotSecondsLeft += _secondsBetweenShots;
            _body.Fighter.TryUse(CombatInput.Light);
        }
    }
}
