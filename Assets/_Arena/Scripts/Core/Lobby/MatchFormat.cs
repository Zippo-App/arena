using System;
using System.Collections.Generic;

namespace Arena.Core
{
    /// <summary>How many rounds a match lasts and how long each one can be. Chosen by who creates the room.</summary>
    public sealed class MatchFormat
    {
        /// <summary>Value of <see cref="BestOf"/> for a match that goes on until the players leave.</summary>
        public const int Endless = 0;
        /// <summary>Value of <see cref="RoundSeconds"/> for rounds that last until somebody wins.</summary>
        public const int NoLimit = 0;
        public const int DefaultRoundSeconds = 60;
        public const int MinRoundSeconds = 10;
        public const int MaxRoundSeconds = 600;

        /// <summary>The values that <see cref="BestOf"/> can have, in the order of the menu.</summary>
        public static readonly IReadOnlyList<int> Choices = new[] { 1, 3, 5, Endless };
        /// <summary>One round without a time limit.</summary>
        public static readonly MatchFormat Single = new MatchFormat(1, NoLimit);

        public MatchFormat(int bestOf, int roundSeconds)
        {
            if (!IsValid(bestOf, roundSeconds)) throw new ArgumentException($"Formato non valido: Bo{bestOf}, {roundSeconds} secondi");
            BestOf = bestOf;
            RoundSeconds = roundSeconds;
        }

        public int BestOf { get; }
        public int RoundSeconds { get; }
        public bool HasLimit => RoundSeconds != NoLimit;
        public bool HasManyRounds => BestOf != 1;

        public static bool IsValid(int bestOf, int roundSeconds)
        {
            bool isKnown = false;
            foreach (int choice in Choices) isKnown |= choice == bestOf;
            return isKnown && (roundSeconds == NoLimit || (roundSeconds >= MinRoundSeconds && roundSeconds <= MaxRoundSeconds));
        }

        /// <summary>Whether a team with these rounds has won the match.</summary>
        public bool IsWonWith(int rounds) => BestOf != Endless && rounds > BestOf / 2;
    }

    /// <summary>The rounds won by each team.</summary>
    public sealed class MatchScore
    {
        private readonly Dictionary<int, int> _rounds = new Dictionary<int, int>();

        /// <summary>A draw, which is <see cref="MatchEnded.NoTeam"/>, counts for nobody.</summary>
        public void Add(int winningTeam)
        {
            if (winningTeam != MatchEnded.NoTeam) _rounds[winningTeam] = Of(winningTeam) + 1;
        }

        public int Of(int team) => _rounds.TryGetValue(team, out int rounds) ? rounds : 0;

        /// <summary>The most rounds won by a single team that is not this one.</summary>
        public int BestAgainst(int team)
        {
            int best = 0;
            foreach (KeyValuePair<int, int> entry in _rounds)
                if (entry.Key != team) best = Math.Max(best, entry.Value);
            return best;
        }
    }

    /// <summary>The time of a round as people read and type it.</summary>
    public static class RoundTime
    {
        public static string Describe(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

        /// <summary>Accepts minutes and seconds, such as 1:30, or only seconds. The result is brought within the limits.</summary>
        public static bool TryRead(string typed, out int seconds)
        {
            seconds = 0;
            string[] parts = (typed ?? "").Trim().Split(':');
            if (parts.Length > 2) return false;
            foreach (string part in parts)
            {
                // Longer numbers are far over the maximum, and could overflow.
                if (part.Length == 0 || part.Length > 4) return false;
                foreach (char digit in part)
                    if (digit < '0' || digit > '9') return false;
                seconds = seconds * 60 + int.Parse(part);
            }
            seconds = Clamp(seconds);
            return true;
        }

        public static int Clamp(int seconds) =>
            Math.Max(MatchFormat.MinRoundSeconds, Math.Min(MatchFormat.MaxRoundSeconds, seconds));
    }
}
