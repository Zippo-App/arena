using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Gameplay
{
    /// <summary>
    /// Fire and water that are born, change and go out: explosions, trails, sparks and splashes. The frames show how
    /// they really move, so they change shape instead of only growing. For flames that stay, a mesh of cards costs less.
    /// </summary>
    public sealed class EffectFlames : MonoBehaviour
    {
        private enum Emission
        {
            /// <summary>All together at the start.</summary>
            Burst,
            /// <summary>A constant number per second.</summary>
            PerSecond,
            /// <summary>A constant number for every meter flown, so a fast projectile leaves no holes.</summary>
            PerMeter
        }

        private const int MaxFlames = 160;
        /// <summary>A spark is this many times longer than wide.</summary>
        private const float SparkLength = 3f, SparkSecondsShown = 0.028f;

        private static readonly List<ParticleSystemVertexStream> Streams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend
        };

        [SerializeField] private Material material;
        [Tooltip("Colonne e righe di fotogrammi. Con 0 sono scintille.")]
        [SerializeField] private Vector2Int grid = new Vector2Int(8, 5);
        [Tooltip("Primo e ultimo fotogramma mostrato, da 0 a 1.")]
        [SerializeField] private Vector2 frames = new Vector2(0.03f, 0.7f);
        [SerializeField] private Emission emission;
        [Tooltip("In tutto, al secondo o al metro.")]
        [SerializeField, Min(0.1f)] private float count = 3f;
        [Tooltip("Attesa prima di nascere.")]
        [SerializeField, Min(0)] private float delaySeconds;
        [SerializeField, Min(0.05f)] private float lifeSeconds = 0.6f;
        [Tooltip("Larghezza, dalla più piccola alla più grande. In metri, o rispetto alla misura dell'effetto.")]
        [SerializeField] private Vector2 size = new Vector2(0.8f, 1.1f);
        [Tooltip("La larghezza segue la misura dell'abilità.")]
        [SerializeField] private bool scalesWithEffect = true;
        [Tooltip("Quanto è grande alla nascita, rispetto alla fine.")]
        [SerializeField, Range(0.1f, 1)] private float startSize = 0.75f;
        [SerializeField, Min(0)] private float metersPerSecond = 0.5f;
        [Tooltip("Con 1 cadono come i personaggi, con valori negativi salgono.")]
        [SerializeField] private float gravity = -0.05f;
        [Tooltip("Quanto l'aria le frena.")]
        [SerializeField, Range(0, 1)] private float drag;
        [Tooltip("Apertura rispetto alla direzione Z di questo oggetto.")]
        [SerializeField, Range(0, 90)] private float coneDegrees = 60f;
        [Tooltip("Raggio di partenza, rispetto alla misura dell'effetto.")]
        [SerializeField, Min(0)] private float radius = 0.1f;
        [Tooltip("Con più di 1 si allungano nella direzione in cui volano.")]
        [SerializeField, Min(1)] private float stretch = 1f;
        [Tooltip("Restano indietro quando l'effetto si muove.")]
        [SerializeField] private bool leavesTrail;

        [Tooltip("Sempre dritti, con la base in basso: per gli spruzzi che salgono dal terreno.")]
        [SerializeField] private bool upright;

        private ParticleSystem _particles;

        private bool IsSpark => grid.x <= 0 || grid.y <= 0;

        private void Awake()
        {
            _particles = gameObject.AddComponent<ParticleSystem>();
            // A new system starts on its own and refuses some changes while it plays.
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            SetMain();
            SetEmission();
            SetLife();
            SetRenderer();
        }

        private void OnEnable()
        {
            _particles.Clear();
            _particles.Play();
        }

        private void SetMain()
        {
            ParticleSystem.MainModule main = _particles.main;
            main.playOnAwake = false;
            main.duration = 1f;
            main.loop = emission != Emission.Burst;
            main.startDelay = delaySeconds;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeSeconds * (IsSpark ? 0.35f : 0.8f), lifeSeconds);
            main.startSpeed = new ParticleSystem.MinMaxCurve(metersPerSecond * (IsSpark ? 0.25f : 0.5f), metersPerSecond);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            // Turned at random, but only where nothing says which side is up.
            if (stretch <= 1f && !IsSpark && !upright) main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = gravity;
            main.maxParticles = MaxFlames;
            main.simulationSpace = leavesTrail ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = scalesWithEffect ? ParticleSystemScalingMode.Hierarchy : ParticleSystemScalingMode.Shape;
        }

        private void SetEmission()
        {
            ParticleSystem.EmissionModule rate = _particles.emission;
            rate.rateOverTime = emission == Emission.PerSecond ? count : 0f;
            rate.rateOverDistance = emission == Emission.PerMeter ? count : 0f;
            if (emission == Emission.Burst) rate.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Max(1, Mathf.RoundToInt(count))) });

            ParticleSystem.ShapeModule shape = _particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = coneDegrees;
            shape.radius = Mathf.Max(radius, 0.001f);
        }

        /// <summary>Heat in red and cover in alpha: it cools down first, then it disappears.</summary>
        private void SetLife()
        {
            ParticleSystem.ColorOverLifetimeModule color = _particles.colorOverLifetime;
            color.enabled = true;
            var life = new Gradient();
            life.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white * 0.75f, 0.5f), new GradientColorKey(Color.white * 0.3f, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.95f, 0.45f), new GradientAlphaKey(0f, 1f) });
            color.color = life;

            ParticleSystem.SizeOverLifetimeModule grow = _particles.sizeOverLifetime;
            grow.enabled = true;
            AnimationCurve curve = IsSpark
                ? AnimationCurve.Linear(0f, 1f, 1f, 0.4f)
                : new AnimationCurve(new Keyframe(0f, startSize, 0f, 3f), new Keyframe(0.3f, 0.95f, 0.3f, 0.1f), new Keyframe(1f, 1f, 0f, 0f));
            grow.size = new ParticleSystem.MinMaxCurve(1f, curve);

            if (drag > 0f)
            {
                ParticleSystem.LimitVelocityOverLifetimeModule air = _particles.limitVelocityOverLifetime;
                air.enabled = true;
                air.limit = 0f;
                air.dampen = drag * 0.2f;
            }

            if (IsSpark) return;
            ParticleSystem.TextureSheetAnimationModule sheet = _particles.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = grid.x;
            sheet.numTilesY = grid.y;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, frames.x, 1f, frames.y));
        }

        private void SetRenderer()
        {
            var view = GetComponent<ParticleSystemRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
            view.sortMode = IsSpark ? ParticleSystemSortMode.None : ParticleSystemSortMode.Distance;
            view.maxParticleSize = 3f;
            view.SetActiveVertexStreams(Streams);
            if (upright)
            {
                view.renderMode = ParticleSystemRenderMode.VerticalBillboard;
                // The foot of the sheet stays where the particle is born.
                view.pivot = new Vector3(0f, 0.42f, 0f);
                return;
            }
            if (stretch <= 1f && !IsSpark) return;
            view.renderMode = ParticleSystemRenderMode.Stretch;
            view.cameraVelocityScale = 0f;
            view.velocityScale = IsSpark ? SparkSecondsShown : 0f;
            view.lengthScale = IsSpark ? SparkLength : stretch;
        }
    }
}
