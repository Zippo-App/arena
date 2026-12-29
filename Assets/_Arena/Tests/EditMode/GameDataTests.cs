using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using Arena.UI;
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
        public void EveryStatus_IsFoundByItsId()
        {
            foreach (StatusEffectData status in _catalog.Statuses)
            {
                Assert.IsTrue(_catalog.TryGetStatus(status.Id, out StatusEffectData found));
                Assert.AreSame(status, found);
            }
            Assert.IsFalse(_catalog.TryGetStatus("inesistente", out _));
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
            _catalog.Feel.Validate(report);
            _catalog.Quality.Validate(report);
            _catalog.Sounds.Validate(report);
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

        [TestCase("mode.1v1", "arena.elementale")]
        [TestCase("mode.2v2", "arena.elementale")]
        [TestCase("mode.3v3", "arena.elementale")]
        [TestCase("mode.ffa", "arena.seiporte")]
        public void EveryMode_IsPlayedInItsOwnArena(string modeId, string arenaId)
        {
            Assert.IsTrue(_catalog.TryGetMode(modeId, out ModeData mode));
            CollectionAssert.AreEqual(new[] { arenaId }, _catalog.Arenas.Where(arena => arena.Supports(mode)).Select(arena => arena.Id));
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

        [TestCase("terra", 1100)]
        [TestCase("fuoco", 950)]
        [TestCase("aria", 950)]
        [TestCase("acqua", 1000)]
        public void Characters_MatchSpec(string id, float health)
        {
            Assert.IsTrue(_catalog.TryGetCharacter(id, out CharacterData character));
            Assert.AreEqual(health, character.MaxHealth);
            Assert.AreEqual(3, character.SignatureCancels.Count);
        }

        [TestCase("terra", CombatInput.Light, 35)]
        [TestCase("terra", CombatInput.Heavy, 70)]
        [TestCase("terra", CombatInput.Signature, 110)]
        [TestCase("terra", CombatInput.Ultimate, 300)]
        [TestCase("fuoco", CombatInput.Light, 35)]
        [TestCase("fuoco", CombatInput.Heavy, 70)]
        [TestCase("fuoco", CombatInput.Signature, 65)]
        [TestCase("fuoco", CombatInput.Utility, 50)]
        [TestCase("fuoco", CombatInput.Ultimate, 100)]
        [TestCase("aria", CombatInput.Light, 28)]
        [TestCase("aria", CombatInput.Heavy, 60)]
        [TestCase("aria", CombatInput.Signature, 80)]
        [TestCase("acqua", CombatInput.Light, 30)]
        [TestCase("acqua", CombatInput.Heavy, 65)]
        [TestCase("acqua", CombatInput.Signature, 110)]
        [TestCase("acqua", CombatInput.Ultimate, 250)]
        public void Damage_MatchesSpec(string id, CombatInput input, float damage)
        {
            Assert.IsTrue(_catalog.TryGetCharacter(id, out CharacterData character));
            Assert.AreEqual(damage, character.GetAbility(input).Damage);
        }

        [TestCase("terra", "terra.eruzione", 140)]
        [TestCase("terra", "terra.catapulta", 140)]
        [TestCase("terra", "terra.frantuma_rotta", 110)]
        [TestCase("fuoco", "fuoco.combustione", 120)]
        [TestCase("fuoco", "fuoco.muro_di_fuoco", 80)]
        [TestCase("fuoco", "fuoco.vampa_di_ritorno", 70)]
        [TestCase("aria", "aria.doppio_taglio", 105)]
        [TestCase("aria", "aria.fionda_barometrica", 110)]
        [TestCase("aria", "aria.occhio_del_ciclone", 70)]
        [TestCase("acqua", "acqua.risacca", 110)]
        public void ComboAbilities_MatchSpec(string id, string ability, float damageOfAllShots)
        {
            Assert.IsTrue(_catalog.TryGetCharacter(id, out CharacterData character));
            AbilityData data = character.AllAbilities.Single(item => item.Id == ability);
            Assert.AreEqual(damageOfAllShots, data.Damage * data.Salvo.Count, 0.02f);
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

        [Test]
        public void GraphicsLevels_AreTheOptionsOfTheSetting()
        {
            Assert.IsTrue(_catalog.Settings.TryGetSetting(SettingIds.Quality, out SettingDefinition setting));
            CollectionAssert.AreEquivalent(
                setting.Options.Select(option => option.Id),
                _catalog.Quality.Levels.Select(level => level.Id).Append(SettingOptions.AutomaticQuality));
        }

        [TestCase(SettingIds.FrameLimit)]
        [TestCase(SettingIds.CameraShake)]
        [TestCase(SettingIds.Flashes)]
        [TestCase(SettingIds.Statistics)]
        public void NewSettings_AreInTheList(string id) => Assert.IsTrue(_catalog.Settings.TryGetSetting(id, out _));

        [Test]
        public void EveryMoveOfTheRoster_HasItsOwnVideo()
        {
            var videos = new HashSet<string>();
            foreach (CharacterData character in _catalog.Characters)
            {
                FileAssert.Exists(character.StatusEffect.PreviewPath, character.StatusEffect.name);
                Assert.IsTrue(videos.Add(character.StatusEffect.PreviewPath), character.StatusEffect.name + ": video già usato");
                foreach (AbilityData ability in character.Abilities.Concat(character.SignatureCancels.Select(variant => variant.Ability)))
                {
                    FileAssert.Exists(ability.PreviewPath, ability.name);
                    Assert.IsTrue(videos.Add(ability.PreviewPath), ability.name + ": video già usato");
                }
            }
        }

        [Test]
        public void EveryDescription_TellsDamageAndRange()
        {
            var italian = CultureInfo.GetCultureInfo("it-IT");
            foreach (AbilityData ability in _catalog.Characters.SelectMany(character => character.AllAbilities))
            {
                var numbers = new Dictionary<string, float>
                {
                    ["danni"] = ability.Damage,
                    ["danni ogni"] = ability.Lingering.TickDamage + ability.Attached.TickDamage,
                    ["danni finali"] = ability.Lingering.FinalDamage + ability.Attached.FinalDamage,
                    ["danni in aria"] = ability.Target.AirborneDamage,
                    ["gittata"] = ability.RangeMeters
                };
                foreach (KeyValuePair<string, float> number in numbers.Where(number => number.Value > 0f))
                    StringAssert.IsMatch(
                        $@"(^|\D){Regex.Escape(number.Value.ToString("0.#", italian))}(\D|$)", ability.Description, $"{ability.Id}: {number.Key}");
            }
        }

        [Test]
        public void MoveDetails_SayTheCost()
        {
            Assert.AreEqual("Zero Fatica", MoveDetails.CostOf(CombatInput.Light, _catalog.Fatigue));
            Assert.AreEqual("Zero Fatica", MoveDetails.CostOf(CombatInput.Ultimate, _catalog.Fatigue));
            Assert.AreEqual("Fatica +30", MoveDetails.CostOf(CombatInput.Dodge, _catalog.Fatigue));
            Assert.AreEqual("Fatica +12", MoveDetails.CancelCost(_catalog.Fatigue));
        }

        [Test]
        public void Training_HasOneDummyThatShootsEverySecond()
        {
            TrainingDummy shooter = _catalog.Training.Dummies.Single(dummy => dummy.SecondsBetweenShots > 0f);
            AbilityData light = shooter.Character.GetAbility(CombatInput.Light);
            Assert.AreEqual(1500f, _catalog.Training.DummyHealth);
            Assert.AreEqual(1f, shooter.SecondsBetweenShots);
            Assert.Less(light.WindupSeconds + light.RecoverySeconds, shooter.SecondsBetweenShots);
        }

        [Test]
        public void EveryStack_HasItsPiece()
        {
            foreach (StatusEffectData status in _catalog.Characters.Select(character => character.StatusEffect).Where(status => status.MaxStacks > 1))
                Assert.AreEqual(status.MaxStacks, status.VfxPrefab.GetComponent<StackedEffect>().Pieces.Count, status.name);
        }

        [Test]
        public void EveryAbility_HasAnIconAndASound()
        {
            foreach (AbilityData ability in _catalog.Characters.SelectMany(character => character.AllAbilities))
            {
                Assert.IsNotNull(ability.Icon, $"{ability.Id}: icona mancante");
                AbilitySounds sounds = _catalog.Sounds.For(ability.Id);
                Assert.IsNotNull(sounds, $"{ability.Id}: suoni mancanti");
                Assert.Greater(sounds.Gesture.Clips.Count + sounds.Launch.Clips.Count + sounds.Impact.Clips.Count, 0, ability.Id);
            }
        }

        [Test]
        public void StrongerHits_FeelStronger()
        {
            float previous = -1f;
            foreach (float damage in new[] { 1f, 35f, 70f, 110f, 300f })
            {
                HitFeel feel = _catalog.Feel.For(damage);
                Assert.Greater(feel.ShakeTaken, previous, $"{damage} danni");
                previous = feel.ShakeTaken;
            }
        }

        private static string Notation(ComboDefinition combo) =>
            string.Join("-", combo.Inputs.Select(input => input == CombatInput.Light ? "MS" : "MD"));
    }
}
