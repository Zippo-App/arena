using System;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>Small things that float in the air of an arena: dust in the light, falling leaves.</summary>
    [Serializable]
    public sealed class AirParticles
    {
        [Tooltip("Con 0 non c'è niente nell'aria.")]
        [SerializeField, Min(0)] private int count;
        [SerializeField] private Color color = Color.white;
        [Tooltip("Brillano come le luci dell'arena, senza contorno.")]
        [SerializeField] private bool glows;
        [Tooltip("Misura in metri, dal più piccolo al più grande.")]
        [SerializeField] private Vector2 sizeMeters = new Vector2(0.02f, 0.05f);
        [SerializeField, Min(1)] private float lifeSeconds = 8;
        [Tooltip("Direzione e velocità in metri al secondo.")]
        [SerializeField] private Vector3 drift = new Vector3(0.3f, 0.05f, 0.2f);

        public int Count => count;
        public Color Color => color;
        public bool Glows => glows;
        public Vector2 SizeMeters => sizeMeters;
        public float LifeSeconds => lifeSeconds;
        public Vector3 Drift => drift;
    }

    /// <summary>
    /// The look of an arena: what the camera adds to the scene. Sun, sky and fog are in the scene itself,
    /// so they can also be seen while editing it.
    /// </summary>
    [CreateAssetMenu(menuName = "Arena/Aspetto dell'arena", fileName = "LOK_Nuovo")]
    public sealed class LookData : DataDefinition
    {
        [Header("Luce")]
        [Tooltip("Luce che il terreno al sole rimanda verso l'alto.")]
        [SerializeField] private Color bounceColor = new Color(0.8f, 0.68f, 0.6f);
        [Tooltip("Quanto le nuvole scuriscono il terreno.")]
        [SerializeField, Range(0, 1)] private float cloudShadowStrength = 0.5f;
        [Tooltip("Più è alto, meno nuvole ci sono.")]
        [SerializeField, Range(0, 1)] private float cloudShadowThreshold = 0.6f;

        [Header("Bagliore")]
        [SerializeField, Min(0)] private float bloomThreshold = 1.05f;
        [SerializeField, Min(0)] private float bloomIntensity = 0.55f;
        [SerializeField, Range(0, 1)] private float bloomScatter = 0.7f;

        [Header("Colore")]
        [SerializeField] private float exposure;
        [SerializeField, Range(-100, 100)] private float contrast = 20;
        [SerializeField, Range(-100, 100)] private float saturation = 24;
        [Tooltip("Con il grigio medio non cambia niente.")]
        [SerializeField] private Color shadowTone = new Color(0.44f, 0.47f, 0.58f);
        [SerializeField] private Color highlightTone = new Color(0.56f, 0.52f, 0.45f);
        [SerializeField, Range(0, 1)] private float vignette = 0.24f;

        [Header("Aria")]
        [SerializeField] private Material airMaterial;
        [SerializeField] private AirParticles[] air = Array.Empty<AirParticles>();

        public Color BounceColor => bounceColor;
        public float CloudShadowStrength => cloudShadowStrength;
        public float CloudShadowThreshold => cloudShadowThreshold;
        public float BloomThreshold => bloomThreshold;
        public float BloomIntensity => bloomIntensity;
        public float BloomScatter => bloomScatter;
        public float Exposure => exposure;
        public float Contrast => contrast;
        public float Saturation => saturation;
        public Color ShadowTone => shadowTone;
        public Color HighlightTone => highlightTone;
        public float Vignette => vignette;
        public Material AirMaterial => airMaterial;
        public AirParticles[] Air => air;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(air.Length == 0 || airMaterial != null, name, "manca il materiale per l'aria");
        }
    }
}
