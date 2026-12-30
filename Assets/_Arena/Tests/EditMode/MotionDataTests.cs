using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>Every character has every clip it needs.</summary>
    public sealed class MotionDataTests
    {
        [TestCase("terra", "Terra")]
        [TestCase("fuoco", "Fuoco")]
        [TestCase("aria", "Aria")]
        [TestCase("acqua", "Acqua")]
        public void EveryAbility_HasItsGesture(string characterId, string folder)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            Assert.IsTrue(catalog.TryGetCharacter(characterId, out CharacterData character));
            var motion = AssetDatabase.LoadAssetAtPath<MotionData>($"Assets/_Arena/Data/Characters/{folder}/MOT_{folder}.asset");

            var report = new ValidationReport();
            motion.Validate(report);
            Assert.IsEmpty(report.Errors, string.Join("\n", report.Errors));

            IEnumerable<AbilityData> abilities = character.AllAbilities;
            if (character.StructureThrow != null) abilities = abilities.Append(character.StructureThrow);
            foreach (AbilityData ability in abilities) Assert.IsNotNull(motion.GestureOf(ability), ability.name);
            Assert.AreEqual(characterId != "terra", motion.StartsFromPalms);
        }

        [TestCase("Terra")]
        [TestCase("Fuoco")]
        [TestCase("Aria")]
        [TestCase("Acqua")]
        public void Materials_ShowHitsAndKeepTheOutlineForEnemies(string folder)
        {
            foreach (string part in new[] { "Body", "Hair", "Parts" })
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Arena/Art/Characters/{folder}/CHR_{folder}_{part}.mat");
                Assert.AreEqual("Arena/Mago", material.shader.name, material.name);
                Assert.IsFalse(material.GetShaderPassEnabled("SRPDefaultUnlit"), material.name);
                Assert.IsFalse(material.GetShaderPassEnabled("UniversalForwardOnly"), material.name);
            }
        }
    }
}
