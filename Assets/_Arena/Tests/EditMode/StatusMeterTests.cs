using System.Collections.Generic;
using System.Linq;
using Arena.Combat;
using Arena.Data;
using NUnit.Framework;
using UnityEditor;

namespace Arena.Tests
{
    public sealed class StatusMeterTests
    {
        private const string Characters = "Assets/_Arena/Data/Characters/";

        private StatusEffectData _crack;
        private StatusEffectData _burn;
        private StatusEffectData _wet;
        private StatusMeter _meter;

        [SetUp]
        public void SetUp()
        {
            _crack = AssetDatabase.LoadAssetAtPath<StatusEffectData>(Characters + "Terra/STS_Terra_Crepa.asset");
            _burn = AssetDatabase.LoadAssetAtPath<StatusEffectData>(Characters + "Fuoco/STS_Fuoco_Bruciatura.asset");
            _wet = AssetDatabase.LoadAssetAtPath<StatusEffectData>(Characters + "Acqua/STS_Acqua_Bagnato.asset");
            _meter = new StatusMeter();
        }

        [Test]
        public void StacksStopAtTheMaximum()
        {
            _meter.Add(_crack, _crack.MaxStacks + 5, "a");
            Assert.AreEqual(_crack.MaxStacks, _meter.Stacks.Single().Stacks);
        }

        [Test]
        public void WetSlowsForEachStack()
        {
            for (int stacks = 1; stacks <= 3; stacks++)
            {
                _meter.Add(_wet, 1, "a");
                Assert.AreEqual(1f - 0.04f * stacks, _meter.MoveSpeedMultiplier, 0.001f);
            }
            _meter.Add(_wet, 1, "a");
            Assert.AreEqual(0.88f, _meter.MoveSpeedMultiplier, 0.001f, "mai più di tre");
        }

        [Test]
        public void CrackOnlyIncreasesDamage()
        {
            _meter.Add(_crack, 1, "a");
            Assert.AreEqual(1.1f, _meter.DamageTakenMultiplier, 0.001f);
            Assert.AreEqual(1f, _meter.MoveSpeedMultiplier);
        }

        [Test]
        public void CrackEndsSoonAfterSteppingAway()
        {
            _meter.Add(_crack, 1, "a");
            for (int frame = 0; frame < 20; frame++) _meter.Tick(0.02f);
            Assert.IsEmpty(_meter.Stacks);
        }

        [Test]
        public void BurnDealsItsDamageOverTimeAndEnds()
        {
            var damages = new List<float>();
            _meter.Damaged += (sourceId, damage) =>
            {
                Assert.AreEqual("b", sourceId);
                damages.Add(damage);
            };
            _meter.Add(_burn, 1, "a");
            _meter.Add(_burn, 1, "b");
            Wait(2.1f);

            Assert.IsEmpty(_meter.Stacks);
            Assert.AreEqual(24f, damages.Sum(), 0.01f, "un secondo con due accumuli e uno con uno");
        }

        [Test]
        public void StacksGoAwayOneEverySecond()
        {
            foreach (StatusEffectData status in new[] { _burn, _wet })
            {
                _meter.Add(status, 3, "a");
                foreach (int left in new[] { 2, 1 })
                {
                    Wait(1f);
                    Assert.AreEqual(left, _meter.Stacks.Single().Stacks, status.Id);
                }
                Wait(1f);
                Assert.IsEmpty(_meter.Stacks, status.Id);
            }
        }

        [Test]
        public void ANewStackDoesNotRestartTheTime()
        {
            _meter.Add(_burn, 1, "a");
            Wait(0.8f);
            _meter.Add(_burn, 1, "a");
            Assert.AreEqual(2, _meter.Stacks.Single().Stacks);
            Wait(0.3f);
            Assert.AreEqual(1, _meter.Stacks.Single().Stacks);
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void OneBurnDealsItsWholeDamageAtAnyFrameRate(int framesPerSecond)
        {
            float damage = 0f;
            _meter.Damaged += (sourceId, dealt) => damage += dealt;
            _meter.Add(_burn, 1, "a");
            for (int frame = 0; frame < framesPerSecond * 2; frame++) _meter.Tick(1f / framesPerSecond);
            Assert.AreEqual(8f, damage, 0.01f);
        }

        /// <summary>A little more than asked, against the errors of adding short frames.</summary>
        private void Wait(float seconds)
        {
            int frames = (int)System.Math.Round(seconds * 100f);
            for (int frame = 0; frame < frames; frame++) _meter.Tick(0.010001f);
        }
    }
}
