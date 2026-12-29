using System.Collections.Generic;
using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using NUnit.Framework;
using UnityEditor;

namespace Arena.Tests
{
    public sealed class ComboTrackerTests
    {
        private ComboTracker _tracker;
        private int _started;
        private List<int> _landed;
        private List<ComboDefinition> _completed;
        private int _missed;

        [SetUp]
        public void CreateTracker()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            catalog.TryGetCharacter("terra", out CharacterData character);
            _tracker = new ComboTracker(catalog.Combos, character.Combos);
            _started = 0;
            _landed = new List<int>();
            _completed = new List<ComboDefinition>();
            _missed = 0;
            _tracker.Started += () => _started++;
            _tracker.Completed += _completed.Add;
            _tracker.Landed += _landed.Add;
            _tracker.Missed += () => _missed++;
        }

        [TestCase("LLL")]
        [TestCase("HHL")]
        [TestCase("HLL")]
        public void ThreeHits_CompleteTheCombo(string inputs)
        {
            foreach (char input in inputs) Attack(input, true);
            Assert.AreEqual(1, _started);
            CollectionAssert.AreEqual(inputs.Select(Input), _completed.Single().Inputs);
            Assert.AreEqual(0, _missed);
        }

        [TestCase("LLH", "H")]
        [TestCase("LHH", "HH")]
        [TestCase("HHH", "HH")]
        [TestCase("LHL", "HL")]
        public void OtherSequences_AreNotCombos_AndKeepWhatCanStillBecomeOne(string inputs, string kept)
        {
            foreach (char input in inputs) Attack(input, true);
            Assert.IsEmpty(_completed);
            Assert.AreEqual(0, _missed);
            CollectionAssert.AreEqual(kept.Select(Input), _tracker.Hits);
        }

        [TestCase("HHHL", "HHL")]
        [TestCase("LHHL", "HHL")]
        [TestCase("LHLL", "HLL")]
        public void LastThreeHits_CompleteTheCombo_WhateverCameBefore(string inputs, string combo)
        {
            foreach (char input in inputs) Attack(input, true);
            CollectionAssert.AreEqual(combo.Select(Input), _completed.Single().Inputs);
        }

        [TestCase("LLLL")]
        [TestCase("HHHH")]
        [TestCase("LHLHL")]
        public void EveryHit_CountsInARow_WithOrWithoutACombo(string inputs)
        {
            foreach (char input in inputs) Attack(input, true);
            CollectionAssert.AreEqual(Enumerable.Range(1, inputs.Length), _landed);
        }

        [Test]
        public void Miss_StartsTheCountAgain()
        {
            foreach (char input in "LLL") Attack(input, true);
            Attack('L', false);
            Attack('L', true);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 1 }, _landed);
        }

        [Test]
        public void Pause_StartsTheCountAgain()
        {
            foreach (char input in "LLL") Attack(input, true);
            _tracker.Tick(2f);
            Attack('L', true);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 1 }, _landed);
        }

        [Test]
        public void MissedFirstHit_DoesNotStartACombo()
        {
            Attack('L', false);
            Attack('L', true);
            Attack('L', true);
            Assert.AreEqual(1, _started);
            Assert.IsEmpty(_completed);
            Assert.AreEqual(0, _missed);
            Attack('L', true);
            Assert.AreEqual(1, _completed.Count);
        }

        [TestCase("LL", 'H')]
        [TestCase("HH", 'H')]
        [TestCase("LL", 'L')]
        [TestCase("L", 'H')]
        public void Miss_BreaksTheCombo(string hits, char missed)
        {
            foreach (char input in hits) Attack(input, true);
            Attack(missed, false);
            Assert.AreEqual(1, _missed);
            Assert.IsEmpty(_tracker.Hits);
            Assert.IsEmpty(_completed);
        }

        [Test]
        public void LateResults_AreEvaluatedInAttackOrder()
        {
            int first = _tracker.RegisterAttack(CombatInput.Heavy);
            int second = _tracker.RegisterAttack(CombatInput.Light);
            int third = _tracker.RegisterAttack(CombatInput.Light);
            _tracker.Resolve(third, true);
            _tracker.Resolve(second, true);
            Assert.AreEqual(0, _started);
            _tracker.Resolve(first, true);
            Assert.AreEqual(1, _completed.Count);
        }

        [Test]
        public void ResolvingTwice_CountsOnce()
        {
            int attack = _tracker.RegisterAttack(CombatInput.Light);
            _tracker.Resolve(attack, true);
            _tracker.Resolve(attack, true);
            Assert.AreEqual(1, _tracker.Hits.Count);
        }

        [Test]
        public void LongPause_StartsANewChain()
        {
            Attack('L', true);
            Attack('L', true);
            _tracker.Tick(1.6f);
            Attack('L', true);
            Assert.AreEqual(1, _tracker.Hits.Count);
            Assert.IsEmpty(_completed);
        }

        private void Attack(char input, bool hit) => _tracker.Resolve(_tracker.RegisterAttack(Input(input)), hit);

        private static CombatInput Input(char input) => input == 'L' ? CombatInput.Light : CombatInput.Heavy;
    }
}
