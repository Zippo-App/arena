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
        private StatusMeter _meter;

        [SetUp]
        public void SetUp()
        {
            _crack = AssetDatabase.LoadAssetAtPath<StatusEffectData>(Characters + "Terra/STS_Terra_Crepa.asset");
            _burn = AssetDatabase.LoadAssetAtPath<StatusEffectData>(Characters + "Fuoco/STS_Fuoco_Bruciatura.asset");
            _meter = new StatusMeter();
        }

        [Test]
        public void StacksStopAtTheMaximum()
        {
            _meter.Add(_crack, _crack.MaxStacks + 5, "a");
            Assert.AreEqual(_crack.MaxStacks, _meter.Stacks.Single().Stacks);
        }

        [Test]
        public void ConsumingRemovesTheEffect()
        {
            _meter.Add(_burn, 2, "a");
            Assert.AreEqual(2, _meter.Consume(_burn));
            Assert.AreEqual(0, _meter.Consume(_burn));
            Assert.IsEmpty(_meter.Stacks);
            Assert.AreEqual(1f, _meter.DamageTakenMultiplier);
        }

        [Test]
        public void CrackSlowsAndIncreasesDamage()
        {
            _meter.Add(_crack, 1, "a");
            Assert.AreEqual(1.08f, _meter.DamageTakenMultiplier, 0.001f);
            Assert.AreEqual(0.9f, _meter.MoveSpeedMultiplier, 0.001f);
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
            for (float time = 0f; time < _burn.DurationSeconds + 0.5f; time += 0.05f) _meter.Tick(0.05f);

            Assert.IsEmpty(_meter.Stacks);
            Assert.AreEqual(_burn.DamagePerSecond * 2f * _burn.DurationSeconds, damages.Sum(), _burn.DamagePerSecond * 1.01f);
        }

        [Test]
        public void NewStacksRestartTheDuration()
        {
            _meter.Add(_burn, 1, "a");
            _meter.Tick(_burn.DurationSeconds * 0.9f);
            _meter.Add(_burn, 1, "a");
            _meter.Tick(_burn.DurationSeconds * 0.9f);
            Assert.AreEqual(2, _meter.Stacks.Single().Stacks);
        }
    }
}
