using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Combat;
using Arena.Core;
using NUnit.Framework;

namespace Arena.Tests
{
    public sealed class MatchFormatTests
    {
        private sealed class Health : IFighterView
        {
            private readonly float _health;

            public Health(int team, float health, float maxHealth)
            {
                Team = team;
                _health = health;
                MaxHealth = maxHealth;
            }

            public string PlayerId => "";
            public string DisplayName => "";
            public string CharacterId => "";
            public int Team { get; }
            public bool IsLocal => false;
            public bool IsAlive => _health > 0f;
            float IFighterView.Health => _health;
            public float MaxHealth { get; }
            public float Fatigue => 0f;
            public float MaxFatigue => 100f;
            public bool IsInBurnout => false;
            public float UltimatePercent => 0f;
            public float DodgeSurchargeLeft => 0f;
            public IReadOnlyList<CombatInput> ComboHits => Array.Empty<CombatInput>();
            public string CancellableComboId => null;
            public IReadOnlyList<StatusStacks> Statuses => Array.Empty<StatusStacks>();
        }

        [TestCase(1, 1)]
        [TestCase(3, 2)]
        [TestCase(5, 3)]
        public void Match_IsWonWithMoreThanHalfOfTheRounds(int bestOf, int needed)
        {
            var format = new MatchFormat(bestOf, MatchFormat.NoLimit);
            Assert.IsFalse(format.IsWonWith(needed - 1));
            Assert.IsTrue(format.IsWonWith(needed));
        }

        [Test]
        public void EndlessMatch_IsNeverWon() =>
            Assert.IsFalse(new MatchFormat(MatchFormat.Endless, MatchFormat.NoLimit).IsWonWith(1000));

        [TestCase(2, 60)]
        [TestCase(3, 5)]
        [TestCase(3, 601)]
        [TestCase(3, -1)]
        public void WrongFormat_IsRefused(int bestOf, int seconds)
        {
            Assert.IsFalse(MatchFormat.IsValid(bestOf, seconds));
            Assert.Throws<ArgumentException>(() => new MatchFormat(bestOf, seconds));
        }

        [TestCase("1:30", 90)]
        [TestCase("90", 90)]
        [TestCase(" 2:05 ", 125)]
        [TestCase("0:03", MatchFormat.MinRoundSeconds)]
        [TestCase("9999", MatchFormat.MaxRoundSeconds)]
        public void TypedTime_IsReadWithinTheLimits(string typed, int expected)
        {
            Assert.IsTrue(RoundTime.TryRead(typed, out int seconds));
            Assert.AreEqual(expected, seconds);
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("abc")]
        [TestCase("1:")]
        [TestCase("1:2:3")]
        [TestCase("-60")]
        public void TypedText_ThatIsNotATimeIsRefused(string typed) => Assert.IsFalse(RoundTime.TryRead(typed, out _));

        [Test]
        public void Time_IsWrittenAsItIsTyped() =>
            CollectionAssert.AreEqual(new[] { "0:10", "1:00", "10:00" }, new[] { 10, 60, 600 }.Select(RoundTime.Describe));

        [Test]
        public void Score_IgnoresDraws()
        {
            var score = new MatchScore();
            foreach (int winner in new[] { 0, MatchEnded.NoTeam, 2, 2, 1 }) score.Add(winner);
            Assert.AreEqual(1, score.Of(0));
            Assert.AreEqual(2, score.BestAgainst(0));
            Assert.AreEqual(1, score.BestAgainst(2));
        }

        [Test]
        public void WhenTimeIsOver_TheLargestPartOfHealthWins()
        {
            // 400 of 500 is more than 450 of 900.
            Assert.AreEqual(1, RoundJudge.WinnerOnTime(new[] { new Health(0, 450f, 900f), new Health(1, 400f, 500f) }));
            // Who was eliminated weighs on the team.
            Assert.AreEqual(1, RoundJudge.WinnerOnTime(new[]
            {
                new Health(0, 500f, 500f), new Health(0, 0f, 500f), new Health(1, 300f, 500f), new Health(1, 300f, 500f)
            }));
        }

        [Test]
        public void WhenTimeIsOver_EqualTeamsDraw()
        {
            Assert.AreEqual(MatchEnded.NoTeam, RoundJudge.WinnerOnTime(new[] { new Health(0, 500f, 500f), new Health(1, 900f, 900f) }));
            Assert.AreEqual(2, RoundJudge.WinnerOnTime(new[] { new Health(0, 50f, 100f), new Health(1, 50f, 100f), new Health(2, 60f, 100f) }));
        }
    }
}
