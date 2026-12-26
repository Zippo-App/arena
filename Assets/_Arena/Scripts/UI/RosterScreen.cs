using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>
    /// Character picture (1/4), effect, abilities and combos closed with E (1/4), video preview (2/4),
    /// with the character selector at the bottom centre.
    /// </summary>
    public sealed class RosterScreen : UiScreen, IDisposable
    {
        private const string SelectedClass = "selected";
        private const string EffectName = "Effetto";

        private readonly GameCatalog _catalog;
        private readonly VisualElement _portrait;
        private readonly ScrollView _moves;
        private readonly Label _title;
        private readonly Label _description;
        private readonly Label _noVideo;
        private readonly VideoPreview _video;
        private readonly Dictionary<CharacterData, Button> _selector = new Dictionary<CharacterData, Button>();
        private Button _selectedMove;
        private CharacterData _character;

        public RosterScreen(VisualTreeAsset layout, VisualElement parent, GameCatalog catalog, Action close, Action<string> tryInTraining)
            : base(layout, parent)
        {
            _catalog = catalog;
            _portrait = Get<VisualElement>("portrait");
            _moves = Get<ScrollView>("moves");
            _title = Get<Label>("move-title");
            _description = Get<Label>("move-description");
            _noVideo = Get<Label>("no-video");
            _video = new VideoPreview(Get<VisualElement>("video"));
            Get<Button>("back-button").clicked += close;
            Get<Button>("try-button").clicked += () => tryInTraining(_character.Id);

            VisualElement selector = Get<VisualElement>("selector");
            foreach (CharacterData character in catalog.Characters)
            {
                var button = new Button(() => Select(character));
                button.AddToClassList("selector-card");
                button.Add(Portrait.CreateCloseUp(character, "selector-portrait"));
                CreateLabel("selector-name", button, character.DisplayName);
                selector.Add(button);
                _selector.Add(character, button);
            }
        }

        /// <param name="characterId">The character to show, or null for the first one.</param>
        public void Open(string characterId = null) =>
            Select(characterId != null && _catalog.TryGetCharacter(characterId, out CharacterData character) ? character : _catalog.Characters[0]);

        /// <summary>Stops the video while the screen is hidden.</summary>
        public void Close() => _video.Stop();

        public void Dispose() => _video.Dispose();

        private void Select(CharacterData character)
        {
            _character = character;
            foreach (KeyValuePair<CharacterData, Button> entry in _selector)
                entry.Value.EnableInClassList(SelectedClass, entry.Key == character);

            _portrait.Clear();
            _portrait.Add(Portrait.Create(character, "roster-portrait"));
            VisualElement caption = CreateElement("roster-caption", _portrait);
            CreateLabel("roster-name", caption, character.DisplayName);
            CreateLabel("roster-health", caption, $"{character.MaxHealth:0} HP, {character.StatusEffect.DisplayName}");

            _selectedMove = null;
            _moves.Clear();
            CreateLabel("section-title", _moves, "Abilità");
            StatusEffectData effect = character.StatusEffect;
            AddMove(EffectName, effect.DisplayName, () => Show(EffectName, effect.DisplayName, "Passivo", effect.Description, effect.PreviewPath));
            foreach (AbilityData ability in character.Abilities.OrderBy(ability => ability.Input))
                AddMove(InputNames.Of(ability.Input), ability.DisplayName, () => ShowAbility(ability));

            // Only the combos that change E: they are the ones with an ability to show.
            CreateLabel("section-title", _moves, "Combo chiuse con E");
            foreach (ComboDefinition combo in _catalog.Combos.Combos.Where(combo => combo.SignatureCancellable))
            {
                AbilityData cancel = character.GetSignatureCancel(combo.Id);
                AddMove(KeysOf(combo), cancel.DisplayName, () => ShowCombo(combo, cancel));
            }
        }

        private void AddMove(string keys, string label, Action show)
        {
            Button button = null;
            button = new Button(() => SelectMove(button, show));
            button.AddToClassList("move-button");
            CreateLabel("move-keys", button, keys);
            CreateLabel("move-name", button, label);
            _moves.Add(button);
            if (_selectedMove == null) SelectMove(button, show);
        }

        private void SelectMove(Button button, Action show)
        {
            _selectedMove?.RemoveFromClassList(SelectedClass);
            _selectedMove = button;
            _selectedMove.AddToClassList(SelectedClass);
            show();
        }

        private void ShowAbility(AbilityData ability)
        {
            string rules = MoveDetails.RulesOf(ability.Input, _catalog.Fatigue);
            Show(
                InputNames.Of(ability.Input), ability.DisplayName, MoveDetails.CostOf(ability.Input, _catalog.Fatigue),
                ability.Description + rules, ability.PreviewPath);
        }

        private void ShowCombo(ComboDefinition combo, AbilityData cancel)
        {
            Show(
                KeysOf(combo), cancel.DisplayName, MoveDetails.CancelCost(_catalog.Fatigue),
                cancel.Description + MoveDetails.RulesOf(_catalog.Combos, _catalog.Fatigue), cancel.PreviewPath);
        }

        private void Show(string keys, string moveName, string cost, string description, string videoPath)
        {
            _title.text = $"{keys} | {moveName} | {cost}";
            _description.text = description;
            _noVideo.style.display = _video.Play(videoPath) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static string KeysOf(ComboDefinition combo) =>
            InputNames.Of(combo.Inputs.Append(CombatInput.Signature));
    }
}
