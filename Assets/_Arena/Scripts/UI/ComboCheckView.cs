using System.Collections.Generic;
using Arena.Core;
using Arena.Data;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>Shows the current combo hit by hit, and the ones before it.</summary>
    public sealed class ComboCheckView
    {
        private readonly GameCatalog _catalog;
        private readonly ComboCheck _check;
        private readonly List<Label> _hits = new List<Label>();
        private readonly Label _result;
        private readonly Label _cancel;
        private readonly List<Label> _pastResults = new List<Label>();
        private IFighterView _fighter;

        public ComboCheckView(VisualElement root, GameCatalog catalog, ComboCheck check)
        {
            _catalog = catalog;
            _check = check;
            VisualElement hits = root.Q<VisualElement>("combo-check-hits");
            _result = root.Q<Label>("combo-check-result");
            _cancel = root.Q<Label>("combo-check-cancel");
            VisualElement history = root.Q<VisualElement>("combo-check-history");

            for (int hit = 0; hit < catalog.Combos.HitsRequired; hit++) _hits.Add(AddLabel(hits, "combo-check-hit"));
            for (int past = 1; past < catalog.Training.ComboHistory; past++) _pastResults.Add(AddLabel(history, "combo-check-past"));
        }

        public void Follow(IFighterView fighter)
        {
            _fighter = fighter;
            _check.Follow(fighter);
        }

        public void Refresh()
        {
            _check.Tick();
            ComboAttempt latest = _check.Latest;
            for (int index = 0; index < _hits.Count; index++) RefreshHit(index, latest);
            _result.text = latest == null ? "Colpisci un manichino per iniziare" : DescribeResult(latest);
            _cancel.text = latest == null ? "" : DescribeCancel(latest);

            for (int index = 0; index < _pastResults.Count; index++)
                _pastResults[index].text = index + 1 < _check.Attempts.Count ? DescribePast(_check.Attempts[index + 1]) : "";
        }

        private void RefreshHit(int index, ComboAttempt attempt)
        {
            int landed = attempt?.Hits.Count ?? 0;
            bool isMiss = index == landed && attempt != null && attempt.Outcome == ComboOutcome.Missed;
            Label hit = _hits[index];
            hit.text = index < landed ? InputNames.Of(attempt.Hits[index]) : isMiss ? "vuoto" : $"{index + 1}°";
            hit.EnableInClassList("landed", index < landed);
            hit.EnableInClassList("missed", isMiss);
        }

        private string DescribeResult(ComboAttempt attempt)
        {
            int landed = attempt.Hits.Count;
            string recovered = attempt.FatigueRecovered > 0f ? $": Fatica -{attempt.FatigueRecovered:0}" : "";
            switch (attempt.Outcome)
            {
                case ComboOutcome.Valid:
                    return $"Valida, {landed} su {_hits.Count}{recovered}";
                case ComboOutcome.Missed when attempt.FatiguePenalty > 0f:
                    return $"Finale a vuoto: Fatica +{attempt.FatiguePenalty:0}";
                case ComboOutcome.Missed:
                    return $"Interrotta: {landed + 1}° colpo a vuoto";
                case ComboOutcome.Expired:
                    return "Interrotta: troppo tempo tra i colpi";
                case ComboOutcome.NotACombo:
                    return "Sequenza che non è una combo";
                default:
                    return (landed == 1 ? "Avviata al 1° colpo" : $"In corso, {landed} su {_hits.Count}") + recovered;
            }
        }

        private string DescribeCancel(ComboAttempt attempt)
        {
            if (attempt.Outcome != ComboOutcome.Valid) return "";
            switch (attempt.Cancel)
            {
                case CancelOutcome.Available: return $"Premi E ora: {CancelName(attempt)}";
                case CancelOutcome.Used: return $"Chiusa con E: {CancelName(attempt)}";
                case CancelOutcome.Unused: return "E non usata in tempo";
                default: return "Il finale MD non si chiude con E";
            }
        }

        private string DescribePast(ComboAttempt attempt)
        {
            string result = attempt.Outcome == ComboOutcome.Valid
                ? attempt.Cancel == CancelOutcome.Used ? $"valida, E: {CancelName(attempt)}" : "valida"
                : attempt.FatiguePenalty > 0f ? $"finale a vuoto, +{attempt.FatiguePenalty:0}"
                : "interrotta";
            return $"{InputNames.Of(attempt.Hits)}  {result}";
        }

        private string CancelName(ComboAttempt attempt)
        {
            _catalog.TryGetCharacter(_fighter.CharacterId, out CharacterData character);
            return character.GetSignatureCancel(attempt.ComboId).DisplayName;
        }

        private static Label AddLabel(VisualElement parent, string className)
        {
            var label = new Label();
            label.AddToClassList(className);
            parent.Add(label);
            return label;
        }
    }
}
