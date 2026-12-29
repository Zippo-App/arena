using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using NUnit.Framework;
using UnityEditor;

namespace Arena.Tests
{
    public sealed class FatigueMeterTests
    {
        private const float Tolerance = 0.01f;
        private FatigueRuleset _rules;

        [SetUp]
        public void LoadRules() =>
            _rules = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset").Fatigue;

        [Test]
        public void Dodge_CostsDoubleOnlyWithinFiveSeconds()
        {
            var meter = new FatigueMeter(_rules, 0f);
            Assert.AreEqual(30f, meter.CostOf(CombatInput.Dodge));
            meter.Spend(CombatInput.Dodge);
            meter.Tick(4.9f);
            Assert.AreEqual(60f, meter.CostOf(CombatInput.Dodge));
            meter.Tick(0.2f);
            Assert.AreEqual(30f, meter.CostOf(CombatInput.Dodge));
        }

        [Test]
        public void DodgeSurcharge_EmptiesInFiveSeconds()
        {
            var meter = new FatigueMeter(_rules, 0f);
            Assert.AreEqual(0f, meter.DodgeSurchargeLeft);
            meter.Spend(CombatInput.Dodge);
            Assert.AreEqual(1f, meter.DodgeSurchargeLeft);
            meter.Tick(2.5f);
            Assert.AreEqual(0.5f, meter.DodgeSurchargeLeft, Tolerance);
            meter.Tick(3f);
            Assert.AreEqual(0f, meter.DodgeSurchargeLeft);
        }

        [TestCase(1)]
        [TestCase(600)]
        public void PassiveRecovery_StartsAfterTwoSeconds_AtAnyFrameRate(int frames)
        {
            var meter = new FatigueMeter(_rules, 50f);
            for (int frame = 0; frame < frames; frame++) meter.Tick(10f / frames);
            Assert.AreEqual(34f, meter.Value, Tolerance);
        }

        [Test]
        public void LightAttackAndDodge_DoNotInterruptRecovery_ButHeavyAndDamageDo()
        {
            var meter = new FatigueMeter(_rules, 50f);
            meter.Tick(2f);
            meter.Spend(CombatInput.Light);
            meter.Tick(1f);
            Assert.AreEqual(48f, meter.Value, Tolerance);

            meter.Spend(CombatInput.Dodge);
            meter.Tick(1f);
            Assert.AreEqual(76f, meter.Value, Tolerance);

            meter.Spend(CombatInput.Heavy);
            meter.Tick(2f);
            Assert.AreEqual(84f, meter.Value, Tolerance);

            meter.OnDamageTaken();
            meter.Tick(2f);
            Assert.AreEqual(84f, meter.Value, Tolerance);
        }

        [Test]
        public void Burnout_AllowsOnlyLightAttacksAndDrainsInThreeSeconds()
        {
            var meter = new FatigueMeter(_rules, 90f);
            meter.Spend(CombatInput.Signature);

            Assert.IsTrue(meter.IsInBurnout);
            Assert.AreEqual(100f, meter.Value);
            Assert.Less(meter.MoveSpeedMultiplier, 1f);
            Assert.IsTrue(meter.Allows(CombatInput.Light));
            Assert.IsFalse(meter.Allows(CombatInput.Dodge));
            Assert.IsFalse(meter.Allows(CombatInput.Ultimate));

            meter.Tick(1.5f);
            Assert.AreEqual(50f, meter.Value, Tolerance);
            Assert.IsTrue(meter.IsInBurnout);

            meter.Tick(1.6f);
            Assert.AreEqual(0f, meter.Value);
            Assert.IsFalse(meter.IsInBurnout);
            Assert.IsTrue(meter.Allows(CombatInput.Dodge));
        }

        [Test]
        public void HitsInARow_RecoverFifteenAtTheThird_ThenFiveEach()
        {
            var meter = new FatigueMeter(_rules, 50f);
            CollectionAssert.AreEqual(new[] { 0f, 0f, 15f, 5f, 5f }, new[] { 1, 2, 3, 4, 5 }.Select(meter.RecoverFromHit).ToArray());
            Assert.AreEqual(25f, meter.Value);
        }

        [Test]
        public void HitRecovery_NeverGoesBelowZero()
        {
            var meter = new FatigueMeter(_rules, 8f);
            meter.RecoverFromHit(3);
            Assert.AreEqual(0f, meter.Value);
        }
    }
}
