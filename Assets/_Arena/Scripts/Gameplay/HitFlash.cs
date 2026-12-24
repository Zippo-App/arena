using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Lights up a model for a moment when it is hit.</summary>
    public sealed class HitFlash
    {
        private static readonly int Flash = Shader.PropertyToID("_Flash");

        private readonly Renderer[] _renderers;
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private float _strength;
        private float _seconds;
        private float _secondsLeft;

        public HitFlash(Renderer[] renderers) => _renderers = renderers;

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
            _properties.SetFloat(Flash, amount);
            foreach (Renderer renderer in _renderers)
                // Without properties the renderer goes back to the faster shared path.
                renderer.SetPropertyBlock(amount > 0f ? _properties : null);
        }
    }
}
