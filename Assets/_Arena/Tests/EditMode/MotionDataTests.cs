using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using NUnit.Framework;
using UnityEditor;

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
        }
    }
}
