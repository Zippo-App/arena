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
        private int _continued;
        private List<ComboDefinition> _completed;
        private List<bool> _missed;

        [SetUp]
        public void CreateTracker()
        {
            _tracker = new ComboTracker(AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset").Combos);
            _started = 0;
            _continued = 0;
            _completed = new List<ComboDefinition>();
            _missed = new List<bool>();
            _tracker.Started += () => _started++;
            _tracker.Completed += (combo, isFirst) => _completed.Add(combo);
            _tracker.Continued += () => _continued++;
            _tracker.Missed += _missed.Add;
        }

        [TestCase("LLL", true)]
        [TestCase("HHL", true)]
        [TestCase("HLL", true)]
        [TestCase("LLH", false)]
        [TestCase("LHH", false)]
        [TestCase("HHH", false)]
        public void ThreeHits_CompleteTheCombo(string inputs, bool cancellable)
        {
            foreach (char input in inputs) Attack(input, true);
            Assert.AreEqual(1, _started);
            CollectionAssert.AreEqual(inputs.Select(Input), _completed.Single().Inputs);
            Assert.AreEqual(cancellable, _completed.Single().SignatureCancellable);
            Assert.IsEmpty(_missed);
        }

        [TestCase("LLL", 0)]
        [TestCase("LLLL", 1)]
        [TestCase("LLLLHL", 3)]
        [TestCase("LLLLLLL", 4)]
        public void HitsAfterACombo_ContinueIt_WhateverTheyAre(string inputs, int expected)
        {
            foreach (char input in inputs) Attack(input, true);
            Assert.AreEqual(expected, _continued);
        }

        [Test]
        public void MissAfterACombo_EndsTheStreak()
        {
            foreach (char input in "LLL") Attack(input, true);
            Attack('L', false);
            Attack('L', true);
            Assert.AreEqual(0, _continued);
        }

        [Test]
        public void PauseAfterACombo_EndsTheStreak()
        {
            foreach (char input in "LLL") Attack(input, true);
            _tracker.Tick(2f);
            Attack('L', true);
            Assert.AreEqual(0, _continued);
        }

        [Test]
        public void MissedFirstHit_DoesNotStartACombo()
        {
            Attack('L', false);
            Attack('L', true);
            Attack('L', true);
            Assert.AreEqual(1, _started);
            Assert.IsEmpty(_completed);
            Assert.IsEmpty(_missed);
            Attack('L', true);
            Assert.AreEqual(1, _completed.Count);
        }

        [TestCase("LL", 'H', true)]
        [TestCase("HH", 'H', true)]
        [TestCase("LL", 'L', false)]
        [TestCase("L", 'H', false)]
        public void Miss_BreaksTheCombo_AndOnlyAHeavyFinisherIsPunished(string hits, char missed, bool heavyFinisher)
        {
            foreach (char input in hits) Attack(input, true);
            Attack(missed, false);
            CollectionAssert.AreEqual(new[] { heavyFinisher }, _missed);
            Assert.IsEmpty(_tracker.Hits);
            Assert.IsEmpty(_completed);
        }

        [Test]
        public void SequenceOutsideTheList_RestartsFromTheLastHit()
        {
            Attack('L', true);
            Attack('H', true);
            Attack('L', true);
            CollectionAssert.AreEqual(new[] { CombatInput.Light }, _tracker.Hits);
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
