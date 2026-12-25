using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>F of Fuoco: hurts who is near and destroys projectiles for a moment.</summary>
    public sealed class DetonationTests : AttackSystemFixture
    {
        private AbilityData Detonation => Character("fuoco").GetAbility(CombatInput.Utility);

        [Test]
        public void NearEnemy_IsHurtOnce()
        {
            Place("fuoco", "terra", 2.5f);

            Detonate();
            Wait(1.5f);

            Assert.AreEqual(Detonation.Damage, Hits.Single(hit => hit.Ability == Detonation).Damage);
        }

        [Test]
        public void FarEnemy_IsNotHurt()
        {
            Place("fuoco", "terra", 8f);

            Detonate();
            Wait(1.5f);

            Assert.IsEmpty(Hits);
        }

        [TestCase(CombatInput.Light)]
        [TestCase(CombatInput.Heavy)]
        public void EnemyProjectile_IsDestroyed(CombatInput input)
        {
            Place("fuoco", "fuoco", 8f);

            Shoot(Enemy, Owner, input);
            Detonate();
            Wait(1.5f);

            Assert.IsEmpty(Hits);
        }

        [Test]
        public void EnemyProjectile_HitsWhenTheBubbleHasEnded()
        {
            Place("fuoco", "fuoco", 8f);

            Detonate();
            Wait(Detonation.Lingering.Seconds + 0.2f);
            Shoot(Enemy, Owner, CombatInput.Light);
            Wait(1.5f);

            Assert.AreSame(Owner, Hits.Single().Target);
        }

        [Test]
        public void OwnProjectile_Passes()
        {
            Place("fuoco", "fuoco", 8f);

            Detonate();
            Shoot(Owner, Enemy, CombatInput.Light);
            Wait(1.5f);

            Assert.AreSame(Enemy, Hits.Single().Target);
        }

        [Test]
        public void Bubble_FollowsWhoUsesIt()
        {
            Place("fuoco", "fuoco", 14f);

            Detonate();
            Wait(0.1f);
            Owner.Transform.position += new Vector3(6f, 0f, 0f);
            Shoot(Enemy, Owner, CombatInput.Light);
            Wait(1.5f);

            Assert.IsEmpty(Hits);
        }

        private void Detonate()
        {
            var release = new AbilityRelease(Detonation, Fighter.NoComboAttack);
            Attacks.Launch(Owner, release, Attacks.Aim(Owner, Detonation));
        }

        private void Shoot(FighterBody from, FighterBody to, CombatInput input)
        {
            AbilityData ability = Character("fuoco").GetAbility(input);
            Look(from, to.Chest);
            Attacks.Launch(from, new AbilityRelease(ability, Fighter.NoComboAttack), Attacks.Aim(from, ability));
        }
    }
}
