using Arena.Gameplay;
using NUnit.Framework;

namespace Arena.Tests
{
    /// <summary>The hit of a gesture has to be seen when the ability fires, whatever its times are.</summary>
    public sealed class GestureTimingTests
    {
        private const float Tolerance = 0.0001f;

        [TestCase(0.15f, 1f)]
        [TestCase(0.8f, 1f)]
        [TestCase(0.4f, 2.5f)]
        public void Hit_FallsAtTheEndOfTheWindup(float windup, float clipLength)
        {
            float seconds = GestureTiming.ClipSeconds(windup, windup, 0.5f, clipLength);

            Assert.AreEqual(clipLength * GestureTiming.HitPoint, seconds, Tolerance);
        }

        [Test]
        public void Clip_NeverGoesBackAndStopsAtItsEnd()
        {
            float previous = 0f;
            for (float elapsed = 0f; elapsed < 5f; elapsed += 0.05f)
            {
                float seconds = GestureTiming.ClipSeconds(elapsed, 0.5f, 0.4f, 1.2f);
                Assert.GreaterOrEqual(seconds, previous);
                previous = seconds;
            }
            Assert.AreEqual(1.2f, previous, Tolerance);
        }

        [Test]
        public void WithoutWindup_ClipFillsTheRecovery()
        {
            Assert.AreEqual(0f, GestureTiming.ClipSeconds(0f, 0f, 0.4f, 1.2f), Tolerance);
            Assert.AreEqual(0.6f, GestureTiming.ClipSeconds(0.2f, 0f, 0.4f, 1.2f), Tolerance);
            Assert.AreEqual(1.2f, GestureTiming.ClipSeconds(0.4f, 0f, 0.4f, 1.2f), Tolerance);
        }
    }
}
