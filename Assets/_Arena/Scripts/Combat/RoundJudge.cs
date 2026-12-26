using System.Collections.Generic;
using Arena.Core;

namespace Arena.Combat
{
    /// <summary>Who wins a round when its time is over.</summary>
    public static class RoundJudge
    {
        private const float Tolerance = 0.0001f;

        /// <summary>
        /// The team with the largest part of its Health left, because characters do not have the same maximum.
        /// Who was eliminated counts as empty. <see cref="MatchEnded.NoTeam"/> when the best teams are equal.
        /// </summary>
        public static int WinnerOnTime(IEnumerable<IFighterView> fighters)
        {
            var health = new Dictionary<int, float>();
            var maximum = new Dictionary<int, float>();
            foreach (IFighterView fighter in fighters)
            {
                health.TryGetValue(fighter.Team, out float left);
                maximum.TryGetValue(fighter.Team, out float whole);
                health[fighter.Team] = left + fighter.Health;
                maximum[fighter.Team] = whole + fighter.MaxHealth;
            }

            int winner = MatchEnded.NoTeam;
            float best = float.NegativeInfinity;
            foreach (KeyValuePair<int, float> entry in health)
            {
                float part = entry.Value / maximum[entry.Key];
                if (part > best + Tolerance)
                {
                    winner = entry.Key;
                    best = part;
                }
                else if (part >= best - Tolerance) winner = MatchEnded.NoTeam;
            }
            return winner;
        }
    }
}
