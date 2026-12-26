using System;
using System.Collections.Generic;

namespace Arena.Core
{
    /// <summary>A player's state at the moment the match starts.</summary>
    public sealed class MatchPlayer
    {
        public MatchPlayer(string playerId, string displayName, string characterId, int team, int spawnIndex, float fatigue, float ultimatePercent)
        {
            PlayerId = playerId;
            DisplayName = displayName;
            CharacterId = characterId;
            Team = team;
            SpawnIndex = spawnIndex;
            Fatigue = fatigue;
            UltimatePercent = ultimatePercent;
        }

        public string PlayerId { get; }
        public string DisplayName { get; }
        public string CharacterId { get; }
        public int Team { get; }
        public int SpawnIndex { get; }
        public float Fatigue { get; }
        public float UltimatePercent { get; }
    }

    /// <summary>Published once per match, after every player has passed the loading barrier.</summary>
    public readonly struct MatchStarted : IGameEvent
    {
        public MatchStarted(IReadOnlyList<IFighterView> fighters, IFighterPlaces places, ITrainingControls training)
        {
            Places = places;
            Fighters = fighters;
            Training = training;
        }

        /// <summary>Live views: their values change during the match.</summary>
        public IReadOnlyList<IFighterView> Fighters { get; }
        public IFighterPlaces Places { get; }
        /// <summary>Null in normal matches.</summary>
        public ITrainingControls Training { get; }
    }

    public static class SpawnLayout
    {
        /// <summary>
        /// Assigns one spawn point per player. Points are expected in order around the arena:
        /// each team gets neighbouring points and teams are spread as far apart as possible.
        /// </summary>
        public static int[] Assign(IReadOnlyList<int> playerTeams, int spawnPointCount)
        {
            if (spawnPointCount < playerTeams.Count)
                throw new ArgumentException($"{playerTeams.Count} giocatori ma solo {spawnPointCount} punti di spawn");

            var teams = new List<int>();
            foreach (int team in playerTeams)
                if (!teams.Contains(team)) teams.Add(team);
            teams.Sort();

            var result = new int[playerTeams.Count];
            var used = new HashSet<int>();
            foreach (int team in teams)
            {
                int point = teams.IndexOf(team) * spawnPointCount / teams.Count;
                for (int player = 0; player < playerTeams.Count; player++)
                {
                    if (playerTeams[player] != team) continue;
                    while (!used.Add(point % spawnPointCount)) point++;
                    result[player] = point % spawnPointCount;
                }
            }
            return result;
        }
    }
}
