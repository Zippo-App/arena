using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Data;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>What the match screen has only in the training area: the test controls in the menu, and Combo Check.</summary>
    public sealed class TrainingPanel
    {
        private sealed class Aid
        {
            public TrainingAid Id;
            public string Name;
            public Button Button;
        }

        private const string SelectedClass = "selected";

        private readonly VisualElement _window;
        private readonly VisualElement _tools;
        private readonly VisualElement _comboPanel;
        private readonly ComboCheckView _comboView;
        private readonly Dictionary<string, Button> _characters = new Dictionary<string, Button>();
        private readonly List<Aid> _aids = new List<Aid>();
        private readonly Button _startBurnout;
        private readonly Button _comboToggle;
        private ITrainingControls _controls;
        private IFighterView _fighter;
        private bool _showsCombos = true;

        public TrainingPanel(VisualElement root, GameCatalog catalog, Action<string> openRoster)
        {
            _window = root.Q<VisualElement>("menu-window");
            _tools = root.Q<VisualElement>("training-tools");
            _comboPanel = root.Q<VisualElement>("combo-check");
            ComboCheck = new ComboCheck(catalog.Combos, catalog.Training.ComboHistory);
            _comboView = new ComboCheckView(_comboPanel, catalog, ComboCheck);

            root.Q<Button>("training-roster-button").clicked += () => openRoster(_fighter.CharacterId);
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

            _startBurnout = root.Q<Button>("burnout-button");
            _startBurnout.clicked += () => _controls.StartBurnout();
            root.Q<Button>("fatigue-reset-button").clicked += () => _controls.ResetFatigue();
            AddAid(root.Q<Button>("fatigue-cost-button"), TrainingAid.FreeMoves, "Senza Fatica");
            AddAid(root.Q<Button>("ultimate-button"), TrainingAid.UltimateReady, "Q sempre pronta");
            AddAid(root.Q<Button>("instant-combo-button"), TrainingAid.InstantCombo, "Combo valida al 1° colpo");
            _comboToggle = root.Q<Button>("combo-check-button");
            _comboToggle.clicked += () => ShowCombos(!_showsCombos);
        }

        public ComboCheck ComboCheck { get; }

        /// <summary>The controls are null in normal matches, where nothing of this is shown.</summary>
        public void Begin(ITrainingControls controls, IFighterView fighter)
        {
            _controls = controls;
            _tools.style.display = controls == null ? DisplayStyle.None : DisplayStyle.Flex;
            _window.EnableInClassList("training-menu", controls != null);
            ShowCombos(_showsCombos);
            if (controls == null) return;
            foreach (Aid aid in _aids) Show(aid);
            Follow(fighter);
        }

        public void SelectCharacter(string characterId) => _controls.SelectCharacter(characterId);

        public void Follow(IFighterView fighter)
        {
            _fighter = fighter;
            _comboView.Follow(fighter);
            foreach (KeyValuePair<string, Button> entry in _characters)
                entry.Value.EnableInClassList(SelectedClass, entry.Key == fighter.CharacterId);
        }

        public void Refresh()
        {
            if (_controls == null) return;
            _comboView.Refresh();
            _startBurnout.SetEnabled(!_fighter.IsInBurnout);
        }

        private void AddAid(Button button, TrainingAid id, string name)
        {
            var aid = new Aid { Id = id, Name = name, Button = button };
            button.clicked += () =>
            {
                _controls.Set(id, !_controls.IsOn(id));
                Show(aid);
            };
            _aids.Add(aid);
        }

        private void Show(Aid aid) => ShowSwitch(aid.Button, aid.Name, _controls.IsOn(aid.Id));

        private void ShowCombos(bool shown)
        {
            _showsCombos = shown;
            _comboPanel.style.display = shown && _controls != null ? DisplayStyle.Flex : DisplayStyle.None;
            ShowSwitch(_comboToggle, "Combo Check", shown);
        }

        private static void ShowSwitch(Button button, string name, bool on)
        {
            button.text = name + (on ? ": attivo" : ": spento");
            button.EnableInClassList(SelectedClass, on);
        }
    }
}
