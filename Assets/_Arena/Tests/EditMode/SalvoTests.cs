using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>Frantuma-Rotta and Combustione: three shots with one command.</summary>
    public sealed class SalvoTests : AttackSystemFixture
    {
        private AbilityData Ability(string character, string id) => Character(character).AllAbilities.Single(ability => ability.Id == id);

        [Test]
        public void Salvo_ShootsTheRestOnTime()
        {
            Place("terra", "fuoco", 10f);
            AbilityData rocks = Ability("terra", "terra.frantuma_rotta");
            int last = 0;
            var salvo = new SalvoQueue((body, release, shot) => last = shot);

            salvo.Add(Owner, new AbilityRelease(rocks, Fighter.NoComboAttack));
            salvo.Tick(rocks.Salvo.SecondsBetween * 0.5f);
            Assert.AreEqual(0, last);
            salvo.Tick(rocks.Salvo.SecondsBetween * 0.6f);
            Assert.AreEqual(1, last);
            salvo.Tick(5f);
            Assert.AreEqual(2, last);
        }

        [Test]
        public void ThreeRocks_HitTheAimedEnemy()
        {
            Place("terra", "fuoco", 10f);
            AbilityData rocks = Ability("terra", "terra.frantuma_rotta");

            for (int shot = 0; shot < rocks.Salvo.Count; shot++) Launch(Owner, rocks, Enemy.Chest, shot);
            Wait(1f);

            Assert.AreEqual(110f, Hits.Sum(hit => hit.Damage), 0.02f);
        }

        [Test]
        public void ThreeFlames_FollowAnEnemyWhoIsNotAimed()
        {
            Place("fuoco", "terra", 12f);
            AbilityData flames = Ability("fuoco", "fuoco.combustione");

            for (int shot = 0; shot < flames.Salvo.Count; shot++)
                Launch(Owner, flames, Owner.Chest + new Vector3(8f, 0f, 12f), shot);
            Wait(2.2f);

            CollectionAssert.AreEqual(new[] { 40f, 40f, 40f }, Hits.Select(hit => hit.Damage));
        }

        [Test]
        public void Flames_EndAfterTwoSeconds()
        {
            Place("fuoco", "terra", 60f);

            Launch(Owner, Ability("fuoco", "fuoco.combustione"), Enemy.Chest, 1);
            Wait(5f);

            Assert.IsEmpty(Hits);
        }
    }
}
