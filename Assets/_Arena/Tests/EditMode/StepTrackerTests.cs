using System.Collections.Generic;
using Arena.Core;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>Steps, jumps and landings come only from how the body moves.</summary>
    public sealed class StepTrackerTests
    {
        private const float Frame = 0.02f;
        private readonly List<StepKind> _steps = new List<StepKind>();
        private StepTracker _tracker;

        [SetUp]
        public void StartStill()
        {
            _steps.Clear();
            _tracker = new StepTracker(2f, (kind, _) => _steps.Add(kind));
            Move(Vector3.zero, 0.1f);
        }

        [Test]
        public void Running_MakesOneStepPerStride()
        {
            Move(new Vector3(6f, 0f, 0f), 2f);

            // 12 meters, and the first step comes a little earlier.
            Assert.That(_steps.Count, Is.InRange(6, 7));
            CollectionAssert.AreEqual(new[] { StepKind.Run }, new HashSet<StepKind>(_steps));
        }

        [Test]
        public void StandingStill_IsSilent()
        {
            Move(Vector3.zero, 3f);

            CollectionAssert.IsEmpty(_steps);
        }

        [Test]
        public void Jump_LeavesAndLandsOnce()
        {
            for (float speed = 7f; speed > -7f; speed -= 20f * Frame) _tracker.Tick(new Vector3(0f, speed, 0f), Frame);
            Move(Vector3.zero, 0.5f);

            CollectionAssert.AreEqual(new[] { StepKind.Jump, StepKind.Land }, _steps);
        }

        private void Move(Vector3 velocity, float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Frame) _tracker.Tick(velocity, Frame);
        }
    }
}
