using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>The ground covered by an ability: a circle, a strip with round ends, two strips that cross, or a cone.</summary>
    public readonly struct GroundShape
    {
        /// <summary>For abilities that do not have their own.</summary>
        public const float CommonHeightMeters = 3f;

        private readonly Vector3 _center;
        /// <summary>From the center to the end of the strip. Zero for a circle.</summary>
        private readonly Vector3 _halfLength;
        /// <summary>Of the strip that crosses the first one.</summary>
        private readonly Vector3 _crossedHalfLength;
        private readonly float _radius;
        private readonly float _heightMeters;
        /// <summary>How much a cone widens on each side for every meter. Zero for the other shapes.</summary>
        private readonly float _widening;

        /// <param name="heightMeters">With 0 it is the one of the ability.</param>
        public GroundShape(AbilityData ability, Vector3 center, Vector3 direction, float radius, float heightMeters = 0f)
        {
            _heightMeters = heightMeters > 0f ? heightMeters : ability.HeightMeters > 0f ? ability.HeightMeters : CommonHeightMeters;
            _widening = 0f;
            _center = center;
            _radius = radius;
            _crossedHalfLength = Vector3.zero;
            switch (ability.Shape)
            {
                case AreaShape.Wall:
                    _halfLength = Vector3.Cross(Vector3.up, direction) * (ability.LengthMeters / 2f);
                    break;
                case AreaShape.Cross:
                    _halfLength = Quaternion.Euler(0f, 45f, 0f) * direction * (ability.LengthMeters / 2f);
                    _crossedHalfLength = Quaternion.Euler(0f, -45f, 0f) * direction * (ability.LengthMeters / 2f);
                    break;
                case AreaShape.Line:
                    _halfLength = direction * (ability.RangeMeters / 2f);
                    break;
                case AreaShape.Cone:
                    _halfLength = direction * (ability.RangeMeters / 2f);
                    _center = center + _halfLength;
                    _widening = WideningOf(ability);
                    break;
                default:
                    _halfLength = Vector3.zero;
                    break;
            }
        }

        /// <summary>For models one meter wide that face the direction of the ability.</summary>
        public static Vector3 ScaleOf(AbilityData ability, float radius, float height)
        {
            float diameter = radius * 2f;
            switch (ability.Shape)
            {
                case AreaShape.Wall: return new Vector3(ability.LengthMeters, height, diameter);
                case AreaShape.Cross: return new Vector3(ability.LengthMeters, height, ability.LengthMeters);
                case AreaShape.Cone: return new Vector3(diameter + WideningOf(ability) * ability.RangeMeters * 2f, height, ability.RangeMeters);
                case AreaShape.Line: return new Vector3(diameter, height, ability.RangeMeters);
                default: return new Vector3(diameter, height, diameter);
            }
        }

        public bool Touches(FighterBody body)
        {
            Vector3 position = body.Transform.position;
            return Mathf.Abs(position.y - _center.y) <= _heightMeters
                && IsWithinCone(position, body.BodyRadius)
                && FromAxis(position).magnitude <= _radius + WidthAt(position) + body.BodyRadius;
        }

        private static float WideningOf(AbilityData ability) => Mathf.Tan(ability.ConeDegrees / 2f * Mathf.Deg2Rad);

        /// <summary>The wide end of a cone is an arc around its origin: without this it would reach much further. True for the other shapes.</summary>
        private bool IsWithinCone(Vector3 position, float bodyRadius)
        {
            if (_widening <= 0f) return true;
            Vector3 fromOrigin = position - (_center - _halfLength);
            fromOrigin.y = 0f;
            return fromOrigin.magnitude <= _halfLength.magnitude * 2f + bodyRadius;
        }

        /// <summary>What a cone gains at the distance of a point.</summary>
        private float WidthAt(Vector3 position)
        {
            if (_widening <= 0f) return 0f;
            float half = _halfLength.magnitude;
            return _widening * Mathf.Clamp(Vector3.Dot(position - _center, _halfLength) / half + half, 0f, half * 2f);
        }

        /// <summary>The nearest place outside, at the same height.</summary>
        public Vector3 Outside(FighterBody body)
        {
            Vector3 position = body.Transform.position;
            Vector3 offset = FromAxis(position);
            Vector3 away = offset.sqrMagnitude > 0.0001f ? offset.normalized : body.Transform.forward * -1f;
            return position + away * Mathf.Max(0f, _radius + body.BodyRadius - offset.magnitude);
        }

        /// <summary>Horizontal distance from the closest point of the strips.</summary>
        private Vector3 FromAxis(Vector3 position)
        {
            Vector3 offset = position - _center;
            offset.y = 0f;
            Vector3 first = FromStrip(offset, _halfLength);
            if (_crossedHalfLength == Vector3.zero) return first;
            Vector3 second = FromStrip(offset, _crossedHalfLength);
            return first.sqrMagnitude <= second.sqrMagnitude ? first : second;
        }

        private static Vector3 FromStrip(Vector3 offset, Vector3 halfLength)
        {
            float squareLength = halfLength.sqrMagnitude;
            if (squareLength <= 0f) return offset;
            float along = Mathf.Clamp(Vector3.Dot(offset, halfLength) / squareLength, -1f, 1f);
            return offset - halfLength * along;
        }
    }
}
