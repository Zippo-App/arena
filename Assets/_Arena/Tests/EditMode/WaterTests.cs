using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>The rules that came with Acqua: waves that carry, what stays on who is hit, the healing whirl, the wet trail and the stun.</summary>
    public sealed class WaterTests : AttackSystemFixture
    {
        private AbilityData Ability(string id) => Character("acqua").AllAbilities.Single(ability => ability.Id == "acqua." + id);

        private void PlaceOnGround(float meters)
        {
            Place("acqua", "terra", meters);
            Build(new Vector3(1000f, -0.5f, 10f), new Vector3(100f, 1f, 100f));
        }

        [Test]
        public void Water_IsClearlyBlue()
        {
            Color color = Character("acqua").Element.Color;

            Assert.Greater(color.b, color.g);
            Assert.Greater(color.b - color.r, 0.5f, "mai grigia come il vento");
        }

        [TestCase(4f, 0f, true)]
        [TestCase(20f, 0f, true)]
        [TestCase(12f, 4.8f, true)]
        [TestCase(12f, -4.8f, true)]
        [TestCase(12f, 6.5f, false)]
        [TestCase(30f, 0f, false)]
        [TestCase(-3f, 0f, false)]
        public void Tsunami_IsTenMetersWide(float forward, float side, bool expected)
        {
            PlaceOnGround(10f);
            Enemy.Teleport(new Vector3(1000f + side, 0f, forward));

            Launch(Owner, Ability("tsunami"), new Vector3(1000f, 1f, 40f));
            Wait(3f);

            Assert.AreEqual(expected ? 1 : 0, Hits.Count);
            if (!expected) return;
            Assert.AreEqual(250f, Hits.Single().Damage);
            Assert.AreEqual(1, Hits.Single().StatusStacks);
            Assert.AreEqual(HitMotion.Carry, Hits.Single().Motion);
            Assert.Greater(Hits.Single().Direction.z, 0.99f, "trascina in avanti");
        }

        [Test]
        public void Tsunami_CarriesNoFurtherThanItGoes()
        {
            PlaceOnGround(22f);

            Launch(Owner, Ability("tsunami"), Enemy.Chest);
            Wait(3f);

            Assert.AreEqual(2f, Hits.Single().CarryMeters, 0.05f);
        }

        [Test]
        public void Tsunami_HitsEverybodyOnce()
        {
            PlaceOnGround(8f);
            Add("fuoco", 1, new Vector3(1003f, 0f, 14f));
            Add("aria", 1, new Vector3(996f, 0f, 14f));

            Launch(Owner, Ability("tsunami"), new Vector3(1000f, 1f, 40f));
            Wait(3f);

            Assert.AreEqual(3, Hits.Count);
            Assert.AreEqual(3, Hits.Select(hit => hit.Target).Distinct().Count());
        }

        [Test]
        public void Wave_IsStoppedOnlyWhereThereIsAPillar()
        {
            PlaceOnGround(12f);
            FighterBody beside = Add("fuoco", 1, new Vector3(1003.5f, 0f, 12f));
            Build(new Vector3(1000f, 3f, 6f), new Vector3(2.5f, 6f, 1f));

            Launch(Owner, Ability("tsunami"), new Vector3(1000f, 1f, 40f));
            Wait(3f);

            Assert.AreSame(beside, Hits.Single().Target);
        }

        [Test]
        public void Wave_EndsAtAWall()
        {
            PlaceOnGround(12f);
            Build(new Vector3(1000f, 3f, 6f), new Vector3(40f, 6f, 1f));

            Launch(Owner, Ability("tsunami"), Enemy.Chest);
            GameObject visual = Shown.First().Visual;
            Wait(3f);

            Assert.IsEmpty(Hits);
            Assert.Less(visual.transform.position.z, 6f);
        }

        [Test]
        public void Undertow_HitsOnTheWayOut_AndBringsBackOnTheReturn()
        {
            PlaceOnGround(7f);

            Launch(Owner, Ability("risacca"), Enemy.Chest);
            Wait(0.6f);
            Assert.AreEqual(110f, Hits.Single().Damage);
            Assert.AreEqual(1, Hits.Single().StatusStacks);
            Assert.AreEqual(HitMotion.None, Hits.Single().Motion);

            Wait(2f);
            Assert.AreEqual(2, Hits.Count);
            AttackHit back = Hits.Last();
            Assert.AreEqual(0f, back.Damage, "il danno arriva una volta sola");
            Assert.AreEqual(0, back.StatusStacks);
            Assert.AreEqual(HitMotion.Carry, back.Motion);
            Assert.Less(back.Direction.z, -0.99f, "verso chi l'ha lanciata");
            Assert.AreEqual(5.8f, back.CarryMeters, 0.05f, "fino davanti a chi l'ha lanciata, mai addosso");
        }

        [Test]
        public void Undertow_CanBeJumped()
        {
            PlaceOnGround(7f);
            Enemy.Teleport(new Vector3(1000f, 1.6f, 7f));

            Launch(Owner, Ability("risacca"), new Vector3(1000f, 1f, 20f));
            Wait(3f);

            Assert.IsEmpty(Hits);
        }

        [Test]
        public void Carry_MovesTheBodyWithTheWave()
        {
            PlaceOnGround(6f);

            Enemy.Push(Vector3.back, 4f, 0f, 1f, Ability("risacca").MetersPerSecond);
            Move(Enemy, 0.15f);
            Assert.AreEqual(6f - 0.15f * 13f, Enemy.Transform.position.z, 0.5f);

            Move(Enemy, 1f);
            Assert.AreEqual(2f, Enemy.Transform.position.z, 0.2f);
        }

        [Test]
        public void Bond_DealsDamageThreeTimes()
        {
            PlaceOnGround(8f);

            Attacks.Attach(Owner, Ability("legame_idrico"), Enemy);
            Wait(2f);

            CollectionAssert.AreEqual(new[] { 35f, 35f, 35f }, Hits.Select(hit => hit.Damage));
            Assert.IsTrue(Hits.All(hit => hit.IsTick && hit.StatusStacks == 0));
        }

        [Test]
        public void Bond_GoesFromTheUserToTheEnemy()
        {
            PlaceOnGround(8f);

            Attacks.Attach(Owner, Ability("legame_idrico"), Enemy);
            Transform visual = Shown.Last().Visual.transform;
            Enemy.Teleport(new Vector3(1004f, 0f, 11f));
            Wait(0.1f);

            Vector3 end = visual.position + visual.rotation * Vector3.forward * visual.localScale.z;
            Assert.Less(Vector3.Distance(Owner.Muzzle, visual.position), 0.1f);
            Assert.Less(Vector3.Distance(Enemy.Chest, end), 0.2f, "lo segue quando si muove");
        }

        [Test]
        public void Bubble_ImplodesAtTheEnd()
        {
            PlaceOnGround(8f);

            Attacks.Attach(Owner, Ability("bolla_implosiva"), Enemy);
            Wait(0.44f);
            Assert.IsEmpty(Hits);
            Wait(0.2f);

            Assert.AreEqual(125f, Hits.Single().Damage);
        }

        [Test]
        public void Stun_InterruptsAndPreventsEverything()
        {
            PlaceOnGround(8f);
            var fighter = (Fighter)Enemy.Fighter;
            Assert.IsTrue(fighter.TryUse(CombatInput.Heavy));

            fighter.AddStatus(Character("acqua").StunEffect, 1, "a");

            Assert.IsTrue(fighter.IsStunned);
            Assert.IsFalse(fighter.IsBusy, "il gesto in corso si ferma");
            Assert.IsFalse(fighter.TryUse(CombatInput.Light));
            Assert.IsFalse(fighter.TryUse(CombatInput.Dodge));
            fighter.Tick(0.6f);
            Assert.IsFalse(fighter.IsStunned);
            Assert.IsTrue(fighter.TryUse(CombatInput.Light));
        }

        [Test]
        public void Whirl_HealsOnlyWhileItLasts()
        {
            PlaceOnGround(8f);
            Assert.AreEqual(0f, Attacks.HealPercentOf(Owner));

            Launch(Owner, Ability("mulinello_d_acqua"), Enemy.Chest);
            Wait(0.1f);
            Assert.AreEqual(5f, Attacks.HealPercentOf(Owner));
            Assert.AreEqual(0f, Attacks.HealPercentOf(Enemy));
            Wait(4.5f);
            Assert.AreEqual(5f, Attacks.HealPercentOf(Owner));
            Wait(0.6f);

            Assert.AreEqual(0f, Attacks.HealPercentOf(Owner));
            Assert.IsEmpty(Hits, "non fa danno a chi è vicino");
        }

        [Test]
        public void Healing_NeverGoesOverTheMaximum()
        {
            PlaceOnGround(8f);
            var fighter = (Fighter)Owner.Fighter;

            fighter.Heal(50f);

            Assert.AreEqual(900f, fighter.Health);
        }

        [TestCase(6f, 0f, true)]
        [TestCase(9f, 3f, true)]
        [TestCase(12f, 0f, false)]
        [TestCase(5f, 5f, false)]
        public void Lash_HitsWhoIsInFront(float forward, float side, bool expected)
        {
            PlaceOnGround(8f);
            Enemy.Teleport(new Vector3(1000f + side, 0f, forward));

            Launch(Owner, Ability("frusta_d_acqua"), new Vector3(1000f, 1f, 20f));
            Wait(0.2f);

            Assert.AreEqual(expected ? 1 : 0, Hits.Count);
            if (expected) Assert.AreEqual(65f, Hits.Single().Damage);
        }

        [Test]
        public void Waterfall_AsksToConsumeWhatIsWet()
        {
            PlaceOnGround(8f);
            AbilityData waterfall = Ability("cascata");

            Assert.AreEqual(35f, waterfall.Target.DamagePerConsumedStack);
            Launch(Owner, waterfall, new Vector3(1000f, 0f, 8f));
            Wait(0.4f);
            Assert.IsEmpty(Hits, "prima cade");
            Wait(0.3f);

            Assert.AreEqual(70f, Hits.Single().Damage);
            Assert.AreEqual(1, Hits.Single().StatusStacks);
        }

        [Test]
        public void Dodge_LeavesATrailThatWetsWhoCrossesIt()
        {
            PlaceOnGround(20f);
            AbilityData dodge = Ability("schivata");
            Launch(Owner, dodge, Enemy.Chest);
            Owner.Play(dodge);
            Owner.Dash(dodge);
            Move(Owner, 0.5f);
            Assert.AreEqual(5.5f, Owner.Transform.position.z, 0.7f);
            Assert.IsEmpty(Contacts);

            Enemy.Teleport(new Vector3(1000f, 0f, 3f));
            Wait(0.2f);
            Assert.AreEqual(1, Contacts.Count, "una volta sola per scia");
            Assert.AreSame(Enemy, Contacts.Single().Target);
        }
    }
}
