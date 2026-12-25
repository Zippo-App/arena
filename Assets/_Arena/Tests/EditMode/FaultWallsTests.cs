using System.Linq;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>Q of Terra: two walls at the sides of the aimed point, that crash on it.</summary>
    public sealed class FaultWallsTests : AttackSystemFixture
    {
        private AbilityData Fault => Character("terra").GetAbility(CombatInput.Ultimate);

        [SetUp]
        public void PlaceFighters() => Place("terra", "fuoco", 14f);

        [Test]
        public void EnemyBetweenTheWalls_IsHitOnceWhenTheyClose()
        {
            Launch(Owner, Fault, Enemy.Transform.position);
            Wait(Fault.ImpactDelaySeconds - 0.05f);
            Assert.IsEmpty(Hits);

            Wait(1f);

            Assert.AreEqual(300f, Hits.Single().Damage);
        }

        [TestCase(4.5f)]
        [TestCase(-4.5f)]
        public void WhoIsOnASide_IsPushedTowardsTheMiddle(float meters)
        {
            Vector3 center = Enemy.Transform.position;
            Enemy.Teleport(center + new Vector3(meters, 0f, 0f));

            Launch(Owner, Fault, center);
            Wait(2f);

            Assert.Less(Hits.Single().Direction.x * meters, 0f);
        }

        [TestCase(9f, 0f)]
        [TestCase(0f, 7f)]
        public void WhoIsOutside_IsSafe(float side, float along)
        {
            Vector3 center = Enemy.Transform.position;
            Enemy.Teleport(center + new Vector3(side, 0f, along));

            Launch(Owner, Fault, center);
            Wait(2.5f);

            Assert.IsEmpty(Hits);
        }

        [Test]
        public void WaitingWalls_StopEnemyShots()
        {
            Vector3 center = Enemy.Transform.position;
            Launch(Owner, Fault, center);
            Enemy.Teleport(center + new Vector3(15f, 0f, 0f));
            Owner.Teleport(center + new Vector3(0f, 0f, 0f));

            Launch(Enemy, Character("fuoco").GetAbility(CombatInput.Light), Owner.Chest);
            Wait(1f);

            Assert.IsEmpty(Hits);
        }
    }
}
