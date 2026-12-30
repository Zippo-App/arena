using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Gameplay
{
    /// <summary>
    /// Small solid pieces thrown by an effect. The few values that matter are here and the particle system
    /// is built from them, so every effect keeps the same look.
    /// </summary>
    public sealed class EffectParticles : MonoBehaviour
    {
        private enum Emission
        {
            /// <summary>All together at the start.</summary>
            Burst,
            /// <summary>A constant number per second.</summary>
            Continuous
        }

        [SerializeField] private Mesh mesh;
        [SerializeField] private Material material;
        [SerializeField] private Emission emission;
        [Tooltip("Pezzi in tutto, oppure al secondo.")]
        [SerializeField, Min(1)] private int count = 12;
        [SerializeField, Min(0.05f)] private float lifeSeconds = 0.6f;
        [Tooltip("Misura in metri, dal più piccolo al più grande.")]
        [SerializeField] private Vector2 sizeMeters = new Vector2(0.1f, 0.25f);
        [SerializeField, Min(0)] private float metersPerSecond = 5f;
        [Tooltip("Con 1 cadono come i personaggi, con valori negativi salgono.")]
        [SerializeField] private float gravity = 1f;
        [Tooltip("Apertura rispetto alla direzione Z di questo oggetto.")]
        [SerializeField, Range(0, 90)] private float coneDegrees = 35f;
        [Tooltip("Raggio di partenza, rispetto alla misura dell'effetto.")]
        [SerializeField, Min(0)] private float radius = 0.2f;
        [Tooltip("Restano indietro quando l'effetto si muove.")]
        [SerializeField] private bool leavesTrail;
        [Tooltip("Puntano dove volano, come i fili di vento. Altrimenti sono girati a caso.")]
        [SerializeField] private bool followsMotion;
        [Tooltip("Quanto rotolano in volo, in gradi al secondo.")]
        [SerializeField, Min(0)] private float tumbleDegreesPerSecond;
        [Tooltip("Attesa prima di partire.")]
        [SerializeField, Min(0)] private float delaySeconds;

        /// <summary>Stones keep their size and go away only at the end, when they are already in the ground.</summary>
        private static readonly AnimationCurve Late = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f, 0f, 0f), new Keyframe(1f, 0f, 0f, 0f));

        private ParticleSystem _particles;

        private void Awake()
        {
            _particles = gameObject.AddComponent<ParticleSystem>();
            // A new system starts on its own and refuses some changes while it plays.
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = _particles.main;
            main.playOnAwake = false;
            main.duration = 1f;
            main.loop = emission == Emission.Continuous;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeSeconds * 0.6f, lifeSeconds);
            main.startSpeed = new ParticleSystem.MinMaxCurve(metersPerSecond * 0.5f, metersPerSecond);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMeters.x, sizeMeters.y);
            main.startRotation3D = true;
            var anyAngle = new ParticleSystem.MinMaxCurve(0f, followsMotion ? 0f : Mathf.PI * 2f);
            main.startRotationX = anyAngle;
            main.startRotationY = anyAngle;
            main.startRotationZ = anyAngle;
            main.gravityModifier = gravity;
            main.startDelay = delaySeconds;
            main.maxParticles = 200;
            main.simulationSpace = leavesTrail ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            // The size of the ability changes where the pieces start, not how big they are.
            main.scalingMode = ParticleSystemScalingMode.Shape;

            ParticleSystem.EmissionModule rate = _particles.emission;
            rate.rateOverTime = emission == Emission.Continuous ? count : 0f;
            if (emission == Emission.Burst) rate.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            ParticleSystem.ShapeModule shape = _particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = coneDegrees;
            shape.radius = Mathf.Max(radius, 0.001f);

            if (tumbleDegreesPerSecond > 0f)
            {
                float turn = tumbleDegreesPerSecond * Mathf.Deg2Rad;
                ParticleSystem.RotationOverLifetimeModule rotation = _particles.rotationOverLifetime;
                rotation.enabled = true;
                rotation.separateAxes = true;
                rotation.x = new ParticleSystem.MinMaxCurve(-turn, turn);
                rotation.y = new ParticleSystem.MinMaxCurve(-turn, turn);
                rotation.z = new ParticleSystem.MinMaxCurve(-turn, turn);
            }

            ParticleSystem.SizeOverLifetimeModule size = _particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, tumbleDegreesPerSecond > 0f ? Late : AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var view = GetComponent<ParticleSystemRenderer>();
            view.renderMode = ParticleSystemRenderMode.Mesh;
            view.mesh = mesh;
            view.sharedMaterial = material;
            // Too small and quick for their shadow to be seen, but each piece would be drawn again for it.
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.alignment = followsMotion ? ParticleSystemRenderSpace.Velocity : ParticleSystemRenderSpace.Local;
        }

        private void OnEnable()
        {
            _particles.Clear();
            _particles.Play();
        }
    }
}
