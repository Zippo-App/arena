using System.Collections.Generic;
using Arena.Core;
using Arena.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>The part of the match screen that exists only in the training area: test controls and Combo Check.</summary>
    public sealed class TrainingPanel
    {
        private readonly VisualElement _tools;
        private readonly VisualElement _comboPanel;
        private readonly ComboCheckView _comboView;
        private readonly Dictionary<string, Button> _characters = new Dictionary<string, Button>();
        private readonly Slider _fatigue;
        private readonly Label _fatigueValue;
        private readonly Button _startBurnout;
        private readonly Button _ultimate;
        private readonly Button _comboToggle;
        private ITrainingControls _controls;
        private IFighterView _fighter;
        private bool _showsCombos = true;

        public TrainingPanel(VisualElement root, GameCatalog catalog)
        {
            _tools = root.Q<VisualElement>("training-tools");
            _comboPanel = root.Q<VisualElement>("combo-check");
            ComboCheck = new ComboCheck(catalog.Combos, catalog.Training.ComboHistory);
            _comboView = new ComboCheckView(_comboPanel, catalog, ComboCheck);

            VisualElement characters = root.Q<VisualElement>("training-characters");
            foreach (CharacterData character in catalog.Characters)
            {
                string id = character.Id;
                var button = new Button(() => _controls.SelectCharacter(id)) { text = character.DisplayName };
                button.AddToClassList("secondary-button");
                button.AddToClassList("training-button");
                characters.Add(button);
                _characters.Add(id, button);
            }

            _fatigue = root.Q<Slider>("training-fatigue");
            _fatigue.lowValue = 0f;
            _fatigue.highValue = catalog.Fatigue.MaxFatigue;
            _fatigue.RegisterValueChangedCallback(change => _controls.SetFatigue(change.newValue));
            _fatigueValue = root.Q<Label>("training-fatigue-value");

            _startBurnout = root.Q<Button>("burnout-button");
            _startBurnout.clicked += () => _controls.StartBurnout();
            root.Q<Button>("burnout-reset-button").clicked += () => _controls.EndBurnout();
            _ultimate = root.Q<Button>("ultimate-button");
            _ultimate.clicked += () => _controls.FillUltimate();
            root.Q<Button>("dummies-button").clicked += () => _controls.RestoreDummies();
            _comboToggle = root.Q<Button>("combo-check-button");
            _comboToggle.clicked += () => ShowCombos(!_showsCombos);
        }

        public ComboCheck ComboCheck { get; }

        /// <summary>The controls are null in normal matches, where nothing of this is shown.</summary>
        public void Begin(ITrainingControls controls, IFighterView fighter)
        {
            _controls = controls;
            _tools.style.display = controls == null ? DisplayStyle.None : DisplayStyle.Flex;
            ShowCombos(_showsCombos);
            if (controls != null) Follow(fighter);
        }

        public void Follow(IFighterView fighter)
        {
            _fighter = fighter;
            _comboView.Follow(fighter);
            foreach (KeyValuePair<string, Button> entry in _characters)
                entry.Value.EnableInClassList("selected", entry.Key == fighter.CharacterId);
        }

        public void Refresh()
        {
            if (_controls == null) return;
            _comboView.Refresh();
            _fatigue.SetValueWithoutNotify(_fighter.Fatigue);
            _fatigueValue.text = $"{Mathf.FloorToInt(_fighter.Fatigue)}";
            _startBurnout.SetEnabled(!_fighter.IsInBurnout);
            _ultimate.SetEnabled(_fighter.UltimatePercent < 100f);
        }

        private void ShowCombos(bool shown)
        {
            _showsCombos = shown;
            _comboPanel.style.display = shown && _controls != null ? DisplayStyle.Flex : DisplayStyle.None;
            _comboToggle.text = shown ? "Combo Check: attivo" : "Combo Check: spento";
            _comboToggle.EnableInClassList("selected", shown);
        }
    }
}
