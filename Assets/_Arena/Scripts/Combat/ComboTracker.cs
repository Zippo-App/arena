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
        private readonly IReadOnlyList<ComboDefinition> _combos;
        private readonly Queue<Attack> _pending = new Queue<Attack>();
        private readonly List<CombatInput> _hits = new List<CombatInput>();
        /// <summary>The hits that choose the combo while <see cref="IsInstant"/>.</summary>
        private readonly List<CombatInput> _instantHits = new List<CombatInput>();
        private int _nextId;
        private float _secondsSinceAttack = float.PositiveInfinity;
        /// <summary>Since the last miss or pause, whether or not they make a combo.</summary>
        private int _hitsInARow;

        /// <param name="combos">The combos of the character.</param>
        public ComboTracker(ComboRuleset rules, IReadOnlyList<ComboDefinition> combos)
        {
            _rules = rules;
            _combos = combos;
        }

        public event Action Started;
        /// <summary>Every hit, with how many have landed in a row. It can also complete a combo.</summary>
        public event Action<int> Landed;
        public event Action<ComboDefinition> Completed;
        /// <summary>A running combo broke.</summary>
        public event Action Missed;

        public IReadOnlyList<CombatInput> Hits => _hits;

        /// <summary>
        /// Only for training: every hit completes a combo that E can close. It is the first one that starts with
        /// the latest hits, so MD opens MD-MD-MS and MS right after it opens MD-MS-MS.
        /// </summary>
        public bool IsInstant { get; set; }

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

        /// <summary>Forgets everything, also the attacks still flying: their results do not count any more.</summary>
        public void Reset()
        {
            _pending.Clear();
            _secondsSinceAttack = float.PositiveInfinity;
            Restart();
        }

        private void Evaluate(Attack attack)
        {
            if (attack.StartsNewChain) Restart();

            if (attack.Hit == true) AddHit(attack.Input);
            else AddMiss();
        }

        private void AddHit(CombatInput input)
        {
            if (IsInstant)
            {
                CompleteAtOnce(input);
                return;
            }

            _hits.Add(input);
            KeepStartOfACombo(_hits);

            if (_hits.Count == 1) Started?.Invoke();
            Landed?.Invoke(++_hitsInARow);
            if (_hits.Count < _rules.HitsRequired) return;

            ComboDefinition combo = _combos.First(candidate => StartsWith(candidate, _hits));
            _hits.Clear();
            Completed?.Invoke(combo);
        }

        private void CompleteAtOnce(CombatInput input)
        {
            if (_instantHits.Count == _rules.HitsRequired) _instantHits.Clear();
            _instantHits.Add(input);
            KeepStartOfACombo(_instantHits);
            ComboDefinition combo = _combos.First(candidate => StartsWith(candidate, _instantHits));

            _hits.Clear();
            _hits.Add(input);
            Started?.Invoke();
            Landed?.Invoke(++_hitsInARow);
            _hits.Clear();
            Completed?.Invoke(combo);
        }

        private void AddMiss()
        {
            bool wasRunning = _hits.Count > 0;
            Restart();
            if (wasRunning) Missed?.Invoke();
        }

        private void Restart()
        {
            _hits.Clear();
            _instantHits.Clear();
            _hitsInARow = 0;
        }

        /// <summary>Drops the oldest hits until the others begin a combo: in MD-MD-MD-MS the last three count.</summary>
        private void KeepStartOfACombo(List<CombatInput> hits)
        {
            while (!_combos.Any(combo => StartsWith(combo, hits))) hits.RemoveAt(0);
        }

        private static bool StartsWith(ComboDefinition combo, IReadOnlyCollection<CombatInput> hits) =>
            combo.Inputs.Take(hits.Count).SequenceEqual(hits);
    }
}
