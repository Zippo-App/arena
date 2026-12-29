using System.Collections.Generic;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Real lights that follow the abilities. There are few of them: when they are not enough,
    /// the nearest effects to the camera get them.
    /// </summary>
    public sealed class EffectLights
    {
        private const float HeightMeters = 0.6f;
        private const float FlickerPerSecond = 13f;
        /// <summary>No light closer than this to the middle of a character: they have no shadows, and would shine through the robe.</summary>
        private const float ClothMeters = 1.5f, BodyMeters = 2f;
        /// <summary>What is left of a light in the middle of a character, which would burn the colors of the robe.</summary>
        private const float InsideShare = 0.4f;

        private sealed class Glow
        {
            public GameObject Visual;
            public Vector3 Position;
            public Color Color;
            public float Range;
            /// <summary>Zero for effects that shine as long as they are shown.</summary>
            public float FadeSeconds;
            public float Seconds;
            public float Distance;

            public bool IsOver => FadeSeconds > 0f ? Seconds >= FadeSeconds : !Visual.activeInHierarchy;
        }

        private readonly FeelData _feel;
        private readonly Transform _camera;
        private readonly IReadOnlyList<FighterBody> _bodies;
        private readonly Light[] _lights;
        private readonly List<Glow> _glows = new List<Glow>();

        public EffectLights(FeelData feel, Transform parent, Transform camera, IReadOnlyList<FighterBody> bodies)
        {
            _bodies = bodies;
            _feel = feel;
            _camera = camera;
            _lights = new Light[feel.MaxLights];
            for (int index = 0; index < _lights.Length; index++)
            {
                var light = new GameObject("Effect Light").AddComponent<Light>();
                light.transform.SetParent(parent, false);
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.enabled = false;
                _lights[index] = light;
            }
        }

        /// <summary>Shines until the visual goes back to its pool.</summary>
        public void Follow(GameObject visual, Color color, float sizeMeters)
        {
            // The same object can come back from the pool within a frame.
            _glows.RemoveAll(glow => glow.Visual == visual);
            _glows.Add(new Glow { Visual = visual, Color = color, Range = RangeOf(sizeMeters) });
        }

        /// <summary>A strong light that fades at once, for an explosion.</summary>
        public void Flash(Vector3 position, Color color, float sizeMeters) =>
            _glows.Add(new Glow { Position = position, Color = color, Range = RangeOf(sizeMeters) * 1.3f, FadeSeconds = _feel.ImpactLightSeconds });

        public void Tick(float deltaSeconds)
        {
            for (int index = _glows.Count - 1; index >= 0; index--)
            {
                Glow glow = _glows[index];
                glow.Seconds += deltaSeconds;
                if (glow.IsOver)
                {
                    _glows.RemoveAt(index);
                    continue;
                }
                if (glow.Visual != null) glow.Position = glow.Visual.transform.position;
                glow.Distance = (glow.Position - _camera.position).sqrMagnitude;
            }

            if (_glows.Count > _lights.Length) _glows.Sort((first, second) => first.Distance.CompareTo(second.Distance));
            for (int index = 0; index < _lights.Length; index++)
            {
                bool isUsed = index < _glows.Count;
                _lights[index].enabled = isUsed;
                if (isUsed) Apply(_lights[index], _glows[index]);
            }
        }

        private void Apply(Light light, Glow glow)
        {
            float strength = 1f + 0.12f * Mathf.Sin(glow.Seconds * FlickerPerSecond) * Mathf.Sin(glow.Seconds * FlickerPerSecond * 0.37f);
            if (glow.FadeSeconds > 0f)
            {
                float left = 1f - glow.Seconds / glow.FadeSeconds;
                strength = _feel.ImpactLightBoost * left * left;
            }
            light.transform.position = OutsideBodies(glow.Position + Vector3.up * HeightMeters, ref strength);
            light.color = glow.Color;
            light.range = glow.Range;
            light.intensity = _feel.LightIntensity * strength;
        }

        private Vector3 OutsideBodies(Vector3 position, ref float strength)
        {
            foreach (FighterBody body in _bodies)
            {
                Vector3 away = position - body.Transform.position;
                if (away.y < 0f || away.y > BodyMeters) continue;
                float height = away.y;
                away.y = 0f;
                float meters = away.magnitude;
                if (meters >= ClothMeters) continue;
                strength *= Mathf.Lerp(InsideShare, 1f, meters / ClothMeters);
                away = meters > 0.05f ? away / meters : body.Transform.forward;
                position = body.Transform.position + away * ClothMeters + Vector3.up * height;
            }

            return position;
        }

        private float RangeOf(float sizeMeters) => Mathf.Clamp(sizeMeters * 2f, _feel.LightRange.x, _feel.LightRange.y);
    }
}
