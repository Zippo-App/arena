using System;
using System.Linq;
using Arena.Core;
using NUnit.Framework;

namespace Arena.Tests
{
    public sealed class SpawnLayoutTests
    {
        [Test]
        public void Duel_UsesOppositePoints() =>
            CollectionAssert.AreEqual(new[] { 0, 3 }, SpawnLayout.Assign(new[] { 0, 1 }, 6));

        [Test]
        public void Teams_StayTogetherOnOppositeSides() =>
            CollectionAssert.AreEqual(new[] { 0, 3, 1, 4, 2, 5 }, SpawnLayout.Assign(new[] { 0, 1, 0, 1, 0, 1 }, 6));

        [Test]
        public void FreeForAll_SpreadsPlayersEvenly() =>
            CollectionAssert.AreEqual(new[] { 0, 2, 4 }, SpawnLayout.Assign(new[] { 0, 1, 2 }, 6));

        [TestCase(new[] { 0, 0, 0, 1 })]
        [TestCase(new[] { 0, 1, 2, 3, 4 })]
        [TestCase(new[] { 0, 0, 0, 0, 1, 1 })]
        public void EveryPlayer_GetsADifferentPoint(int[] teams) =>
            Assert.AreEqual(teams.Length, SpawnLayout.Assign(teams, 6).Distinct().Count());

        [Test]
        public void TooFewPoints_IsAnError() =>
            Assert.Throws<ArgumentException>(() => SpawnLayout.Assign(new[] { 0, 1, 2 }, 2));
    }
}
