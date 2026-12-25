using System;
using System.Collections.Generic;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Two walls at the sides of a point, seen from their short side by who raises them. They are solid
    /// while they wait, then close on the middle and hit once everybody they meet.
    /// </summary>
    public sealed class ClosingWalls
    {
        /// <summary>Who stands higher than the walls is safe, and who is on a lower floor too.</summary>
        private const float DepthMeters = 1.5f;
        private const int Sides = 2;

        private readonly AbilityData _ability;
        private readonly IReadOnlyList<FighterBody> _bodies;
        private readonly FighterBody _owner;
        private readonly EffectPool _effects;
        private readonly Vector3 _center;
        private readonly Vector3 _forward;
        private readonly Vector3 _right;
        private readonly GameObject[] _visuals = new GameObject[Sides];
        private readonly Barrier[] _barriers = new Barrier[Sides];
        private readonly HashSet<FighterBody> _alreadyHit = new HashSet<FighterBody>();
        private float _waitSeconds;
        private float _distance;
        private bool _isSolid = true;

        public ClosingWalls(
            FighterBody owner, AbilityData ability, GameObject prefab, AttackPlacement placement,
            IReadOnlyList<FighterBody> bodies, EffectPool effects, Transform parent)
        {
            _owner = owner;
            _ability = ability;
            _bodies = bodies;
            _effects = effects;
            Prefab = prefab;
            _center = placement.Position;
            _forward = placement.Direction;
            _right = Vector3.Cross(Vector3.up, _forward);
            _waitSeconds = ability.ImpactDelaySeconds;
            _distance = Shape.DistanceMeters;

            var size = new Vector3(Shape.ThicknessMeters, Shape.HeightMeters, ability.LengthMeters);
            MakeRoom();
            for (int side = 0; side < Sides; side++)
            {
                // Each wall shows its inner face to the other.
                _visuals[side] = effects.Take(prefab, PlaceOf(side), Quaternion.LookRotation(_forward * SignOf(side)));
                _visuals[side].transform.localScale = size;
                _barriers[side] = new Barrier(parent, PlaceOf(side), _forward, size);
            }
        }

        public GameObject Prefab { get; }
        public IReadOnlyList<GameObject> Visuals => _visuals;
        private ClosingWallsShape Shape => _ability.ClosingWalls;

        public bool Contains(Collider collider) =>
            _isSolid && (_barriers[0].Collider == collider || _barriers[1].Collider == collider);

        /// <summary>Returns true when the walls have met.</summary>
        public bool Tick(float deltaSeconds, Action<FighterBody, Vector3> onHit)
        {
            _waitSeconds -= deltaSeconds;
            if (_waitSeconds > 0f) return false;
            RemoveBarriers();

            float previous = _distance;
            _distance = Mathf.Max(0f, _distance - Shape.DistanceMeters / Shape.ClosingSeconds * deltaSeconds);
            for (int side = 0; side < Sides; side++) _visuals[side].transform.position = PlaceOf(side);
            foreach (FighterBody body in _bodies)
            {
                if (_alreadyHit.Contains(body) || !body.CanBeHitBy(_owner) || !IsSwept(body, _distance, previous, out float side)) continue;
                _alreadyHit.Add(body);
                onHit(body, _right * -Mathf.Sign(side));
            }
            return _distance <= 0f;
        }

        public void Remove()
        {
            RemoveBarriers();
            foreach (GameObject visual in _visuals) _effects.Return(Prefab, visual);
        }

        private static float SignOf(int side) => side == 0 ? 1f : -1f;

        /// <summary>The walls touch in the middle with their inner faces.</summary>
        private Vector3 PlaceOf(int side) => _center + _right * (SignOf(side) * (_distance + Shape.ThicknessMeters / 2f));

        private void RemoveBarriers()
        {
            if (!_isSolid) return;
            _isSolid = false;
            foreach (Barrier barrier in _barriers) barrier.Remove();
        }

        /// <summary>True for who is between the two positions of a wall. The side is negative on the left.</summary>
        private bool IsSwept(FighterBody body, float from, float to, out float side)
        {
            Vector3 offset = body.Transform.position - _center;
            side = Vector3.Dot(offset, _right);
            return offset.y >= -DepthMeters && offset.y <= Shape.HeightMeters
                && Mathf.Abs(Vector3.Dot(offset, _forward)) <= _ability.LengthMeters / 2f + body.BodyRadius
                && Mathf.Abs(side) >= from - body.BodyRadius
                && Mathf.Abs(side) <= to + Shape.ThicknessMeters + body.BodyRadius;
        }

        /// <summary>Nobody stays inside a wall that rises: they end up on its nearest side.</summary>
        private void MakeRoom()
        {
            float half = Shape.ThicknessMeters / 2f;
            foreach (FighterBody body in _bodies)
            {
                if (!body.Fighter.IsAlive || !IsSwept(body, _distance, _distance, out float side)) continue;
                float middle = _distance + half;
                float place = Mathf.Abs(side) < middle ? middle - half - body.BodyRadius : middle + half + body.BodyRadius;
                body.Teleport(body.Transform.position + _right * (Mathf.Sign(side) * place - side));
            }
        }
    }
}
