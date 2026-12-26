using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>
    /// The single entry point to game content. New characters, arenas and modes
    /// become available by adding their asset here.
    /// </summary>
    [CreateAssetMenu(menuName = "Arena/Catalogo", fileName = "CAT_Game")]
    public sealed class GameCatalog : DataDefinition
    {
        [SerializeField] private FatigueRuleset fatigue;
        [SerializeField] private ComboRuleset combos;
        [SerializeField] private UltimateRuleset ultimate;
        [SerializeField] private HitRuleset hits;
        [SerializeField] private MovementRuleset movement;
        [SerializeField] private ControlsData controls;
        [SerializeField] private CameraData gameCamera;
        [SerializeField] private BotData bots;
        [SerializeField] private SettingsData settings;
        [SerializeField] private TrainingData training;
        [SerializeField] private FeelData feel;
        [SerializeField] private QualityData quality;
        [SerializeField] private SoundData sounds;
        [SerializeField] private List<CharacterData> characters = new List<CharacterData>();
        [SerializeField] private List<ArenaData> arenas = new List<ArenaData>();
        [SerializeField] private List<ModeData> modes = new List<ModeData>();

        public FatigueRuleset Fatigue => fatigue;
        public ComboRuleset Combos => combos;
        public UltimateRuleset Ultimate => ultimate;
        public HitRuleset Hits => hits;
        public MovementRuleset Movement => movement;
        public ControlsData Controls => controls;
        public CameraData GameCamera => gameCamera;
        public BotData Bots => bots;
        public SettingsData Settings => settings;
        public TrainingData Training => training;
        public FeelData Feel => feel;
        public QualityData Quality => quality;
        public SoundData Sounds => sounds;
        public IReadOnlyList<CharacterData> Characters => characters;
        public IReadOnlyList<ArenaData> Arenas => arenas;
        public IReadOnlyList<ModeData> Modes => modes;

        public bool TryGetCharacter(string id, out CharacterData character) => TryFind(characters, id, out character);
        public bool TryGetArena(string id, out ArenaData arena) => TryFind(arenas, id, out arena);
        public bool TryGetMode(string id, out ModeData mode) => TryFind(modes, id, out mode);

        /// <summary>The effects of all the characters. The order is the same on every machine.</summary>
        public IReadOnlyList<StatusEffectData> Statuses =>
            characters.SelectMany(character => new[] { character.StatusEffect, character.StunEffect })
                .Where(status => status != null).Distinct().ToList();

        /// <summary>Asked many times per frame, so it does not build the list above.</summary>
        public bool TryGetStatus(string id, out StatusEffectData status)
        {
            foreach (CharacterData character in characters)
            {
                status = character.StatusEffect;
                if (status != null && status.Id == id) return true;
                status = character.StunEffect;
                if (status != null && status.Id == id) return true;
            }
            status = null;
            return false;
        }

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(fatigue != null, name, "regole Fatica mancanti");
            report.Require(combos != null, name, "regole Combo mancanti");
            report.Require(ultimate != null, name, "regole Ultimate mancanti");
            report.Require(hits != null, name, "regole Colpi mancanti");
            report.Require(movement != null, name, "regole Movimento mancanti");
            report.Require(controls != null, name, "comandi mancanti");
            report.Require(gameCamera != null, name, "camera di gioco mancante");
            report.Require(bots != null, name, "avversari simulati mancanti");
            report.Require(settings != null, name, "impostazioni mancanti");
            report.Require(training != null, name, "addestramento mancante");
            report.Require(feel != null, name, "impatto mancante");
            report.Require(quality != null, name, "qualità grafica mancante");
            report.Require(sounds != null, name, "suoni mancanti");
            ValidateList(characters, "personaggi", report);
            ValidateList(arenas, "arene", report);
            ValidateList(modes, "modalità", report);

            if (combos != null)
                foreach (CharacterData character in characters.Where(item => item != null))
                    character.ValidateAgainst(combos, report);

            foreach (ModeData mode in modes.Where(item => item != null))
            {
                report.Require(arenas.Any(arena => arena != null && arena.Supports(mode)), name, $"nessuna arena supporta la modalità {mode.Id}");
                if (fatigue != null)
                    report.Require(mode.StartingFatigue < fatigue.MaxFatigue, name, $"{mode.Id}: la Fatica iniziale causa subito il Burnout");
            }
        }

        private void ValidateList<T>(List<T> items, string label, ValidationReport report) where T : DataDefinition
        {
            report.Require(items.Count > 0, name, $"nessun elemento in {label}");
            report.Require(items.All(item => item != null), name, $"riferimento vuoto in {label}");
            List<string> ids = items.Where(item => item != null).Select(item => item.Id).ToList();
            report.Require(ids.Distinct().Count() == ids.Count, name, $"id duplicati in {label}");
        }

        private static bool TryFind<T>(List<T> items, string id, out T result) where T : DataDefinition
        {
            foreach (T item in items)
            {
                if (item == null || item.Id != id) continue;
                result = item;
                return true;
            }
            result = null;
            return false;
        }
    }
}
