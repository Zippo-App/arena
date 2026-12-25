using System;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// The front of a wave that runs along the ground. It is made of strips side by side: each follows its own
    /// ground and stops at the first obstacle, so who is behind a pillar is covered and the rest goes on.
    /// </summary>
    public sealed class WaveFront
    {
        private const float StripMeters = 1f;
        /// <summary>Lower obstacles are flooded. A slope is never this high in one step.</summary>
        private const float ObstacleHeight = 0.6f;
        private const float ObstacleClearance = 0.3f;
        /// <summary>Who is on a lower step is still in the water.</summary>
        private const float DepthMeters = 1f;
        /// <summary>It leaves from in front of the user, and brings enemies back here.</summary>
        private const float StartMeters = 1.2f;

        private readonly AbilityData _ability;
        private readonly Vector3 _origin;
        private readonly Vector3 _direction;
        private readonly Vector3 _side;
        private readonly Func<Vector3, float, Vector3> _onGround;
        private readonly Func<Vector3, Vector3, float, bool> _isBlocked;
        private readonly Vector3[] _strips;
        /// <summary>How far each strip gets.</summary>
        private readonly float[] _ends;
        private readonly float _halfDepth;
        private float _meters;

        /// <param name="onGround">The ground under a point, or the given height when there is none.</param>
        /// <param name="isBlocked">Whether something stops the wave from a point, in a direction, within some meters.</param>
        public WaveFront(
            AbilityData ability, Vector3 origin, Vector3 direction,
            Func<Vector3, float, Vector3> onGround, Func<Vector3, Vector3, float, bool> isBlocked)
        {
            _ability = ability;
            _origin = origin;
            _direction = direction;
            _side = Vector3.Cross(Vector3.up, direction);
            _onGround = onGround;
            _isBlocked = isBlocked;
            _halfDepth = ability.RadiusMeters;
            _meters = Mathf.Min(StartMeters, ability.RangeMeters);

            int count = Mathf.Max(1, Mathf.RoundToInt(ability.LengthMeters / StripMeters));
            _strips = new Vector3[count];
            _ends = new float[count];
            Vector3 chest = origin + Vector3.up * ObstacleHeight;
            for (int index = 0; index < count; index++)
            {
                float across = SideMeters(index);
                Vector3 toSide = _side * Mathf.Sign(across);
                // What is beyond a wall at the side of the user never starts.
                bool starts = Mathf.Abs(across) < 0.01f || !isBlocked(chest, toSide, Mathf.Abs(across));
                _ends[index] = starts && !isBlocked(chest + _side * across, direction, _meters) ? ability.RangeMeters : 0f;
                _strips[index] = onGround(PointOf(index), origin.y);
            }
        }

        /// <summary>On the ground, in the middle of the front.</summary>
        public Vector3 Center
        {
            get
            {
                Vector3 center = _origin + _direction * _meters;
                center.y = _strips[_strips.Length / 2].y;
                return center;
            }
        }

        /// <summary>How far an enemy on the front can still go with it. The front is deep, so where they stand matters.</summary>
        public float MetersToCarry(FighterBody body, bool isReturning)
        {
            float forward = Vector3.Dot(body.Transform.position - _origin, _direction);
            return Mathf.Max(0f, isReturning ? forward - StartMeters : _ability.RangeMeters - forward);
        }

        /// <summary>Negative meters take it back. False when it can not go on.</summary>
        public bool Advance(float meters)
        {
            _meters = Mathf.Clamp(_meters + meters, 0f, _ability.RangeMeters);
            bool goesOn = false;
            for (int index = 0; index < _strips.Length; index++)
            {
                if (_meters > _ends[index]) continue;
                Vector3 before = _strips[index];
                Vector3 next = PointOf(index);
                next.y = before.y;
                if (meters > 0f && _isBlocked(before + Vector3.up * ObstacleHeight, _direction, meters + ObstacleClearance))
                {
                    _ends[index] = _meters - meters;
                    continue;
                }
                _strips[index] = _onGround(next, before.y);
                goesOn = true;
            }
            return meters > 0f ? goesOn && _meters < _ability.RangeMeters : _meters > StartMeters;
        }

        public bool Touches(FighterBody body)
        {
            Vector3 offset = body.Transform.position - (_origin + _direction * _meters);
            float across = Vector3.Dot(offset, _side);
            if (Mathf.Abs(across) > _ability.LengthMeters / 2f + body.BodyRadius) return false;
            if (Mathf.Abs(Vector3.Dot(offset, _direction)) > _halfDepth + body.BodyRadius) return false;

            int strip = Mathf.Clamp(Mathf.FloorToInt((across / _ability.LengthMeters + 0.5f) * _strips.Length), 0, _strips.Length - 1);
            float above = body.Transform.position.y - _strips[strip].y;
            return _meters <= _ends[strip] && above >= -DepthMeters && above <= _ability.HeightMeters;
        }

        private Vector3 PointOf(int strip) => _origin + _direction * _meters + _side * SideMeters(strip);

        private float SideMeters(int strip) => ((strip + 0.5f) / _strips.Length - 0.5f) * _ability.LengthMeters;
    }
}
