using System.Collections.Generic;
using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using NUnit.Framework;
using UnityEditor;

namespace Arena.Tests
{
    public sealed class FighterTests
    {
        private const float Frame = 1f / 60f;
        private GameCatalog _catalog;
        private CharacterData _character;
        private EventBus _events;
        private List<AbilityRelease> _releases;

        [SetUp]
        public void LoadData()
        {
            _catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            _catalog.TryGetCharacter("terra", out _character);
            _events = new EventBus();
            _releases = new List<AbilityRelease>();
        }

        [Test]
        public void Attack_ReleasesOnceAfterItsWindup()
        {
            Fighter fighter = Create();
            Assert.IsTrue(fighter.TryUse(CombatInput.Light));
            Assert.IsEmpty(_releases);
            Run(fighter, 2f);
            Assert.AreEqual(1, _releases.Count);
            Assert.AreSame(_character.GetAbility(CombatInput.Light), _releases[0].Ability);
            Assert.AreNotEqual(Fighter.NoComboAttack, _releases[0].ComboAttackId);
            Assert.IsFalse(fighter.IsBusy);
        }

        [Test]
        public void CommandPressedJustBeforeTheEnd_StartsByItself()
        {
            Fighter fighter = Create();
            AbilityData light = _character.GetAbility(CombatInput.Light);
            fighter.TryUse(CombatInput.Light);
            Run(fighter, light.WindupSeconds + light.RecoverySeconds - 0.1f);
            Assert.IsFalse(fighter.TryUse(CombatInput.Heavy));
            Run(fighter, 1f);
            Assert.AreEqual(2, _releases.Count);
            Assert.AreEqual(8f, fighter.Fatigue);
        }

        [Test]
        public void CompletedLightCombo_RecoversFatigueAndCanBeClosedWithE()
        {
            Fighter fighter = Create(fatigue: 50f);
            var cancels = new List<SignatureCancelUsed>();
            _events.Subscribe<SignatureCancelUsed>(cancels.Add);
            for (int hit = 0; hit < 3; hit++) Attack(fighter, CombatInput.Light, true);

            Assert.IsNotNull(fighter.CancellableComboId);
            string combo = fighter.CancellableComboId;
            float before = fighter.Fatigue;
            Assert.Less(before, 36f);
            Assert.IsTrue(fighter.IsBusy, "E deve saltare il recupero dell'ultimo colpo");
            Assert.IsTrue(fighter.TryUse(CombatInput.Signature));
            Assert.AreEqual(before + _catalog.Fatigue.SignatureCancelCost, fighter.Fatigue, 0.01f);
            Assert.AreEqual(combo, cancels.Single().ComboId);
            Run(fighter, 1f);
            Assert.AreSame(_character.GetSignatureCancel(combo), _releases.Last().Ability);
        }

        [Test]
        public void HitsAfterACombo_RecoverFiveEach_AlsoWhenTheyMakeAnotherCombo()
        {
            Fighter fighter = Create(fatigue: 90f);
            var recovered = new List<float>();
            _events.Subscribe<ComboContinued>(hit => recovered.Add(hit.FatigueRecovered));
            _events.Subscribe<ComboCompleted>(combo => recovered.Add(combo.FatigueRecovered));
            var drops = new List<float>();
            for (int hit = 0; hit < 7; hit++)
            {
                fighter.TryUse(CombatInput.Light);
                while (_releases.Count <= hit) fighter.Tick(Frame);
                float before = fighter.Fatigue;
                fighter.ResolveAttack(_releases.Last().ComboAttackId, true);
                drops.Add((float)System.Math.Round(before - fighter.Fatigue, 2));
                while (fighter.IsBusy) fighter.Tick(Frame);
            }

            CollectionAssert.AreEqual(new[] { 0f, 0f, 15f, 5f, 5f, 5f, 5f }, drops);
            CollectionAssert.AreEqual(new[] { 15f, 5f, 5f, 5f, 0f, 5f }, recovered);
        }

        [Test]
        public void AttackingAgain_KeepsTheTimeToCloseTheComboWithE()
        {
            Fighter fighter = Create();
            for (int hit = 0; hit < 3; hit++) Attack(fighter, CombatInput.Light, true);
            string combo = fighter.CancellableComboId;
            Attack(fighter, CombatInput.Light, true);

            Assert.AreEqual(combo, fighter.CancellableComboId);
            Assert.IsTrue(fighter.TryUse(CombatInput.Signature));
            Assert.IsNull(fighter.CancellableComboId);
        }

