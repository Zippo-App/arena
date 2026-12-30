using System;
using System.Collections.Generic;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Lights up a model for a moment when it is hit.</summary>
    public sealed class HitFlash : IDisposable
    {
        /// <summary>The pass of Arena/Mago that the materials keep off, or every model would be drawn twice at all times.</summary>
        private const string FlashPass = "Flash", FlashTag = "UniversalForwardOnly";

        private static readonly int Flash = Shader.PropertyToID("_Flash");

        private readonly Renderer[] _renderers;
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly Material[][] _plain;
        private readonly Dictionary<Material, Material> _copies = new Dictionary<Material, Material>();
        private bool _isLit;
        private float _strength;
        private float _seconds;
        private float _secondsLeft;

        public HitFlash(Renderer[] renderers)
        {
            _renderers = renderers;
            _plain = new Material[renderers.Length][];
        }

        public void Dispose()
        {
            foreach (Material copy in _copies.Values) UnityEngine.Object.Destroy(copy);
            _copies.Clear();
        }

        public void Begin(float strength, float seconds)
        {
            // Close hits do not add up, or a burning fighter would flash without pause.
            if (seconds <= 0f || seconds < _secondsLeft) return;
            _strength = strength;
            _seconds = seconds;
            _secondsLeft = seconds;
            Apply(strength);
        }

        public void Tick(float deltaSeconds)
        {
            if (_secondsLeft <= 0f) return;
            _secondsLeft -= deltaSeconds;
            Apply(_secondsLeft > 0f ? _strength * _secondsLeft / _seconds : 0f);
        }

        private void Apply(float amount)
        {
            Light(amount > 0f);
            _properties.SetFloat(Flash, amount);
            foreach (Renderer renderer in _renderers)
                // Without properties the renderer goes back to the faster shared path.
                renderer.SetPropertyBlock(amount > 0f ? _properties : null);
        }

        /// <summary>The materials are read again each time: those of an enemy are not the ones of the model.</summary>
        private void Light(bool isLit)
        {
            if (isLit == _isLit) return;
            _isLit = isLit;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (isLit)
                {
                    _plain[i] = _renderers[i].sharedMaterials;
                    _renderers[i].sharedMaterials = Array.ConvertAll(_plain[i], LitCopyOf);
                }
                else _renderers[i].sharedMaterials = _plain[i];
            }
        }

        private Material LitCopyOf(Material source)
        {
            if (source == null || source.FindPass(FlashPass) < 0 || source.GetShaderPassEnabled(FlashTag)) return source;
            if (_copies.TryGetValue(source, out Material copy)) return copy;
            copy = new Material(source);
            copy.SetShaderPassEnabled(FlashTag, true);
            _copies.Add(source, copy);
            return copy;
        }
    }
}
