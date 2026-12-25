using System.Linq;
using Arena.Data;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>The legs show the run that goes where the fighter goes.</summary>
    public sealed class LocomotionBlendTests
    {
        private const float FullSpeed = 6f;
        private const float CycleSeconds = 0.5f;
        private const float Frame = 0.01f;

        private LocomotionBlend _blend;

        [SetUp]
        public void Create() => _blend = new LocomotionBlend(FullSpeed, CycleSeconds);

        [TestCase(0f, 1f, 0)]
        [TestCase(0.7071f, 0.7071f, 1)]
        [TestCase(1f, 0f, 2)]
        [TestCase(0f, -1f, 4)]
        [TestCase(-1f, 0f, 6)]
        public void EveryDirection_HasItsRun(float right, float forward, int run)
        {
            Run(new Vector2(right, forward) * FullSpeed, 1f);

            Assert.AreEqual(1f, _blend.RunWeight, 0.01f);
            Assert.AreEqual(1f, _blend.Weights[run], 0.01f);
        }

        [Test]
        public void Weights_AlwaysAddUpToOne()
        {
            for (int degrees = 0; degrees < 720; degrees += 7)
            {
                float angle = degrees * Mathf.PI / 180f;
                _blend.Tick(new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * FullSpeed, Frame);
                Assert.AreEqual(1f, _blend.Weights.ToArray().Sum(), 0.001f);
            }
        }

        [Test]
        public void AtFullSpeed_TheCycleLastsWhatTheClipsWereMadeFor()
        {
            Run(new Vector2(0f, FullSpeed), 1f);
            float before = _blend.Phase;

            Run(new Vector2(0f, FullSpeed), CycleSeconds);

            Assert.AreEqual(0f, Mathf.Abs(Mathf.DeltaAngle(before * 360f, _blend.Phase * 360f)), 4f);
        }

        [Test]
        public void StandingStill_ShowsNoRun()
        {
            Run(new Vector2(0f, FullSpeed), 0.5f);
            Run(new Vector2(0f, 0f), 1f);

            Assert.AreEqual(0f, _blend.RunWeight);
        }

        private void Run(Vector2 velocity, float seconds)
        {
            int frames = Mathf.RoundToInt(seconds / Frame);
            for (int frame = 0; frame < frames; frame++) _blend.Tick(velocity, Frame);
        }
    }
}
