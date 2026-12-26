using System.Linq;
using Arena.Core;
using Arena.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>A projectile that lands on the head deals a quarter more. Everything else does not.</summary>
    public sealed class HeadShotTests : AttackSystemFixture
    {
        private const float HeadMeters = 1.65f;

        private AbilityData Ability(string character, string id) => Character(character).AllAbilities.Single(ability => ability.Id == id);

        private AbilityData Light(string character) => Character(character).GetAbility(CombatInput.Light);

        /// <summary>The point under the crosshair is on the skin of the enemy, on the side of who shoots.</summary>
        private Vector3 OnEnemy(float height) => Enemy.Transform.position + new Vector3(0f, height, -Enemy.BodyRadius);

        [Test]
        public void Rules_AddAQuarter()
        {
            HitRuleset rules = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset").Hits;
            var report = new ValidationReport();
            rules.Validate(report);

            Assert.IsEmpty(report.Errors);
            Assert.AreEqual(1.25f, rules.HeadDamageMultiplier, 0.0001f);
        }

        [TestCase("terra")]
        [TestCase("fuoco")]
        [TestCase("aria")]
        [TestCase("acqua")]
        public void Light_OnTheHead_IsAHeadShot(string character)
        {
            Place(character, "terra", 10f);

            Launch(Owner, Light(character), OnEnemy(HeadMeters));
            Wait(1f);

            Assert.IsTrue(Hits.First().IsHeadShot);
        }

        [TestCase(0.4f)]
        [TestCase(1.1f)]
        [TestCase(1.35f)]
        public void Light_OnTheBody_IsNot(float height)
        {
            Place("terra", "fuoco", 10f);

            Launch(Owner, Light("terra"), OnEnemy(height));
            Wait(1f);

            Assert.IsFalse(Hits.Single().IsHeadShot);
        }

        [Test]
        public void FromAbove_TheAimedPointCounts()
        {
            Place("terra", "fuoco", 6f);
            Owner.Teleport(Owner.Transform.position + Vector3.up * 5f);

            Launch(Owner, Light("terra"), OnEnemy(HeadMeters));
            Wait(1f);
            Launch(Owner, Light("terra"), OnEnemy(1.1f));
            Wait(1f);

            CollectionAssert.AreEqual(new[] { true, false }, Hits.Select(hit => hit.IsHeadShot));
        }

        [Test]
        public void Explosion_IsNever()
        {
            Place("terra", "fuoco", 10f);

            Launch(Owner, Ability("terra", "terra.catapulta"), OnEnemy(HeadMeters));
            Wait(2f);

            Assert.IsNotEmpty(Hits);
            Assert.IsFalse(Hits.Any(hit => hit.IsHeadShot));
        }
    }
}