        [Test]
        public void HeavyFinisherCombo_CannotBeCancelled()
        {
            Fighter fighter = Create();
            Attack(fighter, CombatInput.Light, true);
            Attack(fighter, CombatInput.Light, true);
            Attack(fighter, CombatInput.Heavy, true);
            Assert.IsNull(fighter.CancellableComboId);
        }

        [Test]
        public void MissedHeavyFinisher_CostsTwentyFourInTotal()
        {
            Fighter fighter = Create();
            var missed = new List<ComboMissed>();
            _events.Subscribe<ComboMissed>(missed.Add);
            Attack(fighter, CombatInput.Light, true);
            Attack(fighter, CombatInput.Light, true);
            Attack(fighter, CombatInput.Heavy, false);
            Assert.AreEqual(24f, fighter.Fatigue, 0.01f);
            Assert.AreEqual(16f, missed.Single().FatiguePenalty);
        }

        [Test]
        public void Burnout_IsAnnouncedAtStartAndEnd_AndSlowsDown()
        {
            Fighter fighter = Create(fatigue: 95f);
            var changes = new List<bool>();
            _events.Subscribe<BurnoutChanged>(change => changes.Add(change.Active));
            fighter.TryUse(CombatInput.Heavy);
            Assert.IsTrue(fighter.IsInBurnout);
            Assert.Less(fighter.MoveSpeed, _character.MoveSpeed);
            Run(fighter, 1.5f);
            Assert.IsFalse(fighter.TryUse(CombatInput.Dodge));
            Assert.IsTrue(fighter.TryUse(CombatInput.Light));
            Run(fighter, 2f);
            CollectionAssert.AreEqual(new[] { true, false }, changes);
            Assert.AreEqual(_character.MoveSpeed, fighter.MoveSpeed);
        }

        [Test]
        public void Ultimate_NeedsFullChargeAndSpendsIt()
        {
            Fighter fighter = Create();
            Assert.IsFalse(fighter.TryUse(CombatInput.Ultimate));
            fighter.Tick(1f);
            Assert.Greater(fighter.UltimatePercent, 0f);
            fighter.OnDamageDealt(1000000f);
            Assert.AreEqual(100f, fighter.UltimatePercent);
            Assert.IsTrue(fighter.TryUse(CombatInput.Ultimate));
            Assert.AreEqual(0f, fighter.UltimatePercent);
        }

        [Test]
        public void DefeatedFighter_CannotAct()
        {
            Fighter fighter = Create();
            fighter.TakeDamage(fighter.MaxHealth + 1f);
            Assert.IsFalse(fighter.IsAlive);
            Assert.AreEqual(0f, fighter.Health);
            Assert.IsFalse(fighter.TryUse(CombatInput.Light));
        }

        [Test]
        public void TrainingFatigue_AtTheMaximumStartsBurnout_AndAnyOtherValueEndsIt()
        {
            Fighter fighter = Create();
            var changes = new List<bool>();
            _events.Subscribe<BurnoutChanged>(change => changes.Add(change.Active));

            fighter.SetFatigue(60f);
            Assert.AreEqual(60f, fighter.Fatigue);
            Assert.IsFalse(fighter.IsInBurnout);
            fighter.SetFatigue(fighter.MaxFatigue);
            Assert.IsTrue(fighter.IsInBurnout);
            fighter.SetFatigue(0f);
            Assert.IsFalse(fighter.IsInBurnout);
            Assert.AreEqual(0f, fighter.Fatigue);
            CollectionAssert.AreEqual(new[] { true, false }, changes);
        }

        [Test]
        public void TrainingBurnout_LastsAsLongAsInAMatch()
        {
            Fighter fighter = Create();
            fighter.SetFatigue(fighter.MaxFatigue);
            Run(fighter, _catalog.Fatigue.BurnoutDurationSeconds - 0.1f);
            Assert.IsTrue(fighter.IsInBurnout);
            Run(fighter, 0.2f);
            Assert.IsFalse(fighter.IsInBurnout);
        }

        [Test]
        public void TrainingCharge_MakesTheUltimateReady()
        {
            Fighter fighter = Create();
            fighter.Set(TrainingAid.UltimateReady, true);
            Assert.IsTrue(fighter.TryUse(CombatInput.Ultimate));
            Assert.AreEqual(100f, fighter.UltimatePercent);

            fighter.Set(TrainingAid.UltimateReady, false);
            Run(fighter, 3f);
            fighter.TryUse(CombatInput.Ultimate);
            Assert.Less(fighter.UltimatePercent, 100f);
        }

