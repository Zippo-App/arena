using System;
using System.Collections.Generic;
using Arena.Data;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Arena.Visuals
{
    /// <summary>Dust and leaves around the camera, wherever it goes.</summary>
    internal sealed class AirEffects : IDisposable
    {
        /// <summary>Only what is near can be seen, so the arena is filled only there.</summary>
        private static readonly Vector3 BoxMeters = new Vector3(34f, 14f, 34f);

        private readonly Transform _parent;
        private readonly Transform _camera;
        private readonly List<Object> _created = new List<Object>();

        public AirEffects(Transform parent, Transform camera)
        {
            _parent = parent;
            _camera = camera;
        }

        public void Show(LookData look, float amount)
        {
            Dispose();
            foreach (AirParticles air in look.Air)
            {
                int count = Mathf.RoundToInt(air.Count * amount);
                if (count > 0) Create(air, count, look.AirMaterial);
            }
        }

        public void Dispose()
        {
            foreach (Object item in _created) Object.Destroy(item);
            _created.Clear();
        }

        private void Create(AirParticles air, int count, Material material)
        {
            var holder = new GameObject("Air");
            holder.SetActive(false);
            holder.transform.SetParent(_parent, false);
            holder.AddComponent<FollowPosition>().Target = _camera;
            var particles = holder.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = particles.main;
            main.duration = air.LifeSeconds;
            main.loop = true;
            main.prewarm = true;
            main.startSpeed = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(air.LifeSeconds * 0.7f, air.LifeSeconds);
            main.startSize = new ParticleSystem.MinMaxCurve(air.SizeMeters.x, air.SizeMeters.y);
            main.startRotation3D = true;
            var anyAngle = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationX = anyAngle;
            main.startRotationY = anyAngle;
            main.startRotationZ = anyAngle;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = count / (air.LifeSeconds * 0.85f);

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = BoxMeters;

            ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            // The three curves must be of the same kind.
            velocity.x = new ParticleSystem.MinMaxCurve(air.Drift.x * 0.5f, air.Drift.x * 1.5f);
            velocity.y = new ParticleSystem.MinMaxCurve(air.Drift.y * 0.5f, air.Drift.y * 1.5f);
            velocity.z = new ParticleSystem.MinMaxCurve(air.Drift.z * 0.5f, air.Drift.z * 1.5f);

            ParticleSystem.NoiseModule noise = particles.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.25f;

            ParticleSystem.RotationOverLifetimeModule turn = particles.rotationOverLifetime;
            turn.enabled = true;
            turn.separateAxes = true;
            var anyTurn = new ParticleSystem.MinMaxCurve(-2f, 2f);
            turn.x = anyTurn;
            turn.y = anyTurn;
            turn.z = anyTurn;

            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.15f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)));

            Mesh mesh = Leaf(air.Color, air.Glows);
            var view = holder.GetComponent<ParticleSystemRenderer>();
            view.renderMode = ParticleSystemRenderMode.Mesh;
            view.mesh = mesh;
            view.sharedMaterial = material;
            view.alignment = ParticleSystemRenderSpace.Local;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            _created.Add(holder);
            _created.Add(mesh);
            holder.SetActive(true);
        }

        /// <summary>Two folded triangles, one meter long. The shader of the arena reads color and glow from the vertices.</summary>
        private static Mesh Leaf(Color color, bool glows)
        {
            color.a = glows ? 1f : 0f;
            var mesh = new Mesh
            {
                name = "Leaf",
                vertices = new[]
                {
                    new Vector3(0f, 0f, -0.5f), new Vector3(0.28f, 0.1f, 0f), new Vector3(0f, 0f, 0.5f), new Vector3(-0.28f, 0.1f, 0f)
                },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
                colors = new[] { color, color, color, color }
            };
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
