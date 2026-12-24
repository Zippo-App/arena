using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>A training target: it never attacks, and goes back to its place when it is thrown away.</summary>
    public sealed class DummyController : FighterController
    {
        private const float ArrivalMeters = 0.15f;

        private readonly Transform _body;
        private readonly Vector3 _side;
        private readonly float _patrolSpeed;
        private readonly bool _patrols;
        private float _end = 1f;

        public DummyController(Transform body, TrainingDummy dummy)
        {
            _body = body;
            Home = body.position;
            Yaw = body.eulerAngles.y;
            _side = body.right * dummy.PatrolMeters;
            _patrols = dummy.PatrolMeters > 0f;
            _patrolSpeed = dummy.PatrolSpeed;
        }

        public Vector3 Home { get; }

        public override void Tick(float deltaSeconds)
        {
            AimPoint = _body.position + _body.forward;
            Vector3 toGoal = Home + _side * _end - _body.position;
            toGoal.y = 0f;

            bool hasArrived = toGoal.magnitude <= ArrivalMeters;
            if (hasArrived) _end = -_end;
            MoveDirection = hasArrived ? Vector3.zero : toGoal.normalized * (_patrols ? _patrolSpeed : 1f);
        }
    }
}
