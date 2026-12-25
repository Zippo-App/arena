using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Lights up softly the structure that the local player would throw now. Nobody else sees it.</summary>
    public sealed class StructureHighlight
    {
        private const float FadeSeconds = 0.12f;
        private static readonly int Highlight = Shader.PropertyToID("_Highlight");

        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private GameObject _visual;
        private Renderer[] _renderers;

        /// <summary>From 0 to 1.</summary>
        public float Strength { get; private set; }

        /// <param name="aimed">Null when there is nothing to throw.</param>
        public void Tick(GameObject aimed, float deltaSeconds)
        {
            if (aimed != null && aimed != _visual)
            {
                Apply(0f);
                _visual = aimed;
                _renderers = aimed.GetComponentsInChildren<Renderer>();
            }

            float strength = Mathf.MoveTowards(Strength, aimed != null ? 1f : 0f, deltaSeconds / FadeSeconds);
            if (!Mathf.Approximately(strength, Strength)) Apply(strength);
        }

        private void Apply(float strength)
        {
            Strength = strength;
            // The match can have destroyed it.
            if (_visual == null) return;
            foreach (Renderer renderer in _renderers)
            {
                // The same block also carries the dissolve of EffectMotion.
                renderer.GetPropertyBlock(_properties);
                _properties.SetFloat(Highlight, strength);
                renderer.SetPropertyBlock(_properties);
            }
        }
    }
}
