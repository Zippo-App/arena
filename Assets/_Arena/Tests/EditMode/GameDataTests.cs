using System.Linq;
using Arena.Core;
using Arena.Data;
using NUnit.Framework;
using UnityEditor;

namespace Arena.Tests
{
    /// <summary>
    /// Checks the shipped assets against the struttura_arena2.0 specification.
    /// When the balance changes on purpose, update the expected values here too.
    /// </summary>
    public sealed class GameDataTests
    {
        private GameCatalog _catalog;

        [SetUp]
        public void LoadCatalog()
        {
            _catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            Assert.IsNotNull(_catalog, "CAT_Game.asset non caricato");
        }

        [Test]
        public void AllReachableData_HasNoErrors()
        {
            var report = new ValidationReport();
            _catalog.Validate(report);
            _catalog.Fatigue.Validate(report);
            _catalog.Combos.Validate(report);
            _catalog.Ultimate.Validate(report);
            _catalog.Movement.Validate(report);
            _catalog.Settings.Validate(report);
            _catalog.Controls.Validate(report);
            _catalog.GameCamera.Validate(report);
            _catalog.Bots.Validate(report);
            _catalog.Training.Validate(report);
            foreach (ArenaData arena in _catalog.Arenas) arena.Validate(report);
            foreach (ModeData mode in _catalog.Modes) mode.Validate(report);
            foreach (CharacterData character in _catalog.Characters)
            {
                character.Validate(report);
                character.Element.Validate(report);
                character.StatusEffect.Validate(report);
                foreach (AbilityData ability in character.Abilities) ability.Validate(report);
                foreach (SignatureCancelVariant variant in character.SignatureCancels) variant.Ability.Validate(report);
            }

            Assert.IsEmpty(report.Errors, string.Join("\n", report.Errors));
        }

        [TestCase(CombatInput.Light, 0)]
        [TestCase(CombatInput.Heavy, 8)]
        [TestCase(CombatInput.Signature, 12)]
        [TestCase(CombatInput.Utility, 18)]
        [TestCase(CombatInput.Dodge, 30)]
        [TestCase(CombatInput.Ultimate, 0)]
        public void FatigueCosts_MatchSpec(CombatInput input, float expected)
        {
            Assert.AreEqual(expected, _catalog.Fatigue.GetBaseCost(input));
        }

        [Test]
        public void FatigueRules_MatchSpec()
        {
            FatigueRuleset rules = _catalog.Fatigue;
            Assert.AreEqual(100, rules.MaxFatigue);
            Assert.AreEqual(5, rules.DodgeRepeatWindowSeconds);
            Assert.AreEqual(2, rules.DodgeRepeatCostMultiplier);
            Assert.AreEqual(16, rules.HeavyFinisherWhiffPenalty);
            Assert.AreEqual(15, rules.ComboCompletionRecovery);
            Assert.AreEqual(1, rules.PassiveRecoveryPerSecond);
            Assert.AreEqual(3, rules.PassiveRecoveryDelaySeconds);
            Assert.IsTrue(rules.DamageTakenInterruptsRecovery);
            CollectionAssert.AreEquivalent(
                new[] { CombatInput.Heavy, CombatInput.Signature, CombatInput.Utility, CombatInput.Dodge },
                rules.InputsInterruptingRecovery);
            Assert.AreEqual(3, rules.BurnoutDurationSeconds);
            Assert.AreEqual(BurnoutRecovery.DrainOverDuration, rules.BurnoutRecovery);
            CollectionAssert.AreEqual(new[] { CombatInput.Light }, rules.InputsAllowedInBurnout);
        }

        [Test]
        public void Combos_AreSixAndOnlyLightFinishersAreCancellable()
        {
            Assert.AreEqual(3, _catalog.Combos.HitsRequired);
            CollectionAssert.AreEquivalent(
                new[] { "MS-MS-MS", "MD-MD-MS", "MD-MS-MS", "MS-MS-MD", "MS-MD-MD", "MD-MD-MD" },
                _catalog.Combos.Combos.Select(Notation));
            foreach (ComboDefinition combo in _catalog.Combos.Combos)
                Assert.AreEqual(combo.Inputs.Last() == CombatInput.Light, combo.SignatureCancellable, combo.Id);
        }

        [TestCase("terra", 1150)]
        [TestCase("fuoco", 950)]
        public void Characters_MatchSpec(string id, float health)
        {
            Assert.IsTrue(_catalog.TryGetCharacter(id, out CharacterData character));
            Assert.AreEqual(health, character.MaxHealth);
            Assert.AreEqual(3, character.SignatureCancels.Count);
        }

        [TestCase("1v1", 2)]
        [TestCase("2v2", 4)]
        [TestCase("3v3", 6)]
        public void TeamModes_MatchSpec(string displayName, int players)
        {
            ModeData mode = _catalog.Modes.Single(item => item.DisplayName == displayName);
            Assert.AreEqual(2, mode.TeamCount);
            Assert.AreEqual(players, mode.MaxPlayers);
            Assert.AreEqual(0, mode.StartingFatigue);
            Assert.AreEqual(0, mode.StartingUltimatePercent);
        }

        private static string Notation(ComboDefinition combo) =>
            string.Join("-", combo.Inputs.Select(input => input == CombatInput.Light ? "MS" : "MD"));
    }
}
