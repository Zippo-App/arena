using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    public enum HitReaction
    {
        /// <summary>Only a small movement of the chest.</summary>
        None = 0,
        Light = 1,
        Heavy = 2
    }

    /// <summary>What everybody sees and feels when a hit of at least this damage lands.</summary>
    [Serializable]
    public sealed class HitFeel
    {
        [SerializeField, Min(0)] private float minDamage;
        [Tooltip("Scossa della camera di chi subisce, da 0 a 1.")]
        [SerializeField, Range(0, 1)] private float shakeTaken;
        [Tooltip("Scossa della camera di chi colpisce, da 0 a 1.")]
        [SerializeField, Range(0, 1)] private float shakeDealt;
        [Tooltip("Il modello colpito si ferma per un istante. Il match non si ferma.")]
        [SerializeField, Range(0, 0.15f)] private float freezeSeconds;
        [SerializeField, Range(0, 0.3f)] private float flashSeconds;
        [Tooltip("Quanto il modello si sposta per il contraccolpo, in metri.")]
        [SerializeField, Range(0, 0.5f)] private float recoilMeters;

        [Tooltip("Gesto di chi subisce. Non interrompe mai le sue azioni.")]
        [SerializeField] private HitReaction reaction;

        public float MinDamage => minDamage;
        public float ShakeTaken => shakeTaken;
        public float ShakeDealt => shakeDealt;
        public float FreezeSeconds => freezeSeconds;
        public float FlashSeconds => flashSeconds;
        public float RecoilMeters => recoilMeters;
        public HitReaction Reaction => reaction;
    }

    /// <summary>
    /// How the match feels: camera shake, reactions to hits, lights of the abilities, start and end.
    /// It never changes a rule: with every value at zero the match has the same result.
    /// </summary>
    [CreateAssetMenu(menuName = "Arena/Impatto", fileName = "FEL_Default")]
    public sealed class FeelData : DataDefinition
    {
        [Header("Colpi, dal più debole al più forte")]
        [SerializeField] private List<HitFeel> hits = new List<HitFeel>();

        [Header("Scossa della camera")]
        [Tooltip("Quanta scossa si perde al secondo.")]
        [SerializeField, Min(0.1f)] private float shakeDecay = 1.5f;
        [SerializeField, Min(0)] private float shakeMeters = 0.16f;
        [SerializeField, Min(0)] private float shakeDegrees = 2.2f;
        [SerializeField, Min(1)] private float shakePerSecond = 22;
        [Tooltip("Scossa di un'esplosione molto vicina.")]
        [SerializeField, Range(0, 1)] private float explosionShake = 0.45f;
        [SerializeField, Min(1)] private float explosionShakeMeters = 16;

        [Header("Campo visivo")]
        [Tooltip("Gradi in più durante uno scatto.")]
        [SerializeField, Min(0)] private float dashFov = 9;
        [Tooltip("Gradi in meno quando parte un attacco pesante o l'Ultimate.")]
        [SerializeField, Min(0)] private float heavyFov = 4;
        [SerializeField, Min(0.1f)] private float fovReturnPerSecond = 6;

        [Header("Luci delle abilità")]
        [Tooltip("Al massimo 8, il limite della pipeline per ogni oggetto.")]
        [SerializeField, Range(0, 8)] private int maxLights = 8;
        [SerializeField, Min(0)] private float lightIntensity = 5;
        [Tooltip("Raggio minimo e massimo in metri. In mezzo dipende dalla misura dell'abilità.")]
        [SerializeField] private Vector2 lightRange = new Vector2(4, 11);
        [SerializeField, Min(1)] private float impactLightBoost = 3;
        [SerializeField, Min(0.05f)] private float impactLightSeconds = 0.45f;

        [Header("Passi")]
        [SerializeField, Min(0.5f)] private float strideMeters = 2.1f;
        [Tooltip("Velocità di caduta da cui l'atterraggio alza polvere.")]
        [SerializeField, Min(0)] private float hardLandingSpeed = 5;

        [Header("Nemici")]
        [Tooltip("Shader dei nemici: aggiunge una linea attorno alla figura.")]
        [SerializeField] private Shader enemyShader;
        [Tooltip("Colore di quella linea.")]
        [SerializeField] private Color enemyOutlineColor = new Color(0.95f, 0.13f, 0.09f);
        [Tooltip("Spessore per ogni metro di distanza. Il contorno a inchiostro vale 0,0021.")]
        [SerializeField, Range(0, 0.01f)] private float enemyOutlineWidth = 0.0018f;

        [Header("Fine del match")]
        [SerializeField, Range(0.05f, 1)] private float endTimeScale = 0.3f;
        [Tooltip("Durata reale del rallentatore.")]
        [SerializeField, Min(0)] private float endSlowSeconds = 1.4f;

        public IReadOnlyList<HitFeel> Hits => hits;
        public float ShakeDecay => shakeDecay;
        public float ShakeMeters => shakeMeters;
        public float ShakeDegrees => shakeDegrees;
        public float ShakePerSecond => shakePerSecond;
        public float ExplosionShake => explosionShake;
        public float ExplosionShakeMeters => explosionShakeMeters;
        public float DashFov => dashFov;
        public float HeavyFov => heavyFov;
        public float FovReturnPerSecond => fovReturnPerSecond;
        public int MaxLights => maxLights;
        public float LightIntensity => lightIntensity;
        public Vector2 LightRange => lightRange;
        public float ImpactLightBoost => impactLightBoost;
        public float ImpactLightSeconds => impactLightSeconds;
        public float StrideMeters => strideMeters;
        public float HardLandingSpeed => hardLandingSpeed;
        public Shader EnemyShader => enemyShader;
        public Color EnemyOutlineColor => enemyOutlineColor;
        public float EnemyOutlineWidth => enemyOutlineWidth;
        public float EndTimeScale => endTimeScale;
        public float EndSlowSeconds => endSlowSeconds;

        /// <summary>The strongest reaction that this damage reaches.</summary>
        public HitFeel For(float damage)
        {
            HitFeel best = hits[0];
            foreach (HitFeel hit in hits)
                if (damage >= hit.MinDamage) best = hit;
            return best;
        }

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(hits.Count > 0 && hits[0].MinDamage <= 0f, name, "la prima reazione deve partire da 0 danni");
            report.Require(enemyShader != null, name, "manca lo shader dei nemici");
            report.Require(
                hits.Zip(hits.Skip(1), (first, second) => first.MinDamage < second.MinDamage).All(ordered => ordered),
                name, "le reazioni devono andare dalla più debole alla più forte");
        }
    }
}
