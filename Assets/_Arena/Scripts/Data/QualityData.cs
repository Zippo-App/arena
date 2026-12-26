using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    [Serializable]
    public sealed class GraphicsLevel
    {
        [Tooltip("Lo stesso id dell'opzione in SET_Default.")]
        [SerializeField] private string id;
        [Tooltip("Campioni per i bordi: 1, 2, 4 o 8.")]
        [SerializeField] private int msaaSamples = 4;
        [Tooltip("Righe della scena 3D, ingrandita poi a tutto schermo. L'interfaccia resta nitida. Con 0 sono quelle dello schermo.")]
        [SerializeField, Min(0)] private int maxLines;
        [Tooltip("Con 0 non ci sono ombre.")]
        [SerializeField, Min(0)] private float shadowMeters = 60;
        [Tooltip("Lato della mappa delle ombre: da 256 a 8192, raddoppiando.")]
        [SerializeField] private int shadowTexels = 4096;
        [SerializeField, Range(1, 4)] private int shadowCascades = 2;
        [SerializeField] private bool softShadows = true;
        [Tooltip("Quante luci delle abilità illuminano lo stesso oggetto.")]
        [SerializeField, Range(0, 8)] private int lightsPerObject = 8;
        [SerializeField] private bool bloom = true;
        [Tooltip("Senza graffi, sabbia e lato in ombra delle nuvole.")]
        [SerializeField] private bool plainSurfaces;
        [Tooltip("Il contorno scuro di muri e oggetti. Personaggi e abilità lo hanno sempre.")]
        [SerializeField] private bool sceneryOutline = true;
        [Tooltip("Quanta polvere e quante foglie, da 0 a 1.")]
        [SerializeField, Range(0, 1)] private float airParticles = 1;
        [Tooltip("Memoria video da cui la qualità Automatica comincia da questo livello.")]
        [SerializeField, Min(0)] private int minVideoMemoryMb;

        public string Id => id;
        public int MsaaSamples => msaaSamples;
        public float ShadowMeters => shadowMeters;
        public int ShadowTexels => shadowTexels;
        public int ShadowCascades => shadowCascades;
        public bool SoftShadows => softShadows;
        public int LightsPerObject => lightsPerObject;
        public bool Bloom => bloom;
        public bool PlainSurfaces => plainSurfaces;
        public bool SceneryOutline => sceneryOutline;
        public float AirParticles => airParticles;
        public int MinVideoMemoryMb => minVideoMemoryMb;

        /// <summary>Part of the lines of the screen that the scene is drawn with.</summary>
        public float RenderScale(int screenLines) => maxLines <= 0 || screenLines <= maxLines ? 1f : (float)maxLines / screenLines;
    }

    /// <summary>The graphics levels that the player can choose, from the lightest.</summary>
    [CreateAssetMenu(menuName = "Arena/Qualità grafica", fileName = "QLT_Default")]
    public sealed class QualityData : DataDefinition
    {
        [SerializeField] private List<GraphicsLevel> levels = new List<GraphicsLevel>();

        public IReadOnlyList<GraphicsLevel> Levels => levels;

        /// <summary>Position of the level, or -1.</summary>
        public int IndexOf(string levelId) => levels.FindIndex(level => level.Id == levelId);

        /// <summary>Where the automatic quality begins: the best level for which there is enough video memory.</summary>
        public int IndexFor(int videoMemoryMb) => Math.Max(0, levels.FindLastIndex(level => level.MinVideoMemoryMb <= videoMemoryMb));

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(levels.Count > 0, name, "nessun livello di qualità");
            report.Require(levels.Select(level => level.Id).Distinct().Count() == levels.Count, name, "livelli duplicati");
            foreach (GraphicsLevel level in levels)
            {
                report.Require(new[] { 1, 2, 4, 8 }.Contains(level.MsaaSamples), name, $"{level.Id}: campioni non validi");
                report.Require(new[] { 256, 512, 1024, 2048, 4096, 8192 }.Contains(level.ShadowTexels), name, $"{level.Id}: mappa delle ombre non valida");
            }
            for (int index = 1; index < levels.Count; index++)
                report.Require(levels[index].MinVideoMemoryMb >= levels[index - 1].MinVideoMemoryMb, name, $"{levels[index].Id}: memoria video minore del livello precedente");
        }
    }
}
