using Arena.Core;
using Arena.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>What the player sees when hit: red borders and an arc towards the attacker.</summary>
    public sealed class HurtView
    {
        private const float ArcSeconds = 0.9f;
        private const float LowHealth = 0.25f;
        private const float FadePerSecond = 2.5f;

        private readonly VisualElement _borders;
        private readonly VisualElement _arc;
        private readonly Camera _camera;
        private WorldPoint _from;
        private WorldPoint _at;
        private float _arcSecondsLeft;
        private float _pain;

        public HurtView(VisualElement borders, VisualElement arc, Camera camera)
        {
            _borders = borders;
            _arc = arc;
            _camera = camera;
        }

        public void Clear()
        {
            _arcSecondsLeft = 0f;
            _pain = 0f;
        }

        public void OnHit(HitShown hit, float maxHealth, bool reducedFlashes)
        {
            _from = hit.From;
            _at = hit.Point;
            _arcSecondsLeft = ArcSeconds;
            float strength = Mathf.Clamp01(0.25f + hit.Damage / maxHealth * 3f);
            _pain = Mathf.Max(_pain, reducedFlashes ? strength * 0.4f : strength);
        }

        public void Refresh(IFighterView local, float deltaSeconds)
        {
            _pain = Mathf.Max(0f, _pain - FadePerSecond * deltaSeconds);
            float health = local.Health / local.MaxHealth;
            float danger = local.IsAlive ? Mathf.Clamp01(1f - health / LowHealth) : 0f;
            _borders.style.opacity = Mathf.Max(_pain, danger * 0.7f);

            _arcSecondsLeft -= deltaSeconds;
            _arc.visible = _arcSecondsLeft > 0f;
            if (_arcSecondsLeft <= 0f) return;
            _arc.style.opacity = Mathf.Clamp01(_arcSecondsLeft / ArcSeconds * 2f);
            // Again every frame, so it keeps pointing at the same place while the player turns.
            var direction = new Vector3(_from.X - _at.X, 0f, _from.Z - _at.Z);
            Vector3 forward = _camera.transform.forward;
            forward.y = 0f;
            _arc.style.rotate = new Rotate(Angle.Degrees(Vector3.SignedAngle(forward, direction, Vector3.up)));
        }
    }
}
