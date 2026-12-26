using System.Collections.Generic;
using Arena.Core;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>The right side of the mode window: how many rounds, and how long each one can last.</summary>
    public sealed class MatchFormatPanel
    {
        private const string SelectedClass = "selected";
        private const int StepSeconds = 10;

        private readonly Dictionary<int, Button> _formats = new Dictionary<int, Button>();
        private readonly Button _limitButton;
        private readonly VisualElement _timeRow;
        private readonly TextField _timeField;
        private int _bestOf = MatchFormat.Single.BestOf;
        private int _seconds = MatchFormat.DefaultRoundSeconds;
        private bool _hasLimit;

        public MatchFormatPanel(VisualElement root)
        {
            VisualElement list = root.Q<VisualElement>("format-list");
            foreach (int bestOf in MatchFormat.Choices)
            {
                var button = new Button(() => Choose(bestOf)) { text = NameOf(bestOf) };
                button.AddToClassList("secondary-button");
                button.AddToClassList("format-button");
                list.Add(button);
                _formats.Add(bestOf, button);
            }

            _limitButton = root.Q<Button>("time-button");
            _limitButton.clicked += () =>
            {
                _hasLimit = !_hasLimit;
                Refresh();
            };
            _timeRow = root.Q<VisualElement>("time-row");
            _timeField = root.Q<TextField>("time-field");
            // The value changes with Enter or when the field is left, not at every key.
            _timeField.isDelayed = true;
            _timeField.RegisterValueChangedCallback(_ => ReadTime());
            root.Q<Button>("time-less-button").clicked += () => Step(-StepSeconds);
            root.Q<Button>("time-more-button").clicked += () => Step(StepSeconds);
            Refresh();
        }

        /// <summary>What is chosen now, also when the time has just been typed.</summary>
        public MatchFormat Read()
        {
            ReadTime();
            return new MatchFormat(_bestOf, _hasLimit ? _seconds : MatchFormat.NoLimit);
        }

        public static string Describe(MatchFormat format) =>
            NameOf(format.BestOf) + (format.HasLimit ? $", {RoundTime.Describe(format.RoundSeconds)} per round" : "");

        private static string NameOf(int bestOf) => bestOf == MatchFormat.Endless ? "Infinita" : "Bo" + bestOf;

        private void Choose(int bestOf)
        {
            _bestOf = bestOf;
            Refresh();
        }

        private void Step(int seconds)
        {
            ReadTime();
            _seconds = RoundTime.Clamp(_seconds + seconds);
            Refresh();
        }

        /// <summary>Something that is not a time leaves the last good one.</summary>
        private void ReadTime()
        {
            if (RoundTime.TryRead(_timeField.text, out int seconds)) _seconds = seconds;
            Refresh();
        }

        private void Refresh()
        {
            foreach (KeyValuePair<int, Button> entry in _formats) entry.Value.EnableInClassList(SelectedClass, entry.Key == _bestOf);
            _limitButton.text = _hasLimit ? "Limite: attivo" : "Limite: spento";
            _limitButton.EnableInClassList(SelectedClass, _hasLimit);
            _timeRow.SetEnabled(_hasLimit);
            _timeField.SetValueWithoutNotify(RoundTime.Describe(_seconds));
        }
    }
}
