using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using NUnit.Framework;
using UnityEditor;

namespace Arena.Tests
{
    public sealed class GuestFighterTests
    {
        private const float Frame = 1f / 60f;
        private GuestFighter _fighter;
        private List<CombatInput> _used;
        private List<AbilityRelease> _releases;

        [SetUp]
        public void CreateFighter()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            catalog.TryGetCharacter("fuoco", out CharacterData character);
            _fighter = new GuestFighter(new MatchPlayer("a", "A", "fuoco", 0, 0, 0f, 0f), true, character, catalog);
            _used = new List<CombatInput>();
            _releases = new List<AbilityRelease>();
            _fighter.Used += _used.Add;
            _fighter.Released += _releases.Add;
        }

        [Test]
        public void Move_StartsAtOnceAndIsReportedOnce()
        {
            Assert.IsTrue(_fighter.TryUse(CombatInput.Light));
            Run(1f);
            CollectionAssert.AreEqual(new[] { CombatInput.Light }, _used);
            Assert.AreEqual(1, _releases.Count);
        }

        [Test]
        public void Burnout_LimitsTheCommands()
        {
            Apply(burnout: true);
            Assert.IsFalse(_fighter.TryUse(CombatInput.Dodge));
            Assert.IsTrue(_fighter.TryUse(CombatInput.Light));
        }

        [Test]
        public void ComboClosedWithE_IsNotOfferedAgainByOldValues()
        {
            Apply(comboId: "combo.ms_ms_ms");
            string combo = _fighter.CancellableComboId;
            Assert.IsNotNull(combo);
            Assert.IsTrue(_fighter.TryUse(CombatInput.Signature));

            Apply(comboId: combo);
            Assert.IsNull(_fighter.CancellableComboId);
            Apply();
            Apply(comboId: combo);
            Assert.IsNotNull(_fighter.CancellableComboId);
        }

        [Test]
        public void UltimateRefusedByTheHost_ComesBack()
        {
            Apply(ultimate: 100f);
            Assert.IsTrue(_fighter.TryUse(CombatInput.Ultimate));
            Assert.AreEqual(0f, _fighter.UltimatePercent);
            Run(1.5f);
            Apply(ultimate: 100f);
            Assert.AreEqual(100f, _fighter.UltimatePercent);
        }

        [Test]
        public void DefeatedFighter_IsNotRevivedByLateValues()
        {
            _fighter.Defeat();
            Apply();
            Assert.IsFalse(_fighter.IsAlive);
            Assert.AreEqual(0f, _fighter.Health);
            Assert.IsFalse(_fighter.TryUse(CombatInput.Light));
        }

        [Test]
        public void DefeatedFighter_ComesBackInTheNewRound()
        {
            Apply(ultimate: 100f, burnout: true);
            _fighter.Defeat();
            _fighter.BeginRound();
            Assert.IsTrue(_fighter.IsAlive);
            Assert.AreEqual(_fighter.MaxHealth, _fighter.Health);
            Assert.AreEqual(0f, _fighter.UltimatePercent);
            Assert.IsFalse(_fighter.IsInBurnout);
        }

        private void Apply(float ultimate = 0f, bool burnout = false, string comboId = null) =>
            _fighter.Apply(new FighterState(500f, 10f, 0f, ultimate, burnout, Array.Empty<CombatInput>(), comboId, Array.Empty<StatusStacks>()));

        private void Run(float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Frame) _fighter.Tick(Frame);
        }
    }
}
