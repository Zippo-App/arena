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
        [SerializeField, Range(0.5f, 1)] private float renderScale = 1;
        [SerializeField, Min(10)] private float shadowMeters = 60;
        [Tooltip("Quanta polvere e quante foglie, da 0 a 1.")]
        [SerializeField, Range(0, 1)] private float airParticles = 1;

        public string Id => id;
        public int MsaaSamples => msaaSamples;
        public float RenderScale => renderScale;
        public float ShadowMeters => shadowMeters;
        public float AirParticles => airParticles;
    }

    /// <summary>The graphics levels that the player can choose.</summary>
    [CreateAssetMenu(menuName = "Arena/Qualità grafica", fileName = "QLT_Default")]
    public sealed class QualityData : DataDefinition
    {
        [SerializeField] private List<GraphicsLevel> levels = new List<GraphicsLevel>();

        public IReadOnlyList<GraphicsLevel> Levels => levels;

        public GraphicsLevel Find(string levelId) => levels.Find(level => level.Id == levelId) ?? levels[0];

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(levels.Count > 0, name, "nessun livello di qualità");
            report.Require(levels.Select(level => level.Id).Distinct().Count() == levels.Count, name, "livelli duplicati");
            foreach (GraphicsLevel level in levels)
                report.Require(new[] { 1, 2, 4, 8 }.Contains(level.MsaaSamples), name, $"{level.Id}: campioni non validi");
        }
    }
}
