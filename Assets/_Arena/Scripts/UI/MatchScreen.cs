using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>Combat HUD, in-match menu and result.</summary>
    public sealed class MatchScreen : UiScreen
    {
        private const float HitMarkerSeconds = 0.12f;
        private const float MessageSeconds = 1.5f;

        private sealed class Row
        {
            public IFighterView Fighter;
            public VisualElement Root;
            public VisualElement Health;
            public Label Statuses;
        }

        private readonly GameCatalog _catalog;
        private readonly ISettingsService _settings;
        private readonly IEventBus _events;
        private readonly ILobbyService _lobby;
        private readonly Button[] _lobbyButtons;
        private readonly CrosshairView _crosshair = new CrosshairView();
        private readonly VisualElement _others;
        private readonly VisualElement _hitMarker;
        private readonly VisualElement _healthFill;
        private readonly VisualElement _fatigueFill;
        private readonly VisualElement _fatigueBar;
        private readonly VisualElement _ultimateFill;
        private readonly Label _healthText;
        private readonly Label _fatigueText;
        private readonly Label _ultimateText;
        private readonly Label _combo;
        private readonly Label _statuses;
        private readonly Label _message;
        private readonly VisualElement _menu;
        private readonly VisualElement _result;
        private readonly Label _resultTitle;
        private readonly Label _menuTitle;
        private readonly TrainingPanel _training;
        private readonly List<Row> _rows = new List<Row>();
        private IFighterView _local;
        private float _hitMarkerSecondsLeft;
        private float _messageSecondsLeft;
        private bool _menuIsOpen;
        private bool _isTraining;

        public MatchScreen(
            VisualTreeAsset layout, VisualElement parent, GameCatalog catalog,
            ILobbyService lobby, ITrainingService training, ISettingsService settings, IEventBus events, Action openSettings)
            : base(layout, parent)
        {
            _catalog = catalog;
            _settings = settings;
            _events = events;
            _others = Get<VisualElement>("others");
            _hitMarker = Get<VisualElement>("hit-marker");
            _healthFill = Get<VisualElement>("health-fill");
            _healthText = Get<Label>("health-text");
            _fatigueBar = Get<VisualElement>("fatigue-bar");
            _fatigueFill = Get<VisualElement>("fatigue-fill");
            _fatigueText = Get<Label>("fatigue-text");
            _ultimateFill = Get<VisualElement>("ultimate-fill");
            _ultimateText = Get<Label>("ultimate-text");
            _combo = Get<Label>("combo");
            _statuses = Get<Label>("statuses");
            _message = Get<Label>("message");
            _menu = Get<VisualElement>("menu");
            _menuTitle = Get<Label>("menu-title");
            _result = Get<VisualElement>("result");
            _resultTitle = Get<Label>("result-title");
            Get<VisualElement>("aim").Add(_crosshair);
            _training = new TrainingPanel(Root, catalog);

            Get<Button>("resume-button").clicked += () => SetMenuOpen(false);
            Get<Button>("settings-button").clicked += openSettings;
            _lobby = lobby;
            _lobbyButtons = new[] { Get<Button>("lobby-button"), Get<Button>("result-lobby-button") };
            foreach (Button button in _lobbyButtons) button.clicked += lobby.EndMatch;
            Get<Button>("quit-button").clicked += () =>
            {
                if (_isTraining) training.Leave();
                else lobby.Leave();
            };
            Get<Button>("result-quit-button").clicked += lobby.Leave;
        }

        public ComboCheck ComboCheck => _training.ComboCheck;

        /// <summary>The training controls are null in normal matches.</summary>
        public void Begin(IReadOnlyList<IFighterView> fighters, ITrainingControls training)
        {
            _isTraining = training != null;
            _local = fighters.First(fighter => fighter.IsLocal);
            RefreshCrosshair();
            _training.Begin(training, _local);
            _menuTitle.text = _isTraining ? "Addestramento" : "Il match continua";
            bool isHost = !_isTraining && _lobby.Current.LocalPlayer.IsHost;
            foreach (Button button in _lobbyButtons)
            {
                SetShown(button, !_isTraining);
                button.SetEnabled(isHost);
                button.text = isHost ? "Torna in lobby" : "Torna in lobby: decide chi ospita";
            }
            _menuIsOpen = false;
            SetShown(_menu, false);
            SetShown(_result, false);
            _message.text = "";
            _messageSecondsLeft = 0f;
            _hitMarkerSecondsLeft = 0f;

            _others.Clear();
            _rows.Clear();
            foreach (IFighterView fighter in fighters.Where(fighter => fighter != _local)) _rows.Add(CreateRow(fighter));
            Refresh(0f);
        }

        public void OnLocalFighterChanged(LocalFighterChanged change)
        {
            _local = change.Fighter;
            _training.Follow(_local);
        }

        public void Refresh(float deltaSeconds)
        {
            SetFill(_healthFill, _local.Health / _local.MaxHealth);
            _healthText.text = $"{Mathf.CeilToInt(_local.Health)}";
            SetFill(_fatigueFill, _local.Fatigue / _local.MaxFatigue);
            _fatigueBar.EnableInClassList("burnout", _local.IsInBurnout);
            _fatigueText.text = _local.IsInBurnout ? "BURNOUT" : $"Fatica {Mathf.FloorToInt(_local.Fatigue)}";
            SetFill(_ultimateFill, _local.UltimatePercent / 100f);
            _ultimateText.text = _local.UltimatePercent >= 100f ? "Q pronta" : $"Q {Mathf.FloorToInt(_local.UltimatePercent)}%";
            _combo.text = ComboText();
            _statuses.text = StatusText(_local);
            _training.Refresh();

            foreach (Row row in _rows)
            {
                SetFill(row.Health, row.Fighter.Health / row.Fighter.MaxHealth);
                row.Statuses.text = StatusText(row.Fighter);
                row.Root.EnableInClassList("eliminated", !row.Fighter.IsAlive);
            }

            _hitMarkerSecondsLeft -= deltaSeconds;
            _hitMarker.visible = _hitMarkerSecondsLeft > 0f;
            _messageSecondsLeft -= deltaSeconds;
            if (_messageSecondsLeft <= 0f) _message.text = "";
        }

        public void RefreshCrosshair() =>
            _crosshair.Show(_settings.GetOption(SettingIds.Crosshair), _settings.GetOption(SettingIds.CrosshairColor));

        public void ToggleMenu()
        {
            if (_result.style.display == DisplayStyle.None) SetMenuOpen(!_menuIsOpen);
        }

        public void OnHit(HitLanded hit)
        {
            if (hit.AttackerId == _local.PlayerId) _hitMarkerSecondsLeft = HitMarkerSeconds;
        }

        public void OnComboCompleted(ComboCompleted completed)
        {
            if (completed.PlayerId == _local.PlayerId) ShowMessage($"Combo valida: Fatica -{_catalog.Fatigue.ComboCompletionRecovery:0}");
        }

        public void OnComboMissed(ComboMissed missed)
        {
            if (missed.PlayerId != _local.PlayerId) return;
            ShowMessage(missed.FatiguePenalty > 0f ? $"Finale a vuoto: Fatica +{missed.FatiguePenalty:0}" : "Combo interrotta");
        }

        public void OnEliminated(FighterEliminated eliminated)
        {
            if (eliminated.PlayerId != _local.PlayerId) return;
            _message.text = "Sei stato eliminato. Premi Esc per uscire";
            _messageSecondsLeft = float.PositiveInfinity;
        }

        public void OnMatchEnded(MatchEnded ended)
        {
            SetMenuOpen(false);
            _resultTitle.text = ended.WinningTeam == MatchEnded.NoTeam ? "Pareggio"
                : ended.WinningTeam == _local.Team ? "Vittoria"
                : "Sconfitta";
            SetShown(_result, true);
        }

        private Row CreateRow(IFighterView fighter)
        {
            _catalog.TryGetCharacter(fighter.CharacterId, out CharacterData character);
            VisualElement root = CreateElement("other", _others);
            root.EnableInClassList("ally", fighter.Team == _local.Team);
            CreateLabel("other-name", root, $"{fighter.DisplayName}, {character.DisplayName}");
            VisualElement track = CreateElement("other-track", root);
            return new Row
            {
                Fighter = fighter,
                Root = root,
                Health = CreateElement("other-fill", track),
                Statuses = CreateLabel("other-statuses", root)
            };
        }

        private string ComboText()
        {
            if (_local.CancellableComboId != null)
            {
                _catalog.TryGetCharacter(_local.CharacterId, out CharacterData character);
                return "E: " + character.GetSignatureCancel(_local.CancellableComboId).DisplayName;
            }
            return InputNames.Of(_local.ComboHits);
        }

        private string StatusText(IFighterView fighter) =>
            string.Join("  ", fighter.Statuses.Select(active =>
                _catalog.TryGetStatus(active.StatusId, out StatusEffectData status) ? $"{status.DisplayName} x{active.Stacks}" : ""));

        private void ShowMessage(string text)
        {
            _message.text = text;
            _messageSecondsLeft = MessageSeconds;
        }

        private void SetMenuOpen(bool open)
        {
            if (_menuIsOpen == open) return;
            _menuIsOpen = open;
            SetShown(_menu, open);
            // The clicked button must not react to the jump key.
            Root.focusController?.focusedElement?.Blur();
            _events.Publish(new MatchMenuChanged(open));
        }

        private static void SetFill(VisualElement fill, float amount) => fill.style.width = Length.Percent(Mathf.Clamp01(amount) * 100f);

        private static void SetShown(VisualElement element, bool shown) =>
            element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
