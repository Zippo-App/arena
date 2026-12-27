using System.Linq;
using Arena.Combat;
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

        /// <summary>Blue is kept for water, so the two are never confused.</summary>
        [Test]
        public void Wind_IsNeverBlue()
        {
            Color color = Character("aria").Element.Color;

            Assert.Greater(color.r, color.b);
            Assert.Greater(color.g, color.b);
        }

        [Test]
        public void Wind_IsAlmostGrey()
        {
            // Yellow is for lightning, violet for shadow, green for poison.
            Color color = Character("aria").Element.Color;

            Assert.Less(color.r - color.b, 0.15f);
            Assert.Less(Mathf.Abs(color.r - color.g), 0.05f);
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

        /// <summary>Running down a slope the body leaves the ground for a moment, many times.</summary>
        [TestCase(0.06f, true)]
        [TestCase(0.3f, false)]
        public void Jump_StartsOnlyShortlyAfterTheGround(float seconds, bool expected)
        {
            PlaceOnGround(10f);
            Move(Owner, 0.1f);
            Raise(Owner, 5f);
            Move(Owner, seconds);

            Assert.AreEqual(expected, Jump(Owner) > 0f);
        }

        [Test]
        public void Jump_StartsOnlyOnce()
        {
            PlaceOnGround(10f);
            Move(Owner, 0.1f);
            float first = Jump(Owner);
            float second = Jump(Owner);

            Assert.Greater(first, 0f);
            Assert.Less(second, first - 0.001f);
        }

        [Test]
        public void Jump_DoesNotStartAfterADodgeInTheAir()
        {
            PlaceOnGround(10f);
            Move(Owner, 0.1f);
            Raise(Owner, 5f);
            Move(Owner, 0.06f);
            Owner.Dash(Ability("schivata"));

            Assert.LessOrEqual(Jump(Owner), 0.001f);
        }

        [Test]
        public void Fall_IsSlowerByTheRule()
        {
            PlaceOnGround(10f);
            Raise(Enemy, 20f);
            Raise(Owner, 20f);
            // Both are thrown up in the same way.
            Enemy.Push(Vector3.forward, 0f, 0.001f, 1f - Character("aria").StatusEffect.FallSlowPercent / 100f);
            Owner.Push(Vector3.forward, 0f, 0.001f);

            Move(Enemy, 0.8f);
            Move(Owner, 0.8f);

            Assert.AreEqual(0.5f, (20f - Enemy.Transform.position.y) / (20f - Owner.Transform.position.y), 0.02f);
        }

        [Test]
        public void SlowFall_EndsOnTheGround()
        {
            PlaceOnGround(10f);
            Enemy.Push(Vector3.forward, 0f, 1f, 0.5f);
            Move(Enemy, 2f);

            Raise(Enemy, 20f);
            Raise(Owner, 20f);
            Enemy.Push(Vector3.forward, 0f, 0.001f);
            Owner.Push(Vector3.forward, 0f, 0.001f);
            Move(Enemy, 0.6f);
            Move(Owner, 0.6f);

            Assert.AreEqual(Owner.Transform.position.y, Enemy.Transform.position.y, 0.01f);
        }

        [TestCase("turbolenza", true)]
        [TestCase("tornado", true)]
        [TestCase("occhio_del_ciclone", true)]
        [TestCase("fionda_barometrica", true)]
        [TestCase("attacco_pesante", false)]
        [TestCase("doppio_taglio", false)]
        public void InAir_IsLeftOnlyByWhatLifts(string id, bool expected)
        {
            PlaceOnGround(8f);

            Launch(Owner, Ability(id), expected && Ability(id).Delivery != AbilityDelivery.Projectile ? new Vector3(1000f, 0f, 8f) : Enemy.Chest);
            Wait(5f);

            Assert.IsNotEmpty(Hits);
            Assert.AreEqual(expected, Hits.Last().StatusStacks > 0);
            Assert.IsTrue(Hits.All(hit => hit.StatusStacks == 0 || hit.Motion == HitMotion.Push), "attirare non solleva");
        }

        [Test]
        public void Turbulence_OnAnOrdinaryJump_Slams()
        {
            PlaceOnGround(10f);
            Raise(Enemy, 1.2f);

            Launch(Owner, Ability("turbolenza"), new Vector3(1000f, 0f, 10f));
            Wait(1f);

            Assert.AreEqual(115f, Hits.Single().Damage);
            Assert.AreEqual(HitMotion.Slam, Hits.Single().Motion);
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
        public void Turbulence_SlamsWhoWasLifted()
        {
            PlaceOnGround(10f);
            Raise(Enemy, 2f);
            ((Fighter)Enemy.Fighter).AddStatus(Character("aria").StatusEffect, 1, "a");

            Launch(Owner, Ability("turbolenza"), new Vector3(1000f, 0f, 10f));
            Wait(1f);

            Assert.AreEqual(115f, Hits.Single().Damage);
            Assert.AreEqual(HitMotion.Slam, Hits.Single().Motion);
        }

        [TestCase(0f, "VFX_Aria_Corrente")]
        [TestCase(1.2f, "VFX_Aria_CorrenteGiu")]
        public void Turbulence_ShowsOneCurrent_InTheDirectionOfTheTarget(float height, string expected)
        {
            PlaceOnGround(10f);
            if (height > 0f) Raise(Enemy, height);

            Launch(Owner, Ability("turbolenza"), new Vector3(1000f, 0f, 10f));
            Wait(1f);

            Assert.AreEqual(expected, Shown.Single(view => view.Moment == EffectMoment.Impact).Visual.name);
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
        public void Tornado_FollowsTheEnemy()
        {
            PlaceOnGround(16f);
            AbilityData tornado = Ability("tornado");

            // It appears 6 meters away: without the pursuit it would never touch.
            Launch(Owner, tornado, new Vector3(1000f, 0f, 9f));
            GameObject visual = Shown.First().Visual;
            Wait(2f);
            Assert.Greater(visual.transform.position.z, 15f);
            Wait(3f);

            CollectionAssert.AreEqual(Enumerable.Repeat(40f, 7), Hits.Select(hit => hit.Damage), "il primo giro arriva troppo tardi");
            Assert.IsTrue(Hits.All(hit => hit.Motion == HitMotion.Push));
        }

        [Test]
        public void Tornado_OnTheEnemy_HitsEveryHalfSecondForFourSeconds()
        {
            PlaceOnGround(10f);

            Launch(Owner, Ability("tornado"), new Vector3(1000f, 0f, 10f));
            Wait(6f);

            CollectionAssert.AreEqual(Enumerable.Repeat(40f, 8), Hits.Select(hit => hit.Damage));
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
        public void Sling_LiftsHigh()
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

        [TestCase(0f, 6f, 0f)]
        [TestCase(5f, 4f, 2.4f)]
        public void Dodge_InTheAirIsShorterAndEndsWithAHighJump(float height, float meters, float jumpMeters)
        {
            PlaceOnGround(30f);
            AbilityData dodge = Ability("schivata");
            Raise(Owner, height);

            Owner.Play(dodge);
            Owner.Dash(dodge);
            Move(Owner, dodge.DashMeters(height > 0f) / dodge.MetersPerSecond + 0.02f);
            Assert.AreEqual(meters, Owner.Transform.position.z, 0.7f);
            Assert.AreEqual(height, Owner.Transform.position.y, 0.6f, "lo scatto resta alla stessa altezza");
            float top = 0f;
            for (int i = 0; i < 30; i++)
            {
                Move(Owner, 0.02f);
                top = Mathf.Max(top, Owner.Transform.position.y);
            }

            Assert.AreEqual(height + jumpMeters, top, 0.4f);
        }
    }
}
