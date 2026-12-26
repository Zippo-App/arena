using System.Linq;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>Q of Fuoco: a leap, a dive on the crosshair and an area that burns. With the X of the Muro di Fuoco.</summary>
    public sealed class MeteorTests : AttackSystemFixture
    {
        private AbilityData Meteor => Character("fuoco").GetAbility(CombatInput.Ultimate);

        [SetUp]
        public void PlaceFighters()
        {
            Place("fuoco", "terra", 14f);
            Build(new Vector3(1000f, -0.5f, 10f), new Vector3(100f, 1f, 100f));
        }

        [Test]
        public void Leap_GoesUpAndStays()
        {
            Owner.Play(Meteor);
            Move(Owner, Meteor.WindupSeconds - 0.05f);

            Assert.AreEqual(Meteor.LeapMeters, Owner.Transform.position.y, 0.3f);
            Assert.AreEqual(1000f, Owner.Transform.position.x, 0.01f);
        }

        [Test]
        public void Dive_HitsTheAimedEnemyAndBurnsTheGround()
        {
            LeapAndDive(Enemy.Chest);

            Assert.AreEqual(100f, Hits.First().Damage);
            Assert.AreEqual(1, Hits.First().StatusStacks);
            Assert.AreEqual(6, Hits.Count(hit => hit.IsTick), "un colpo ogni mezzo secondo per 3 secondi");
            Assert.IsTrue(Hits.Where(hit => hit.IsTick).All(hit => hit.Damage == 40f && hit.StatusStacks == 1));
        }

        [Test]
        public void Dive_LandsOnTheGroundToo()
        {
            LeapAndDive(new Vector3(1000f, 0f, 10.5f));

            Assert.AreEqual(100f, Hits.First().Damage);
            Assert.AreEqual(10.5f, Owner.Transform.position.z, 1f, "atterra dove punta il mirino");
            Assert.Less(Owner.Transform.position.y, 0.6f);
        }

        [TestCase(0f)]
        [TestCase(5f)]
        [TestCase(20f)]
        public void Explosion_LiesFlatOnTheGround(float meters)
        {
            Owner.Play(Meteor);
            Move(Owner, Meteor.WindupSeconds);
            Launch(Owner, Meteor, new Vector3(1000f, 0f, meters));
            Owner.Dive(Attacks.Aim(Owner, Meteor).Direction, Meteor.MetersPerSecond);
            // Before the effects go back to the pool.
            Move(Owner, 1f);

            // The explosion and the fire that stays, not the comet.
            foreach (EffectView view in Shown.Skip(1))
                Assert.AreEqual(1f, view.Visual.transform.up.y, 0.001f, view.Moment.ToString());
            Assert.AreEqual(3, Shown.Count);
        }

        [Test]
        public void DiveFarFromTheEnemy_DoesNotHurt()
        {
            LeapAndDive(new Vector3(1015f, 0f, 0f));

            Assert.IsEmpty(Hits);
            Assert.Less(Owner.Transform.position.y, 0.6f);
        }

        [Test]
        public void LookingUp_StillLands()
        {
            // To the side, because straight ahead it would land on the enemy.
            LeapAndDive(Owner.Chest + new Vector3(20f, 20f, 0f));

            Assert.Less(Owner.Transform.position.y, 0.6f);
        }

        [TestCase(2f, 2f, true)]
        [TestCase(-2f, 2f, true)]
        [TestCase(2.2f, 0f, false)]
        [TestCase(0f, 2.2f, false)]
        public void FireWall_IsAnX(float side, float along, bool isBurnt)
        {
            AbilityData wall = Character("fuoco").AllAbilities.Single(ability => ability.Id == "fuoco.muro_di_fuoco");
            Vector3 center = Enemy.Transform.position;
            Enemy.Teleport(center + new Vector3(side, 0f, along));

            Launch(Owner, wall, center);
            Wait(3f);

            Assert.AreEqual(isBurnt, Hits.Count > 0);
            if (isBurnt) Assert.AreEqual(1, Hits.Sum(hit => hit.StatusStacks), "1 Bruciatura al contatto, non a ogni colpo");
        }

        private void LeapAndDive(Vector3 point)
        {
            Owner.Play(Meteor);
            Move(Owner, Meteor.WindupSeconds);
            Launch(Owner, Meteor, point);
            Owner.Dive(Attacks.Aim(Owner, Meteor).Direction, Meteor.MetersPerSecond);
            Move(Owner, 5f);
        }
    }
}
