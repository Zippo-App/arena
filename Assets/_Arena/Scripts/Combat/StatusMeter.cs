using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;

namespace Arena.Combat
{
    /// <summary>The status effects on one fighter: how many stacks, for how long and what they do.</summary>
    public sealed class StatusMeter
    {
        /// <summary>Damage over time is dealt in steps, so it does not become an event per frame.</summary>
        private const float SecondsBetweenDamage = 0.5f;
        /// <summary>The last damage of a stack comes together with its end, and short frames add small errors.</summary>
        private const float Tolerance = 0.001f;

        private sealed class Entry
        {
            public StatusEffectData Data;
            public int Stacks;
            public float SecondsLeft;
            public float SecondsToDamage;
            /// <summary>Who gets the credit: the last one who added a stack.</summary>
            public string SourceId;
        }

        private readonly List<Entry> _entries = new List<Entry>();

        /// <summary>Player who caused it and damage.</summary>
        public event Action<string, float> Damaged;

        public IReadOnlyList<StatusStacks> Stacks { get; private set; } = Array.Empty<StatusStacks>();
        public float DamageTakenMultiplier => 1f + _entries.Sum(entry => entry.Data.ExtraDamagePercent * entry.Stacks) / 100f;
        public float MoveSpeedMultiplier =>
            _entries.Aggregate(1f, (speed, entry) => speed * SpeedMultiplier(entry.Data, entry.Stacks));

        public bool IsStunned => _entries.Any(entry => entry.Data.Stuns);

        public static float SpeedMultiplier(StatusEffectData status, int stacks) => status.Stuns ? 0f : 1f - status.SlowPercent * stacks / 100f;

        public void Add(StatusEffectData status, int stacks, string sourceId)
        {
            Entry entry = _entries.Find(candidate => candidate.Data == status);
            if (entry == null) _entries.Add(entry = new Entry { Data = status, SecondsToDamage = SecondsBetweenDamage });
            int before = entry.Stacks;
            entry.Stacks = Math.Min(status.MaxStacks, before + stacks);
            // Stacks that go away one at a time keep their own pace: a new one does not restart it.
            if (before == 0 || !status.LosesOneStackAtATime) entry.SecondsLeft = status.DurationSeconds;
            entry.SourceId = sourceId;
            // Some effects are renewed at every frame.
            if (entry.Stacks != before) RefreshStacks();
        }

        public void Clear()
        {
            _entries.Clear();
            RefreshStacks();
        }

        public void Tick(float deltaSeconds)
        {
            // Most of the time there are no effects, and the copy below would be garbage at every frame.
            if (_entries.Count == 0) return;
            // A copy, because the damage can end the match and change the list.
            foreach (Entry entry in _entries.ToList())
            {
                entry.SecondsToDamage -= deltaSeconds;
                if (entry.SecondsToDamage <= Tolerance)
                {
                    entry.SecondsToDamage += SecondsBetweenDamage;
                    if (entry.Data.DamagePerSecond > 0f)
                        Damaged?.Invoke(entry.SourceId, entry.Data.DamagePerSecond * entry.Stacks * SecondsBetweenDamage);
                }

                entry.SecondsLeft -= deltaSeconds;
                if (entry.SecondsLeft <= 0f) Expire(entry);
            }
        }

        private void Expire(Entry entry)
        {
            entry.Stacks = entry.Data.LosesOneStackAtATime ? entry.Stacks - 1 : 0;
            entry.SecondsLeft += entry.Data.DurationSeconds;
            if (entry.Stacks == 0) _entries.Remove(entry);
            RefreshStacks();
        }

        private void RefreshStacks() =>
            Stacks = _entries.Select(entry => new StatusStacks(entry.Data.Id, entry.Stacks)).ToList();
    }
}
