using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;

namespace Arena.Combat
{
    /// <summary>
    /// Follows light and heavy attacks. Projectiles take time to arrive, so results can come late
    /// or out of order: they are always evaluated in the order in which the attacks were made.
    /// </summary>
    public sealed class ComboTracker
    {
        private sealed class Attack
        {
            public int Id;
            public CombatInput Input;
            public bool StartsNewChain;
            public bool? Hit;
        }

        private readonly ComboRuleset _rules;
        private readonly Queue<Attack> _pending = new Queue<Attack>();
        private readonly List<CombatInput> _hits = new List<CombatInput>();
        private int _nextId;
        private float _secondsSinceAttack = float.PositiveInfinity;
        /// <summary>A combo was valid, and since then no attack has missed or come too late.</summary>
        private bool _isInStreak;

        public ComboTracker(ComboRuleset rules) => _rules = rules;

        public event Action Started;
        /// <summary>A hit that follows a valid combo without a pause. It can also complete another combo.</summary>
        public event Action Continued;
        /// <summary>True for the first combo of a streak.</summary>
        public event Action<ComboDefinition, bool> Completed;
        /// <summary>A running combo broke. True when the missed attack was its heavy finisher.</summary>
        public event Action<bool> Missed;

        public IReadOnlyList<CombatInput> Hits => _hits;

        public static bool Follows(CombatInput input) => input == CombatInput.Light || input == CombatInput.Heavy;

        /// <summary>Returns the id to use when the result of this attack is known.</summary>
        public int RegisterAttack(CombatInput input)
        {
            _pending.Enqueue(new Attack
            {
                Id = ++_nextId,
                Input = input,
                StartsNewChain = _secondsSinceAttack > _rules.MaxSecondsBetweenAttacks
            });
            _secondsSinceAttack = 0f;
            return _nextId;
        }

        public void Resolve(int attackId, bool hit)
        {
            Attack resolved = _pending.FirstOrDefault(attack => attack.Id == attackId);
            if (resolved == null) return;
            resolved.Hit = hit;

            while (_pending.Count > 0 && _pending.Peek().Hit.HasValue) Evaluate(_pending.Dequeue());
        }

        public void Tick(float deltaSeconds)
        {
            _secondsSinceAttack += deltaSeconds;
            if (_pending.Count == 0 && _secondsSinceAttack > _rules.MaxSecondsBetweenAttacks) Restart();
        }

        private void Evaluate(Attack attack)
        {
            if (attack.StartsNewChain) Restart();

            if (attack.Hit == true) AddHit(attack.Input);
            else AddMiss(attack.Input);
        }

        private void AddHit(CombatInput input)
        {
            _hits.Add(input);
            // MS-MD-MS and MD-MS-MD are not combos: the last hit starts a new one.
            if (!_rules.Combos.Any(StartsWithHits)) _hits.RemoveRange(0, _hits.Count - 1);

            if (_hits.Count == 1) Started?.Invoke();
            if (_isInStreak) Continued?.Invoke();
            if (_hits.Count < _rules.HitsRequired) return;

            ComboDefinition combo = _rules.Combos.First(StartsWithHits);
            bool isFirst = !_isInStreak;
            _isInStreak = true;
            _hits.Clear();
            Completed?.Invoke(combo, isFirst);
        }

        private void AddMiss(CombatInput input)
        {
            _isInStreak = false;
            if (_hits.Count == 0) return;

            _hits.Add(input);
            bool wasFinisher = _hits.Count == _rules.HitsRequired && _rules.Combos.Any(StartsWithHits);
            _hits.Clear();
            Missed?.Invoke(wasFinisher && input == CombatInput.Heavy);
        }

        private void Restart()
        {
            _hits.Clear();
            _isInStreak = false;
        }

        private bool StartsWithHits(ComboDefinition combo) => combo.Inputs.Take(_hits.Count).SequenceEqual(_hits);
    }
}
