using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>MD on an own pillar or wall throws it where the player looks.</summary>
    public sealed class StructureThrowTests : AttackSystemFixture
    {
        private CharacterData Terra => Character("terra");

        [SetUp]
        public void PlaceFighters() => Place("terra", "terra", 15f);

        [TestCase(CombatInput.Signature)]
        [TestCase(CombatInput.Utility)]
        public void AimedStructure_FliesAndHitsOnce(CombatInput input)
        {
            Raise(input, 4f);
            Look(new Vector3(0f, 1.2f, 15f));
            Assert.IsTrue(Attacks.AimsAtStructure(Owner));

            Throw();
            Wait(2f);

            AttackHit hit = Hits.Single();
            Assert.AreSame(Enemy, hit.Target);
            Assert.AreEqual(Terra.StructureThrow.Damage, hit.Damage);
            Assert.Greater(hit.Direction.z, 0.9f);
            Assert.IsFalse(Attacks.AimsAtStructure(Owner), "la struttura non deve restare al suo posto");
        }

        [Test]
        public void StructureOutOfTheCrosshair_IsNotThrown()
        {
            Raise(CombatInput.Signature, 4f);
            Look(new Vector3(15f, 1.2f, 0f));

            Attacks.Grab(Owner);

            Assert.IsFalse(Attacks.HasGrabbed(Owner));
        }

        [Test]
        public void StructureOfAnEnemy_IsNotThrown()
        {
            Raise(CombatInput.Signature, 4f);
            Look(Enemy, Owner.Chest);

            Assert.IsFalse(Attacks.AimsAtStructure(Enemy));
        }

        [Test]
        public void EndedStructure_LeavesTheNormalHeavyAttack()
        {
            Raise(CombatInput.Signature, 4f);
            Look(new Vector3(0f, 1.2f, 15f));
            Attacks.Grab(Owner);

            Wait(5f);

            Assert.IsFalse(Attacks.HasGrabbed(Owner));
        }

        [Test]
        public void LookingAtItsFoot_ThrowsItForward()
        {
            Raise(CombatInput.Signature, 4f);
            Look(new Vector3(0f, 0f, 5f));
            Attacks.Grab(Owner);

            Vector3 direction = Attacks.Aim(Owner, Terra.StructureThrow).Direction;

            Assert.AreEqual(0f, direction.y, 0.001f);
            Assert.Greater(direction.z, 0.99f);
        }

        private void Raise(CombatInput input, float meters)
        {
            AbilityData ability = Terra.GetAbility(input);
            var release = new AbilityRelease(ability, Fighter.NoComboAttack);
            Vector3 position = Owner.Transform.position + new Vector3(0f, 0f, meters);
            Attacks.Launch(Owner, release, new AttackPlacement(position, Vector3.forward));
            Wait(ability.ImpactDelaySeconds + 0.1f);
            Hits.Clear();
        }

        /// <summary>The point is relative to the feet of the owner.</summary>
        private void Look(Vector3 point) => Look(Owner, Owner.Transform.position + point);

        private void Throw()
        {
            AbilityData ability = Terra.StructureThrow;
            Attacks.Grab(Owner);
            Attacks.Launch(Owner, new AbilityRelease(ability, Fighter.NoComboAttack), Attacks.Aim(Owner, ability));
        }
    }
}
