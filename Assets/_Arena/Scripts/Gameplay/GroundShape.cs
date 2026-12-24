using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>The ground covered by an ability: a circle, or a strip with round ends.</summary>
    public readonly struct GroundShape
    {
        private const float MaxHeightDifference = 3f;

        private readonly Vector3 _center;
        /// <summary>From the center to the end of the strip. Zero for a circle.</summary>
        private readonly Vector3 _halfLength;
        private readonly float _radius;

        public GroundShape(AbilityData ability, Vector3 center, Vector3 direction, float radius)
        {
            _center = center;
            _radius = radius;
            switch (ability.Shape)
            {
                case AreaShape.Wall:
                    _halfLength = Vector3.Cross(Vector3.up, direction) * (ability.LengthMeters / 2f);
                    break;
                case AreaShape.Line:
                    _halfLength = direction * (ability.RangeMeters / 2f);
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
                case AreaShape.Line: return new Vector3(diameter, height, ability.RangeMeters);
                default: return new Vector3(diameter, height, diameter);
            }
        }

        public bool Touches(FighterBody body)
        {
            Vector3 position = body.Transform.position;
            return Mathf.Abs(position.y - _center.y) <= MaxHeightDifference
                && FromAxis(position).magnitude <= _radius + body.BodyRadius;
        }

        /// <summary>The nearest place outside, at the same height.</summary>
        public Vector3 Outside(FighterBody body)
        {
            Vector3 position = body.Transform.position;
            Vector3 offset = FromAxis(position);
            Vector3 away = offset.sqrMagnitude > 0.0001f ? offset.normalized : body.Transform.forward * -1f;
            return position + away * Mathf.Max(0f, _radius + body.BodyRadius - offset.magnitude);
        }

        /// <summary>Horizontal distance from the closest point of the strip.</summary>
        private Vector3 FromAxis(Vector3 position)
        {
            Vector3 offset = position - _center;
            offset.y = 0f;
            float squareLength = _halfLength.sqrMagnitude;
            if (squareLength <= 0f) return offset;
            float along = Mathf.Clamp(Vector3.Dot(offset, _halfLength) / squareLength, -1f, 1f);
            return offset - _halfLength * along;
        }
    }
}