        [Test]
        public void TrainingWithoutFatigue_NothingCosts()
        {
            Fighter fighter = Create();
            fighter.Set(TrainingAid.FreeMoves, true);
            foreach (CombatInput input in new[] { CombatInput.Dodge, CombatInput.Dodge, CombatInput.Heavy, CombatInput.Signature, CombatInput.Utility })
            {
                Assert.IsTrue(fighter.TryUse(input));
                Run(fighter, 2f);
            }
            Assert.AreEqual(0f, fighter.Fatigue);
            Assert.AreEqual(0f, fighter.DodgeSurchargeLeft);
        }

        [Test]
        public void TrainingCombo_OneHitOpensEachVariantOfE()
        {
            Fighter fighter = Create();
            fighter.Set(TrainingAid.InstantCombo, true);

            Attack(fighter, CombatInput.Light, true);
            Assert.AreEqual("combo.ms_ms_ms", fighter.CancellableComboId);
            Attack(fighter, CombatInput.Heavy, true);
            Assert.AreEqual("combo.md_md_ms", fighter.CancellableComboId);
            Attack(fighter, CombatInput.Light, true);
            Assert.AreEqual("combo.md_ms_ms", fighter.CancellableComboId);

            Assert.IsTrue(fighter.TryUse(CombatInput.Signature));
            Assert.IsNull(fighter.CancellableComboId);
        }

        [Test]
        public void TrainingPlayer_IsNeverEliminated()
        {
            Fighter fighter = Create();
            fighter.Survive();
            fighter.TakeDamage(fighter.MaxHealth * 2f);
            Assert.IsTrue(fighter.IsAlive);
            fighter.Restore();
            Assert.AreEqual(fighter.MaxHealth, fighter.Health);
        }

        [Test]
        public void RestoredFighter_IsAliveAndWithoutStatusEffects()
        {
            Fighter fighter = Create();
            fighter.AddStatus(_character.StatusEffect, 2, "b");
            fighter.TakeDamage(fighter.MaxHealth * 2f);
            Assert.IsFalse(fighter.IsAlive);

            fighter.Restore();
            Assert.IsTrue(fighter.IsAlive);
            Assert.AreEqual(fighter.MaxHealth, fighter.Health);
            Assert.IsEmpty(fighter.Statuses);
        }

        [Test]
        public void NewRound_BringsEverythingBackToTheStart()
        {
            Fighter fighter = Create(fatigue: 20f);
            fighter.OnDamageDealt(100000f);
            fighter.SetFatigue(fighter.MaxFatigue);
            fighter.AddStatus(_character.StatusEffect, 2, "b");
            fighter.TryUse(CombatInput.Light);
            fighter.TakeDamage(fighter.MaxHealth * 2f);

            fighter.BeginRound();
            Assert.AreEqual(fighter.MaxHealth, fighter.Health);
            Assert.AreEqual(20f, fighter.Fatigue);
            Assert.AreEqual(0f, fighter.UltimatePercent);
            Assert.IsFalse(fighter.IsInBurnout);
            Assert.IsFalse(fighter.IsBusy);
            Assert.IsEmpty(fighter.Statuses);
        }

        [Test]
        public void AttackOfTheLastRound_DoesNotCountInTheNewOne()
        {
            Fighter fighter = Create();
            Attack(fighter, CombatInput.Light, true);
            fighter.TryUse(CombatInput.Light);
            Run(fighter, 1f);
            int flying = _releases.Last().ComboAttackId;

            fighter.BeginRound();
            fighter.ResolveAttack(flying, true);
            Assert.IsEmpty(fighter.ComboHits);
        }

        private Fighter Create(float fatigue = 0f)
        {
            var player = new MatchPlayer("a", "A", "terra", 0, 0, fatigue, 0f);
            var fighter = new Fighter(player, true, _character, _catalog.Fatigue, _catalog.Combos, _catalog.Ultimate, _events);
            fighter.Released += _releases.Add;
            return fighter;
        }

        /// <summary>Waits until the fighter is free, attacks and resolves the attack as soon as it leaves.</summary>
        private void Attack(Fighter fighter, CombatInput input, bool hit)
        {
            for (int frame = 0; fighter.IsBusy && frame < 600; frame++) fighter.Tick(Frame);
            Assert.IsTrue(fighter.TryUse(input));
            int count = _releases.Count;
            for (int frame = 0; _releases.Count == count && frame < 600; frame++) fighter.Tick(Frame);
            fighter.ResolveAttack(_releases.Last().ComboAttackId, hit);
        }

        private static void Run(Fighter fighter, float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Frame) fighter.Tick(Frame);
        }
    }
}
