using System.Linq;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>The cracks of Terra and the trail of Fuoco: they act on who steps on them.</summary>
    public sealed class GroundMarksTests : AttackSystemFixture
    {
        private AbilityData Heavy => Character("terra").GetAbility(CombatInput.Heavy);
        private AbilityData Dodge(string id) => Character(id).GetAbility(CombatInput.Dodge);

        [Test]
        public void HeavyOnAnEnemy_CracksTheGroundUnderThem()
        {
            Place("terra", "fuoco", 10f);

            Launch(Owner, Heavy, Enemy.Chest);
            Wait(1f);

            Assert.AreEqual(0, Hits.Single().StatusStacks, "la Crepa non passa più dal colpo");
            Assert.IsTrue(Contacts.Count > 0 && Contacts.All(contact => contact.Target == Enemy && contact.Stacks == 1));
        }

        [Test]
        public void Crack_LastsTwoSeconds()
        {
            Place("terra", "fuoco", 10f);
            Launch(Owner, Heavy, Enemy.Chest);
            Wait(0.6f);

            Wait(2f);
            Contacts.Clear();
            Wait(0.5f);

            Assert.IsEmpty(Contacts);
        }

        [Test]
        public void Crack_ActsOnlyOnWhoIsOnIt()
        {
            Place("terra", "fuoco", 10f);
            Launch(Owner, Heavy, Enemy.Chest);
            Wait(0.6f);

            Enemy.Teleport(Enemy.Transform.position + new Vector3(6f, 0f, 0f));
            Contacts.Clear();
            Wait(0.3f);

            Assert.IsEmpty(Contacts);
        }

        [Test]
        public void HeavyOnTheGround_LeavesACrackThere()
        {
            Place("terra", "fuoco", 10f);
            Build(new Vector3(1000f, -0.5f, 5f), new Vector3(60f, 1f, 60f));

            Launch(Owner, Heavy, new Vector3(1000f, 0f, 8f));
            Wait(0.5f);
            Enemy.Teleport(new Vector3(1000f, 0f, 7f));
            Wait(0.5f);

            Assert.IsEmpty(Hits);
            Assert.IsNotEmpty(Contacts);
        }

        [Test]
        public void HeavyOnAWall_LeavesNoCrack()
        {
            Place("terra", "fuoco", 10f);
            Build(new Vector3(1000f, 2f, 9f), new Vector3(20f, 6f, 0.5f));

            Launch(Owner, Heavy, Enemy.Chest);
            Wait(1f);

            Assert.IsEmpty(Hits);
            Assert.IsEmpty(Contacts);
        }

        [Test]
        public void FireDodge_BurnsOnceWhoStepsOnTheTrail()
        {
            Place("fuoco", "terra", 3f);
            AbilityData dodge = Dodge("fuoco");

            Launch(Owner, dodge, Enemy.Chest);
            Owner.Transform.position += new Vector3(-5f, 0f, 0f);
            Wait(0.3f);
            Assert.IsEmpty(Contacts);
            Enemy.Teleport(new Vector3(997f, 0f, 0f));
            Wait(0.5f);

            GroundContact contact = Contacts.Single();
            Assert.AreSame(Enemy, contact.Target);
            Assert.AreEqual(1, contact.Stacks);
        }

        [Test]
        public void EarthDodge_LeavesNoStatus()
        {
            Place("terra", "fuoco", 0.5f);

            Launch(Owner, Dodge("terra"), Enemy.Chest);
            Wait(0.5f);

            Assert.IsEmpty(Contacts);
        }

        [Test]
        public void EarthDodge_PassesUnderTheShots()
        {
            Place("fuoco", "terra", 6f);
            Enemy.Play(Dodge("terra"));
            Assert.IsTrue(Enemy.IsUnderground);

            Launch(Owner, Character("fuoco").GetAbility(CombatInput.Light), Enemy.Chest);
            Wait(1.5f);
            Assert.IsEmpty(Hits);

            for (int frame = 0; frame < 30; frame++) Enemy.Animate(0.02f);
            Assert.IsFalse(Enemy.IsUnderground);
            Launch(Owner, Character("fuoco").GetAbility(CombatInput.Light), Enemy.Chest);
            Wait(1.5f);
            Assert.AreSame(Enemy, Hits.Single().Target);
        }
    }
}
