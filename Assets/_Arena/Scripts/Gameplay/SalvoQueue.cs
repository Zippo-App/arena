using System;
using System.Collections.Generic;
using Arena.Combat;
using Arena.Data;

namespace Arena.Gameplay
{
    /// <summary>The shots that still have to leave after the first one of an ability.</summary>
    public sealed class SalvoQueue
    {
        private sealed class Entry
        {
            public FighterBody Body;
            public AbilityRelease Release;
            public int NextShot;
            public float SecondsLeft;
        }

        private readonly Action<FighterBody, AbilityRelease, int> _shoot;
        private readonly List<Entry> _entries = new List<Entry>();

        /// <param name="shoot">The last argument is the number of the shot. The first one is 0 and never comes from here.</param>
        public SalvoQueue(Action<FighterBody, AbilityRelease, int> shoot) => _shoot = shoot;

        /// <summary>To call when the first shot leaves.</summary>
        public void Add(FighterBody body, AbilityRelease release)
        {
            Salvo salvo = release.Ability.Salvo;
            if (salvo.Count > 1)
                _entries.Add(new Entry { Body = body, Release = release, NextShot = 1, SecondsLeft = salvo.SecondsBetween });
        }

        public void Tick(float deltaSeconds)
        {
            for (int index = _entries.Count - 1; index >= 0; index--)
            {
                Entry entry = _entries[index];
                Salvo salvo = entry.Release.Ability.Salvo;
                entry.SecondsLeft -= deltaSeconds;
                while (entry.SecondsLeft <= 0f && entry.NextShot < salvo.Count && entry.Body.Fighter.IsAlive)
                {
                    _shoot(entry.Body, entry.Release, entry.NextShot++);
                    entry.SecondsLeft += salvo.SecondsBetween;
                }
                if (entry.NextShot >= salvo.Count || !entry.Body.Fighter.IsAlive) _entries.RemoveAt(index);
            }
        }

        public void Clear() => _entries.Clear();
    }
}
