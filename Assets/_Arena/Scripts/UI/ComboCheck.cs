using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;

namespace Arena.UI
{
    public enum ComboOutcome
    {
        Running,
        /// <summary>All the hits landed.</summary>
        Valid,
        /// <summary>An attack missed.</summary>
        Missed,
        /// <summary>Too much time between two attacks.</summary>
        Expired,
        /// <summary>The hits do not make one of the combos.</summary>
        NotACombo
    }

    public enum CancelOutcome
    {
        /// <summary>The combo is not valid.</summary>
        None,
        Available,
        Used,
        Unused
    }

    /// <summary>One chain of attacks, from the first hit to its result.</summary>
    public sealed class ComboAttempt
    {
        public IReadOnlyList<CombatInput> Hits { get; internal set; } = Array.Empty<CombatInput>();
        public ComboOutcome Outcome { get; internal set; }
        public CancelOutcome Cancel { get; internal set; }
        /// <summary>Null until the combo is valid.</summary>
        public string ComboId { get; internal set; }
        /// <summary>By the last hit.</summary>
        public float FatigueRecovered { get; internal set; }
    }

    /// <summary>
    /// Writes down how each combo of a fighter goes, for the training area.
    /// It only listens to what the fighter announces, so it checks the real rules.
    /// </summary>
    public sealed class ComboCheck
    {
        private readonly GameCatalog _catalog;
        private readonly int _capacity;
        private readonly List<ComboAttempt> _attempts = new List<ComboAttempt>();
        private IFighterView _fighter;

        public ComboCheck(GameCatalog catalog, int capacity)
        {
            _catalog = catalog;
            _capacity = capacity;
        }

        /// <summary>The latest first.</summary>
        public IReadOnlyList<ComboAttempt> Attempts => _attempts;
        public ComboAttempt Latest => _attempts.Count > 0 ? _attempts[0] : null;
        private ComboAttempt Running => Latest != null && Latest.Outcome == ComboOutcome.Running ? Latest : null;

        /// <summary>Starts again with this fighter.</summary>
        public void Follow(IFighterView fighter)
        {
            _fighter = fighter;
            _attempts.Clear();
        }

        public void OnStarted(ComboStarted started)
        {
            if (!IsFollowed(started.PlayerId)) return;
            // The last hit of a sequence that is not a combo starts the next one.
            if (Running != null) Running.Outcome = ComboOutcome.NotACombo;
            _attempts.Insert(0, new ComboAttempt { Hits = _fighter.ComboHits.ToList() });
            if (_attempts.Count > _capacity) _attempts.RemoveAt(_capacity);
        }

        public void OnRecovered(FatigueRecovered recovered)
        {
            if (IsFollowed(recovered.PlayerId) && Running != null) Running.FatigueRecovered = recovered.Amount;
        }

        public void OnCompleted(ComboCompleted completed)
        {
            if (!IsFollowed(completed.PlayerId) || Running == null) return;
            _catalog.TryGetCharacter(_fighter.CharacterId, out CharacterData character);
            ComboDefinition combo = character.Combos.First(candidate => candidate.Id == completed.ComboId);
            ComboAttempt attempt = Running;
            attempt.Outcome = ComboOutcome.Valid;
            attempt.ComboId = combo.Id;
            attempt.Hits = combo.Inputs;
            attempt.Cancel = CancelOutcome.Available;
        }

        public void OnMissed(ComboMissed missed)
        {
            if (IsFollowed(missed.PlayerId) && Running != null) Running.Outcome = ComboOutcome.Missed;
        }

        public void OnCancelled(SignatureCancelUsed cancelled)
        {
            if (!IsFollowed(cancelled.PlayerId)) return;
            ComboAttempt attempt = _attempts.Find(IsCancellable);
            if (attempt != null) attempt.Cancel = CancelOutcome.Used;
        }

        /// <summary>To call every frame: some results are only the time that passes.</summary>
        public void Tick()
        {
            if (Running != null)
            {
                if (_fighter.ComboHits.Count > 0) Running.Hits = _fighter.ComboHits.ToList();
                else Running.Outcome = ComboOutcome.Expired;
            }
            if (_fighter.CancellableComboId != null) return;
            foreach (ComboAttempt attempt in _attempts)
                if (IsCancellable(attempt)) attempt.Cancel = CancelOutcome.Unused;
        }

        private bool IsFollowed(string playerId) => _fighter != null && _fighter.PlayerId == playerId;

        private static bool IsCancellable(ComboAttempt attempt) => attempt.Cancel == CancelOutcome.Available;
    }
}
