using System.Linq;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>The rules that came with Aria: who is in the air, the bubble, the tornado, the bounces and the whirlpool.</summary>
    public sealed class AirTests : AttackSystemFixture
    {
        private AbilityData Ability(string id) => Character("aria").AllAbilities.Single(ability => ability.Id == "aria." + id);

        private void PlaceOnGround(float meters)
        {
            Place("aria", "terra", meters);
            Build(new Vector3(1000f, -0.5f, 10f), new Vector3(100f, 1f, 100f));
        }

        private static void Raise(FighterBody body, float meters)
        {
            Vector3 position = body.Transform.position;
            position.y = meters;
            body.Teleport(position);
            Physics.SyncTransforms();
        }

        [TestCase(0f, false)]
        [TestCase(0.3f, false)]
        [TestCase(1f, true)]
        public void Airborne_IsWhoIsHigherThanAStep(float height, bool expected)
        {
            PlaceOnGround(10f);
            Raise(Enemy, height);

            Assert.AreEqual(expected, Enemy.IsAirborne);
        }

        [Test]
        public void Fall_IsSlowerByTheRule()
        {
            PlaceOnGround(10f);
            Raise(Enemy, 20f);
            Raise(Owner, 20f);
            Enemy.FallMultiplier = 1f - Character("aria").StatusEffect.FallSlowPercent / 100f;

            Move(Enemy, 0.6f);
            Move(Owner, 0.6f);

            Assert.AreEqual(0.8f, (20f - Enemy.Transform.position.y) / (20f - Owner.Transform.position.y), 0.01f);
        }

        [Test]
        public void Turbulence_LiftsWhoIsOnTheGround()
        {
            PlaceOnGround(10f);

            Launch(Owner, Ability("turbolenza"), new Vector3(1000f, 0f, 10f));
            Wait(1f);

            Assert.AreEqual(80f, Hits.Single().Damage);
            Assert.AreEqual(HitMotion.Push, Hits.Single().Motion);
        }

        [Test]
        public void Turbulence_SlamsWhoIsInTheAir()
        {
            PlaceOnGround(10f);
            Raise(Enemy, 2f);

            Launch(Owner, Ability("turbolenza"), new Vector3(1000f, 0f, 10f));
            Wait(1f);

            Assert.AreEqual(115f, Hits.Single().Damage);
            Assert.AreEqual(HitMotion.Slam, Hits.Single().Motion);
        }

        [Test]
        public void Slam_BringsToTheGroundAtOnce()
        {
            PlaceOnGround(10f);
            Raise(Enemy, 5f);

            Enemy.Slam();
            Move(Enemy, 0.3f);
            Assert.Less(Enemy.Transform.position.y, 0.1f);

            Enemy.Push(Vector3.forward, 0f, 2f);
            Move(Enemy, 0.2f);
            Assert.Greater(Enemy.Transform.position.y, 0.5f, "dopo lo schianto si può essere sollevati di nuovo");
        }

        [Test]
        public void Bubble_SendsBackTheLightShot()
        {
            PlaceOnGround(10f);
            Launch(Owner, Ability("deviatore"), Enemy.Chest);
            Wait(0.1f);

            Launch(Enemy, Character("terra").GetAbility(CombatInput.Light), Owner.Chest);
            Wait(1f);

            AttackHit hit = Hits.Single();
            Assert.AreSame(Enemy, hit.Target);
            Assert.AreSame(Owner, hit.Attacker);
            Assert.AreEqual(35f, hit.Damage);
        }

        [Test]
        public void Bubble_DoesNotStopSpecialAbilities()
        {
            Place("aria", "fuoco", 10f);
            Launch(Owner, Ability("deviatore"), Enemy.Chest);
            Wait(0.1f);

            Launch(Enemy, Character("fuoco").AllAbilities.Single(ability => ability.Id == "fuoco.combustione"), Owner.Chest, 1);
            Wait(1f);

            Assert.AreSame(Owner, Hits.Single().Target);
        }

        [Test]
        public void Bubble_EndsAfterItsTime()
        {
            PlaceOnGround(10f);
            Launch(Owner, Ability("deviatore"), Enemy.Chest);
            Wait(1.6f);

            Launch(Enemy, Character("terra").GetAbility(CombatInput.Light), Owner.Chest);
            Wait(1f);

            Assert.AreSame(Owner, Hits.Single().Target);
        }

        [Test]
        public void Tornado_FollowsTheEnemyAndHitsFourTimes()
        {
            PlaceOnGround(16f);
            AbilityData tornado = Ability("tornado");

            // It appears 6 meters away: without the pursuit it would never touch.
            Launch(Owner, tornado, new Vector3(1000f, 0f, 9f));
            GameObject visual = Shown.First().Visual;
            Wait(2f);
            Assert.Greater(visual.transform.position.z, 15f);
            Wait(1f);

            CollectionAssert.AreEqual(new[] { 55f, 55f, 55f }, Hits.Select(hit => hit.Damage), "il primo giro arriva troppo tardi");
            Assert.IsTrue(Hits.All(hit => hit.Motion == HitMotion.Push));
        }

        [Test]
        public void Tornado_OnTheEnemy_HitsEveryHalfSecond()
        {
            PlaceOnGround(10f);

            Launch(Owner, Ability("tornado"), new Vector3(1000f, 0f, 10f));
            Wait(4f);

            CollectionAssert.AreEqual(new[] { 55f, 55f, 55f, 55f }, Hits.Select(hit => hit.Damage));
        }

        [Test]
        public void Tornado_StopsAtAWall()
        {
            PlaceOnGround(16f);
            Build(new Vector3(1000f, 3f, 11f), new Vector3(30f, 6f, 0.5f));

            Launch(Owner, Ability("tornado"), new Vector3(1000f, 0f, 6f));
            GameObject visual = Shown.First().Visual;
            Wait(2f);

            Assert.Less(visual.transform.position.z, 10.5f);
        }

        [TestCase(5f, 0f, true)]
        [TestCase(11.5f, 0f, true)]
        [TestCase(14f, 0f, false)]
        [TestCase(6f, 2.5f, true)]
        [TestCase(6f, 5f, false)]
        [TestCase(-3f, 0f, false)]
        public void Cone_HitsOnlyWhoIsInFront(float forward, float side, bool expected)
        {
            PlaceOnGround(10f);
            Enemy.Teleport(new Vector3(1000f + side, 0f, forward));

            Launch(Owner, Ability("attacco_pesante"), new Vector3(1000f, 1f, 20f));
            Wait(0.2f);

            Assert.AreEqual(expected ? 1 : 0, Hits.Count);
            if (expected) Assert.AreEqual(60f, Hits.Single().Damage);
        }

        [Test]
        public void Cone_IsStoppedByAWall()
        {
            PlaceOnGround(8f);
            Build(new Vector3(1000f, 2f, 4f), new Vector3(10f, 4f, 0.5f));

            Launch(Owner, Ability("attacco_pesante"), Enemy.Chest);
            Wait(0.2f);

            Assert.IsEmpty(Hits);
        }

        [Test]
        public void Cut_BouncesTwiceBetweenEnemies()
        {
            PlaceOnGround(8f);
            FighterBody second = Add("fuoco", 1, new Vector3(1003f, 0f, 9f));

            Launch(Owner, Ability("doppio_taglio"), Enemy.Chest);
            Wait(2f);

            CollectionAssert.AreEqual(new[] { Enemy, second, Enemy }, Hits.Select(hit => hit.Target));
            Assert.IsTrue(Hits.All(hit => hit.Damage == 35f));
        }

        [Test]
        public void Cut_WithNobodyNear_HitsOnce()
        {
            PlaceOnGround(8f);
            Add("fuoco", 1, new Vector3(1000f, 0f, 30f));

            Launch(Owner, Ability("doppio_taglio"), Enemy.Chest);
            Wait(2f);

            Assert.AreEqual(1, Hits.Count);
        }

        [Test]
        public void Whirlpool_PullsThenExplodes()
        {
            PlaceOnGround(10f);

            Launch(Owner, Ability("occhio_del_ciclone"), new Vector3(1000f, 0f, 10f));
            Wait(1f);
            Assert.AreEqual(70f, Hits.Single().Damage);
            Assert.AreEqual(HitMotion.Pull, Hits.Single().Motion);
            // In the air above the whirlpool, but not above its explosion.
            Raise(Enemy, 2f);
            Wait(2f);

            Assert.AreEqual(95f, Hits.Last().Damage);
            Assert.AreEqual(HitMotion.Push, Hits.Last().Motion);
        }

        [Test]
        public void Whirlpool_DoesNotTouchWhoIsAboveIt()
        {
            PlaceOnGround(10f);
            Raise(Enemy, 1.5f);

            Launch(Owner, Ability("occhio_del_ciclone"), new Vector3(1000f, 0f, 10f));
            Wait(1f);

            Assert.IsEmpty(Hits);
        }

        [Test]
        public void Pull_BringsToTheCenterAndStopsThere()
        {
            PlaceOnGround(10f);

            Enemy.Pull(new Vector3(1000f, 0f, 12.5f), 5f, 3f, 1f, 2f);
            Move(Enemy, 1f);

            Assert.AreEqual(12.5f, Enemy.Transform.position.z, 0.05f);
        }

        [Test]
        public void Sling_ThrowsHigh()
        {
            PlaceOnGround(10f);

            Launch(Owner, Ability("fionda_barometrica"), Enemy.Chest);
            Wait(1f);
            Assert.AreEqual(110f, Hits.Single().Damage);

            Enemy.Push(Hits.Single().Direction, 0f, Hits.Single().Ability.Target.LiftMeters);
            float top = 0f;
            for (int i = 0; i < 60; i++)
            {
                Move(Enemy, 0.02f);
                top = Mathf.Max(top, Enemy.Transform.position.y);
            }
            Assert.AreEqual(5f, top, 0.4f);
        }

        [TestCase(0f, false)]
        [TestCase(3f, true)]
        public void Dodge_JumpsAgainOnlyInTheAir(float height, bool jumps)
        {
            PlaceOnGround(30f);
            AbilityData dodge = Ability("schivata");
            Raise(Owner, height);

            Owner.Play(dodge);
            Owner.Dash(dodge);
            Move(Owner, dodge.RangeMeters / dodge.MetersPerSecond + 0.02f);
            Assert.AreEqual(6f, Owner.Transform.position.z, 0.6f);
            float after = Owner.Transform.position.y;
            Move(Owner, 0.2f);

            Assert.AreEqual(jumps, Owner.Transform.position.y > after + 0.3f);
        }
    }
}
