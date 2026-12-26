using System.Collections.Generic;
using Arena.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>The damage of the player, over who is hit. Close hits on the same target add up in one number.</summary>
    public sealed class DamageNumbers
    {
        private const int Count = 10;
        private const float LifeSeconds = 0.9f;
        private const float MergeSeconds = 0.35f;
        private const float RiseMeters = 0.9f;
        private const float HeadMeters = 0.9f;
        private const float BigDamage = 100f;

        private sealed class Number
        {
            public Label Label;
            public string TargetId;
            public float Damage;
            public bool IsHeadShot;
            public Vector3 Position;
            public float Seconds = float.PositiveInfinity;
        }

        private readonly Camera _camera;
        private readonly List<Number> _numbers = new List<Number>();
        private int _next;

        public DamageNumbers(VisualElement parent, Camera camera)
        {
            _camera = camera;
            for (int index = 0; index < Count; index++)
            {
                var label = new Label { pickingMode = PickingMode.Ignore, visible = false };
                label.AddToClassList("damage-number");
                parent.Add(label);
                _numbers.Add(new Number { Label = label });
            }
        }

        public void Clear()
        {
            foreach (Number number in _numbers)
            {
                number.Seconds = float.PositiveInfinity;
                number.Label.visible = false;
            }
        }

        public void Add(HitShown hit)
        {
            Number number = _numbers.Find(candidate => candidate.TargetId == hit.TargetId && candidate.Seconds < MergeSeconds);
            if (number == null)
            {
                number = _numbers[_next];
                _next = (_next + 1) % Count;
                number.TargetId = hit.TargetId;
                number.Damage = 0f;
                number.IsHeadShot = false;
            }
            number.Damage += hit.Damage;
            number.IsHeadShot |= hit.IsHeadShot;
            number.Seconds = 0f;
            // Different places, so that numbers close in time do not cover each other.
            float side = _next % 2 == 0 ? 0.3f : -0.3f;
            number.Position = new Vector3(hit.Point.X, hit.Point.Y + HeadMeters, hit.Point.Z) + _camera.transform.right * side;
            int damage = Mathf.Max(1, Mathf.RoundToInt(number.Damage));
            number.Label.text = number.IsHeadShot ? $"<size=55%>TESTA</size>\n{damage}" : $"{damage}";
            number.Label.EnableInClassList("damage-head", number.IsHeadShot);
            number.Label.EnableInClassList("damage-big", number.Damage >= BigDamage);
        }

        public void Refresh(float deltaSeconds)
        {
            foreach (Number number in _numbers)
            {
                if (number.Seconds >= LifeSeconds)
                {
                    number.Label.visible = false;
                    continue;
                }
                number.Seconds += deltaSeconds;
                float progress = Mathf.Clamp01(number.Seconds / LifeSeconds);
                Vector3 position = number.Position + Vector3.up * (RiseMeters * (1f - (1f - progress) * (1f - progress)));
                bool isInFront = _camera.WorldToViewportPoint(position).z > 0f;
                number.Label.visible = isInFront;
                if (!isInFront || number.Label.panel == null) continue;

                Vector2 place = RuntimePanelUtils.CameraTransformWorldToPanel(number.Label.panel, position, _camera);
                number.Label.style.left = place.x;
                number.Label.style.top = place.y;
                number.Label.style.opacity = progress < 0.6f ? 1f : 1f - (progress - 0.6f) / 0.4f;
                // It appears a little bigger and settles at once.
                float pop = 1f + 0.5f * Mathf.Clamp01(1f - number.Seconds / 0.12f);
                number.Label.style.scale = new Scale(new Vector3(pop, pop, 1f));
            }
        }
    }
}
