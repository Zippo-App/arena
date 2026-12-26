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
        private const float FightSeconds = 0.9f;
        private const float RoundResultSeconds = 2.4f;
        /// <summary>From here the time is written in another color.</summary>
        private const int LastSeconds = 10;
        private const float BannerPopSeconds = 0.25f;
        private const float NewsSeconds = 4.5f;
        /// <summary>The end of the match is seen before the result covers it.</summary>
        private const float ResultDelaySeconds = 2.2f;
        /// <summary>How long the lost Health stays visible, and how fast it goes away.</summary>
        private const float LossDelaySeconds = 0.45f;
        private const float LossPerSecond = 0.6f;

        private sealed class Row
        {
            public IFighterView Fighter;
            public VisualElement Root;
            public VisualElement Fatigue;
            public VisualElement Health;
            public LossBar Loss;
            public Label Statuses;
        }

        /// <summary>Shows for a moment, behind the bar, the Health that was just lost.</summary>
        private sealed class LossBar
        {
            private readonly VisualElement _fill;
            private float _shown;
            private float _last;
            private float _waitSeconds;

            public LossBar(VisualElement fill) => _fill = fill;

            public void Refresh(float amount, float deltaSeconds)
            {
                if (amount < _last) _waitSeconds = LossDelaySeconds;
                _last = amount;
                _waitSeconds -= deltaSeconds;
                if (_waitSeconds <= 0f) _shown -= LossPerSecond * deltaSeconds;
                _shown = Mathf.Max(_shown, amount);
                SetFill(_fill, _shown);
            }
        }

        private sealed class News
        {
            public Label Label;
            public float SecondsLeft;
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
        private readonly LossBar _healthLoss;
        private readonly AbilityBar _abilities;
        private readonly DamageNumbers _numbers;
        private readonly OverheadBars _overhead;
        private readonly HurtView _hurt;
        private readonly Label _banner;
        private readonly VisualElement _news;
        private readonly Label _time;
        private readonly Label _score;
        private readonly Label _resultStats;
        private readonly VisualElement _fatigueFill;
        private readonly VisualElement _fatigueBar;
        private readonly NumberLabel _healthText;
        private readonly NumberLabel _fatigueText;
        private readonly Label _combo;
        private readonly Label _statuses;
        private readonly Label _message;
        private readonly VisualElement _menu;
        private readonly VisualElement _result;
        private readonly Label _resultTitle;
        private readonly Label _menuTitle;
        private readonly TrainingPanel _training;
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<News> _newsItems = new List<News>();
        private readonly Dictionary<string, string> _names = new Dictionary<string, string>();
        private IFighterView _local;
        private float _hitMarkerSecondsLeft;
        private float _messageSecondsLeft;
        private bool _menuIsOpen;
        private bool _isTraining;
        private bool _hasEnded;
        private float _resultDelay;
        private float _bannerSeconds;
        private float _bannerSecondsLeft;
        private float _damageDealt;
        private float _damageTaken;
        private int _combosCompleted;
        private int _eliminations;
        private MatchFormat _format = MatchFormat.Single;
        private MatchScore _rounds;
        private int _round;
        private bool _hasTwoTeams;

        public MatchScreen(
            VisualTreeAsset layout, VisualElement parent, GameCatalog catalog,
            ILobbyService lobby, ITrainingService training, ISettingsService settings, IEventBus events, Camera camera, Action openSettings,
            Action<string> openRoster)
            : base(layout, parent)
        {
            _catalog = catalog;
            _settings = settings;
            _events = events;
            _others = Get<VisualElement>("others");
            _hitMarker = Get<VisualElement>("hit-marker");
            _healthFill = Get<VisualElement>("health-fill");
            _healthLoss = new LossBar(Get<VisualElement>("health-loss"));
            _abilities = new AbilityBar(Get<VisualElement>("abilities"), catalog);
            _numbers = new DamageNumbers(Get<VisualElement>("numbers"), camera);
            _overhead = new OverheadBars(Get<VisualElement>("overhead"), camera);
            _hurt = new HurtView(Get<VisualElement>("hurt"), Get<VisualElement>("hurt-arc"), camera);
            _banner = Get<Label>("banner");
            _news = Get<VisualElement>("news");
            _time = Get<Label>("round-time");
            _score = Get<Label>("round-score");
            _resultStats = Get<Label>("result-stats");
            _healthText = new NumberLabel(Get<Label>("health-text"));
            _fatigueBar = Get<VisualElement>("fatigue-bar");
            _fatigueFill = Get<VisualElement>("fatigue-fill");
            _fatigueText = new NumberLabel(Get<Label>("fatigue-text"), "Fatica ");
            _combo = Get<Label>("combo");
            _statuses = Get<Label>("statuses");
            _message = Get<Label>("message");
            _menu = Get<VisualElement>("menu");
            _menuTitle = Get<Label>("menu-title");
            _result = Get<VisualElement>("result");
            _resultTitle = Get<Label>("result-title");
            Get<VisualElement>("aim").Add(_crosshair);
            _training = new TrainingPanel(Root, catalog, openRoster);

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

        /// <summary>Only in the training area: closes the menu and goes on with this character.</summary>
        public void TryCharacter(string characterId)
        {
            _training.SelectCharacter(characterId);
            SetMenuOpen(false);
        }

        /// <summary>The training controls are null in normal matches.</summary>
        public void Begin(IReadOnlyList<IFighterView> fighters, IFighterPlaces places, ITrainingControls training)
        {
            _isTraining = training != null;
            _local = fighters.First(fighter => fighter.IsLocal);
            _abilities.Follow(_local);
            _numbers.Clear();
            _overhead.Begin(fighters.Where(fighter => fighter.Team != _local.Team), places);
            _hurt.Clear();
            _news.Clear();
            _newsItems.Clear();
            _names.Clear();
            foreach (IFighterView fighter in fighters) _names[fighter.PlayerId] = fighter.DisplayName;
            _hasEnded = false;
            _banner.text = "";
            _bannerSecondsLeft = 0f;
            _damageDealt = 0f;
            _damageTaken = 0f;
            _combosCompleted = 0;
            _eliminations = 0;
            _format = _isTraining ? MatchFormat.Single : _lobby.Current.Format;
            _rounds = new MatchScore();
            _round = 1;
            _hasTwoTeams = fighters.Select(fighter => fighter.Team).Distinct().Count() == 2;
            SetShown(_time, _format.HasLimit);
            SetShown(_score, _format.HasManyRounds);
            RefreshScore();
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
            _abilities.Follow(_local);
        }

        public void Refresh(float deltaSeconds)
        {
            SetFill(_healthFill, _local.Health / _local.MaxHealth);
            _healthLoss.Refresh(_local.Health / _local.MaxHealth, deltaSeconds);
            _abilities.Refresh(_local, deltaSeconds);
            _numbers.Refresh(deltaSeconds);
            _overhead.Refresh(deltaSeconds);
            _hurt.Refresh(_local, deltaSeconds);
            RefreshBanner(deltaSeconds);
            RefreshNews(deltaSeconds);
            RefreshResult(deltaSeconds);
            _healthText.Show(Mathf.CeilToInt(_local.Health));
            SetFillFromCenter(_fatigueFill, _local.Fatigue / _local.MaxFatigue);
            _fatigueBar.EnableInClassList("burnout", _local.IsInBurnout);
            if (_local.IsInBurnout) _fatigueText.Show("BURNOUT");
            else _fatigueText.Show(Mathf.FloorToInt(_local.Fatigue));
            // The name of the variant of E is written on its slot.
            _combo.text = _local.CancellableComboId != null || _local.ComboHits.Count == 0 ? "" : InputNames.Of(_local.ComboHits);
            _statuses.text = StatusText(_local);
            _training.Refresh();

            foreach (Row row in _rows)
            {
                SetFillFromCenter(row.Fatigue, row.Fighter.Fatigue / row.Fighter.MaxFatigue);
                row.Root.EnableInClassList("burnout", row.Fighter.IsInBurnout);
                SetFill(row.Health, row.Fighter.Health / row.Fighter.MaxHealth);
                row.Loss.Refresh(row.Fighter.Health / row.Fighter.MaxHealth, deltaSeconds);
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
            if (!_hasEnded) SetMenuOpen(!_menuIsOpen);
        }

        public void OnHit(HitShown hit)
        {
            if (hit.TargetId == _local.PlayerId)
            {
                _damageTaken += hit.Damage;
                _hurt.OnHit(hit, _local.MaxHealth, _settings.GetOption(SettingIds.Flashes) == SettingOptions.ReducedFlashes);
            }
            else if (hit.AttackerId == _local.PlayerId)
            {
                _damageDealt += hit.Damage;
                _hitMarkerSecondsLeft = HitMarkerSeconds;
                _hitMarker.EnableInClassList("hit-marker-head", hit.IsHeadShot);
                _numbers.Add(hit);
            }
        }

        public void OnGesture(GestureShown gesture)
        {
            if (gesture.PlayerId == _local.PlayerId) _abilities.OnGesture(gesture.AbilityId);
        }

        public void OnStructureAimed(StructureAimed structure) => _abilities.OnStructureAimed(structure.IsAimed);

        public void OnCountdown(CountdownChanged countdown)
        {
            bool begins = countdown.SecondsLeft == 0;
            ShowBanner(begins ? "COMBATTI" : $"{countdown.SecondsLeft}", begins ? FightSeconds : 1f);
        }

        public void OnComboCompleted(ComboCompleted completed)
        {
            if (completed.PlayerId != _local.PlayerId) return;
            _combosCompleted++;
            if (completed.FatigueRecovered > 0f) ShowMessage($"Combo valida: Fatica -{completed.FatigueRecovered:0}");
        }

        public void OnComboContinued(ComboContinued continued)
        {
            if (continued.PlayerId != _local.PlayerId || continued.FatigueRecovered <= 0f) return;
            ShowMessage($"Colpo consecutivo: Fatica -{continued.FatigueRecovered:0}");
        }

        public void OnComboMissed(ComboMissed missed)
        {
            if (missed.PlayerId != _local.PlayerId) return;
            ShowMessage(missed.FatiguePenalty > 0f ? $"Finale a vuoto: Fatica +{missed.FatiguePenalty:0}" : "Combo interrotta");
        }

        public void OnEliminated(FighterEliminated eliminated)
        {
            if (eliminated.AttackerId == _local.PlayerId) _eliminations++;
            if (!_isTraining) AddNews(eliminated);
            if (eliminated.PlayerId != _local.PlayerId) return;
            _message.text = _format.HasManyRounds ? "Sei stato eliminato. Torni nel prossimo round" : "Sei stato eliminato. Premi Esc per uscire";
            _messageSecondsLeft = float.PositiveInfinity;
        }

        public void OnRoundTime(RoundTimeChanged time)
        {
            _time.text = RoundTime.Describe(time.SecondsLeft);
            _time.EnableInClassList("round-time-last", time.SecondsLeft <= LastSeconds);
        }

        public void OnRoundEnded(RoundEnded ended)
        {
            _rounds.Add(ended.WinningTeam);
            RefreshScore();
            _message.text = "";
            _messageSecondsLeft = 0f;
            ShowBanner(
                ended.WinningTeam == MatchEnded.NoTeam ? "ROUND PARI" : ended.WinningTeam == _local.Team ? "ROUND VINTO" : "ROUND PERSO",
                RoundResultSeconds);
        }

        public void OnRoundStarted(RoundStarted started)
        {
            _round = started.Number;
            RefreshScore();
            _message.text = "";
            _messageSecondsLeft = 0f;
        }

        public void OnMatchEnded(MatchEnded ended)
        {
            SetMenuOpen(false);
            string title = ended.WinningTeam == MatchEnded.NoTeam ? "Pareggio"
                : ended.WinningTeam == _local.Team ? "Vittoria"
                : "Sconfitta";
            _hasEnded = true;
            _rounds.Add(ended.WinningTeam);
            RefreshScore();
            _resultDelay = ResultDelaySeconds;
            _message.text = "";
            _resultTitle.text = title;
            _resultStats.text = (_format.HasManyRounds ? ScoreText() + "\n" : "") +
                $"Danni inflitti  {_damageDealt:0}\nDanni subiti  {_damageTaken:0}\nCombo valide  {_combosCompleted}\nEliminazioni  {_eliminations}";
            ShowBanner(title.ToUpperInvariant(), ResultDelaySeconds);
        }

        private void RefreshScore() => _score.text = $"Round {_round}\n{ScoreText()}";

        /// <summary>With more than two teams only the best of the others matters.</summary>
        private string ScoreText()
        {
            int own = _rounds.Of(_local.Team);
            int others = _rounds.BestAgainst(_local.Team);
            return _hasTwoTeams ? $"{own} - {others}" : $"Tu {own}, miglior avversario {others}";
        }

        private void RefreshResult(float deltaSeconds)
        {
            if (!_hasEnded || _resultDelay <= 0f) return;
            _resultDelay -= deltaSeconds;
            if (_resultDelay <= 0f) SetShown(_result, true);
        }

        private void ShowBanner(string text, float seconds)
        {
            _banner.text = text;
            _bannerSeconds = seconds;
            _bannerSecondsLeft = seconds;
        }

        /// <summary>Lands from bigger to its size, then fades.</summary>
        private void RefreshBanner(float deltaSeconds)
        {
            if (_bannerSecondsLeft <= 0f) return;
            _bannerSecondsLeft -= deltaSeconds;
            float shown = _bannerSeconds - _bannerSecondsLeft;
            float pop = Mathf.Clamp01(1f - shown / BannerPopSeconds);
            float size = 1f + pop * pop * 0.8f;
            _banner.style.scale = new Scale(new Vector3(size, size, 1f));
            _banner.style.opacity = Mathf.Min(1f - pop, Mathf.Clamp01(_bannerSecondsLeft / BannerPopSeconds));
            if (_bannerSecondsLeft <= 0f) _banner.text = "";
        }

        private void AddNews(FighterEliminated eliminated)
        {
            string target = _names[eliminated.PlayerId];
            bool hasAttacker = !string.IsNullOrEmpty(eliminated.AttackerId) && _names.ContainsKey(eliminated.AttackerId);
            string text = hasAttacker ? $"{_names[eliminated.AttackerId]} elimina {target}" : $"{target} lascia il match";
            _newsItems.Add(new News { Label = CreateLabel("news-item", _news, text), SecondsLeft = NewsSeconds });
        }

        private void RefreshNews(float deltaSeconds)
        {
            for (int index = _newsItems.Count - 1; index >= 0; index--)
            {
                News item = _newsItems[index];
                item.SecondsLeft -= deltaSeconds;
                item.Label.style.opacity = Mathf.Clamp01(item.SecondsLeft);
                if (item.SecondsLeft > 0f) continue;
                item.Label.RemoveFromHierarchy();
                _newsItems.RemoveAt(index);
            }
        }

        private Row CreateRow(IFighterView fighter)
        {
            _catalog.TryGetCharacter(fighter.CharacterId, out CharacterData character);
            VisualElement root = CreateElement("other", _others);
            root.EnableInClassList("ally", fighter.Team == _local.Team);
            CreateLabel("other-name", root, $"{fighter.DisplayName}, {character.DisplayName}");
            VisualElement fatigue = CreateElement("fatigue-fill", CreateElement("other-fatigue", root));
            VisualElement track = CreateElement("other-track", root);
            var loss = new LossBar(CreateElement("other-loss", track));
            return new Row
            {
                Fighter = fighter,
                Root = root,
                Fatigue = fatigue,
                Health = CreateElement("other-fill", track),
                Loss = loss,
                Statuses = CreateLabel("other-statuses", root)
            };
        }

        private string StatusText(IFighterView fighter) =>
            fighter.Statuses.Count == 0 ? "" : string.Join("  ", fighter.Statuses.Select(active =>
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

        /// <summary>Empty in the middle, and as wide as the bar at the maximum.</summary>
        internal static void SetFillFromCenter(VisualElement fill, float amount)
        {
            float percent = Mathf.Clamp01(amount) * 100f;
            fill.style.left = Length.Percent(50f - percent / 2f);
            fill.style.width = Length.Percent(percent);
        }

        private static void SetShown(VisualElement element, bool shown) =>
            element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
