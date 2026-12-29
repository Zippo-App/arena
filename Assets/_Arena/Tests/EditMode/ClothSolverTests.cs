using Arena.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>A piece of cloth three columns wide and four rows long, sewn at the top.</summary>
    public sealed class ClothSolverTests
    {
        private const float Frame = 1f / 60f;

        private static ClothSolver Curtain(ClothSolver.Capsule body)
        {
            var names = new string[12];
            var rest = new Vector3[12];
            var isFixed = new bool[12];
            var fabric = new ClothSolver.Fabric[12];
            for (int i = 0; i < 12; i++)
            {
                int column = i / 4, row = i % 4;
                names[i] = $"Mantle_{column}_{row}";
                rest[i] = new Vector3(column * 0.1f, 2f - row * 0.1f, 0f);
                isFixed[i] = row == 0;
                fabric[i] = new ClothSolver.Fabric(0.02f, 0.01f, 0.2f, 1f, 3f, 0.6f);
            }

            var solver = new ClothSolver(names, rest, isFixed, fabric, new[] { body });
            rest.CopyTo(solver.Targets, 0);
            solver.Bodies[0] = body;
            solver.Reset();
            return solver;
        }

        private static ClothSolver.Capsule BodyAt(float z) => new ClothSolver.Capsule
        {
            From = new Vector3(0.1f, 1f, z), To = new Vector3(0.1f, 2.2f, z), Radius = 0.1f
        };

        [Test]
        public void AtRest_StaysWhereItWasSewn()
        {
            ClothSolver solver = Curtain(BodyAt(-1f));
            for (int i = 0; i < 120; i++) solver.Tick(Frame, 0f);
            for (int i = 0; i < 12; i++) Assert.Less(Vector3.Distance(solver.Positions[i], solver.Targets[i]), 0.02f);
        }

        [Test]
        public void ArmThroughTheCloth_PushesIt()
        {
            ClothSolver solver = Curtain(BodyAt(-0.4f));
            for (int i = 1; i <= 30; i++)
            {
                solver.Bodies[0] = BodyAt(-0.4f + i * 0.015f);
                solver.Tick(Frame, 0f);
            }

            // The middle of the hem is in front of the arm, not behind it.
            Assert.Greater(solver.Positions[7].z, 0.02f);
        }

        [Test]
        public void SlowFrames_DoNotBreakIt()
        {
            ClothSolver solver = Curtain(BodyAt(-1f));
            for (int i = 1; i <= 60; i++)
            {
                for (int p = 0; p < 12; p++) solver.Targets[p] += Vector3.forward * 0.2f;
                solver.Tick(0.1f, 0f);
            }

            for (int i = 0; i < 12; i++)
            {
                Assert.LessOrEqual(Vector3.Distance(solver.Positions[i], solver.Targets[i]), 0.61f);
                Assert.IsFalse(float.IsNaN(solver.Positions[i].x));
            }
        }
    }
}
