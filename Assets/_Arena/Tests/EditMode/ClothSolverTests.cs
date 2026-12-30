using Arena.Gameplay;
using NUnit.Framework;
using Unity.Mathematics;

namespace Arena.Tests
{
    /// <summary>A piece of cloth three columns wide and four rows long, sewn at the top.</summary>
    public sealed class ClothSolverTests
    {
        private const float Frame = 1f / 60f;
        private const int Count = 12;
        /// <summary>The middle of the hem.</summary>
        private const int Hem = 7;

        private static float3 RestOf(int i) => new float3(i / 4 * 0.1f, 2f - i % 4 * 0.1f, 0f);

        private static ClothSolver Curtain(float bodyZ, int limb = 0, string piece = "Mantle")
        {
            var points = new ClothSolver.Point[Count];
            for (int i = 0; i < Count; i++)
            {
                points[i] = new ClothSolver.Point
                {
                    Name = $"{piece}_{i / 4}_{i % 4}", Rest = RestOf(i), IsFixed = i % 4 == 0, Limb = limb,
                    Fabric = new ClothSolver.Fabric(0.02f, 0.01f, 0.2f, 1f, 3f, 0.6f)
                };
            }

            ClothSolver.Capsule body = BodyAt(bodyZ);
            body.Limb = limb;
            var solver = new ClothSolver(points, new float3[2], new[] { body });
            Carry(solver, default);
            solver.Tick(Frame, 0f, default);
            return solver;
        }

        private static ClothSolver.Capsule BodyAt(float z) => new ClothSolver.Capsule
        {
            From = new float3(0.1f, 1f, z), To = new float3(0.1f, 2.2f, z), Radius = 0.1f
        };

        private static void Carry(ClothSolver solver, float3 position) =>
            solver.Anchors[0] = solver.Anchors[1] = new ClothSolver.Anchor { Position = position, Turn = quaternion.identity };

        [Test]
        public void AtRest_StaysWhereItWasSewn()
        {
            using ClothSolver solver = Curtain(-1f);
            for (int i = 0; i < 120; i++) solver.Tick(Frame, 0f, default);
            for (int i = 0; i < Count; i++) Assert.Less(math.distance(solver.Positions[i], RestOf(i)), 0.03f);
        }

        [Test]
        public void ArmThroughTheCloth_PushesIt()
        {
            using ClothSolver solver = Curtain(-0.4f);
            for (int i = 1; i <= 30; i++)
            {
                solver.Bodies[0] = BodyAt(-0.4f + i * 0.015f);
                solver.Tick(Frame, 0f, default);
            }

            // The middle of the hem is in front of the arm, not behind it.
            Assert.Greater(solver.Positions[Hem].z, 0.02f);
        }

        [Test]
        public void LegThatWentThroughItsCloth_IsCoveredAgain()
        {
            using ClothSolver solver = Curtain(-0.4f, 1);
            // All at once, so the cloth is left on the wrong side of the leg.
            solver.Bodies[0] = BodyAt(0.05f);
            for (int i = 0; i < 60; i++) solver.Tick(Frame, 0f, default);
            Assert.Greater(solver.Positions[Hem].z, 0.1f);
        }

        [Test]
        public void SuddenPull_DoesNotStretchIt()
        {
            using ClothSolver solver = Curtain(-1f);
            for (int i = 1; i <= 60; i++)
            {
                Carry(solver, new float3(0f, 0f, i * 0.2f));
                solver.Tick(i % 2 == 0 ? Frame : 0.1f, 0f, default);
                for (int p = 0; p < Count; p++)
                {
                    if (p % 4 > 0) Assert.Less(math.distance(solver.Positions[p], solver.Positions[p - 1]), 0.115f);
                }
            }
        }

        [TestCase("Hood")]
        [TestCase("Mantle")]
        [TestCase("RobeL")]
        public void TurningBackWithUnevenFrames_DoesNotLeaveItBehind(string piece)
        {
            using ClothSolver solver = Curtain(-1f, 0, piece);
            float x = 0f, farthest = 0f;
            for (int i = 0; i < 1000; i++)
            {
                float seconds = i % 20 == 0 ? 0.016f : 0.001f;
                float3 moved = new float3(i / 200 % 2 == 0 ? 6f * seconds : -6f * seconds, 0f, 0f);
                x += moved.x;
                Carry(solver, new float3(x, 0f, 0f));
                solver.Bodies[0] = BodyAt(-1f);
                solver.Tick(seconds, 0f, moved * 0.7f);
                farthest = math.max(farthest, math.distance(solver.Positions[Hem], RestOf(Hem) + new float3(x, 0f, 0f)));
            }

            Assert.Less(farthest, 0.25f);
        }
    }
}
