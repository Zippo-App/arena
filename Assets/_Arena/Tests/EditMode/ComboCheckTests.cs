using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using Arena.UI;
using NUnit.Framework;
using UnityEditor;

namespace Arena.Tests
{
    /// <summary>Combo Check listens to a real fighter, so these tests also cover what the fighter announces.</summary>
    public sealed class ComboCheckTests
    {
        private const float Frame = 1f / 60f;
        private Fighter _fighter;
        private ComboCheck _check;
        private AbilityRelease _lastRelease;
        private int _releases;

        [SetUp]
        public void StartTraining()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            catalog.TryGetCharacter("terra", out CharacterData character);
            var events = new EventBus();
            var player = new MatchPlayer("a", "A", "terra", 0, 0, 0f, 0f);
            _fighter = new Fighter(player, true, character, catalog.Fatigue, catalog.Combos, catalog.Ultimate, events);
            _fighter.Released += release =>
            {
                _lastRelease = release;
                _releases++;
            };

            _check = new ComboCheck(catalog.Combos, 3);
            _check.Follow(_fighter);
            events.Subscribe<ComboStarted>(_check.OnStarted);
            events.Subscribe<ComboContinued>(_check.OnContinued);
            events.Subscribe<ComboCompleted>(_check.OnCompleted);
            events.Subscribe<ComboMissed>(_check.OnMissed);
            events.Subscribe<SignatureCancelUsed>(_check.OnCancelled);
        }

        [Test]
        public void HitAfterACombo_ShowsItsOwnRecovery()
        {
            for (int hit = 0; hit < 3; hit++) Attack(CombatInput.Light, true);
            Assert.AreEqual(15f, _check.Latest.FatigueRecovered);

            Attack(CombatInput.Light, true);
            Assert.AreEqual(ComboOutcome.Running, _check.Latest.Outcome);
            Assert.AreEqual(5f, _check.Latest.FatigueRecovered);
        }

        [Test]
        public void FirstHit_StartsTheCheck()
        {
            Assert.IsNull(_check.Latest);
            Attack(CombatInput.Light, true);
            Assert.AreEqual(ComboOutcome.Running, _check.Latest.Outcome);
            CollectionAssert.AreEqual(new[] { CombatInput.Light }, _check.Latest.Hits);
        }

        [Test]
        public void FirstAttackThatMisses_StartsNothing()
        {
            Attack(CombatInput.Light, false);
            Assert.IsNull(_check.Latest);
        }

        [Test]
        public void ThreeHits_AreValidAndWaitForE()
        {
            LandLightCombo();
            Assert.AreEqual(ComboOutcome.Valid, _check.Latest.Outcome);
            Assert.AreEqual(3, _check.Latest.Hits.Count);
            Assert.AreEqual(CancelOutcome.Available, _check.Latest.Cancel);
        }

        [Test]
        public void CancelWithE_IsRecorded()
        {
            LandLightCombo();
            Assert.IsTrue(_fighter.TryUse(CombatInput.Signature));
            Run(1f);
            Assert.AreEqual(CancelOutcome.Used, _check.Latest.Cancel);
        }

        [Test]
        public void ETooLate_IsRecordedAsUnused()
        {
            LandLightCombo();
            Run(1.2f);
            Assert.AreEqual(CancelOutcome.Unused, _check.Latest.Cancel);
        }

        [Test]
        public void HeavyFinisher_IsValidButHasNoCancel()
        {
            Attack(CombatInput.Light, true);
            Attack(CombatInput.Light, true);
            Attack(CombatInput.Heavy, true);
            Assert.AreEqual(ComboOutcome.Valid, _check.Latest.Outcome);
            Assert.AreEqual(CancelOutcome.None, _check.Latest.Cancel);
        }

        [Test]
        public void MissedHeavyFinisher_ShowsThePenalty()
        {
            Attack(CombatInput.Light, true);
            Attack(CombatInput.Light, true);
            Attack(CombatInput.Heavy, false);
            Assert.AreEqual(ComboOutcome.Missed, _check.Latest.Outcome);
            Assert.AreEqual(2, _check.Latest.Hits.Count);
            Assert.AreEqual(16f, _check.Latest.FatiguePenalty);
        }

        [Test]
        public void MissedSecondHit_BreaksTheComboWithoutPenalty()
        {
            Attack(CombatInput.Light, true);
            Attack(CombatInput.Light, false);
            Assert.AreEqual(ComboOutcome.Missed, _check.Latest.Outcome);
            Assert.AreEqual(1, _check.Latest.Hits.Count);
            Assert.AreEqual(0f, _check.Latest.FatiguePenalty);
        }

        [Test]
        public void TooMuchTime_EndsTheAttempt()
        {
            Attack(CombatInput.Light, true);
            Run(3f);
            Assert.AreEqual(ComboOutcome.Expired, _check.Latest.Outcome);
        }

        [Test]
        public void SequenceThatIsNotACombo_StartsAnotherAttempt()
        {
            Attack(CombatInput.Light, true);
            Attack(CombatInput.Heavy, true);
            Attack(CombatInput.Light, true);
            Assert.AreEqual(ComboOutcome.Running, _check.Latest.Outcome);
            Assert.AreEqual(ComboOutcome.NotACombo, _check.Attempts[1].Outcome);
        }

        [Test]
        public void InstantCombo_IsValidAtTheFirstHit()
        {
            _fighter.Set(TrainingAid.InstantCombo, true);
            Attack(CombatInput.Light, true);
            Assert.AreEqual(ComboOutcome.Valid, _check.Latest.Outcome);
            Assert.AreEqual(CancelOutcome.Available, _check.Latest.Cancel);
        }

        [Test]
        public void OnlyTheLatestAttemptsAreKept()
        {
            for (int combo = 0; combo < 5; combo++) LandLightCombo();
            Assert.AreEqual(3, _check.Attempts.Count);
            Assert.IsTrue(_check.Attempts.All(attempt => attempt.Outcome == ComboOutcome.Valid));
        }

        private void LandLightCombo()
        {
            for (int hit = 0; hit < 3; hit++) Attack(CombatInput.Light, true);
        }

        private void Attack(CombatInput input, bool hit)
        {
            for (int frame = 0; _fighter.IsBusy && frame < 600; frame++) Step();
            Assert.IsTrue(_fighter.TryUse(input));
            int count = _releases;
            for (int frame = 0; _releases == count && frame < 600; frame++) Step();
            _fighter.ResolveAttack(_lastRelease.ComboAttackId, hit);
            _check.Tick();
        }

        private void Run(float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Frame) Step();
        }

        private void Step()
        {
            _fighter.Tick(Frame);
            _check.Tick();
        }
    }
}
