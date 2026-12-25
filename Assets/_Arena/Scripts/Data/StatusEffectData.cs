using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>A mark left on the target, such as Bruciatura, or on the ground, such as Crepa.</summary>
    [CreateAssetMenu(menuName = "Arena/Personaggi/Effetto di stato", fileName = "STS_Nuovo")]
    public sealed class StatusEffectData : DataDefinition
    {
        [SerializeField, TextArea] private string description;
        [Tooltip("Secondi dall'ultimo accumulo ricevuto.")]
        [SerializeField, Min(0.1f)] private float durationSeconds = 5;
        [SerializeField, Min(1)] private int maxStacks = 3;

        [Header("A terra")]
        [Tooltip("Se maggiore di 0 il segno resta a terra dove arriva il colpo, per questi secondi, e agisce solo su chi ci sta sopra.")]
        [SerializeField, Min(0)] private float groundSeconds;
        [SerializeField, Min(0)] private float groundRadiusMeters = 1.5f;

        [Header("Effetto di ogni accumulo")]
        [SerializeField, Min(0)] private float damagePerSecond;
        [Tooltip("Percentuale di danno subito in più, da qualsiasi fonte.")]
        [SerializeField, Min(0)] private float extraDamagePercent;
        [Tooltip("Percentuale di velocità di movimento persa.")]
        [SerializeField, Range(0, 100)] private float slowPercent;

        [Header("Aspetto")]
        [SerializeField] private Sprite icon;
        [Tooltip("Sul personaggio, oppure a terra e largo 1 metro se il segno resta a terra.")]
        [SerializeField] private GameObject vfxPrefab;

        public string Description => description;
        public float DurationSeconds => durationSeconds;
        public int MaxStacks => maxStacks;
        public float GroundSeconds => groundSeconds;
        public float GroundRadiusMeters => groundRadiusMeters;
        /// <summary>It marks a place instead of a fighter.</summary>
        public bool IsOnGround => groundSeconds > 0f;
        public float DamagePerSecond => damagePerSecond;
        public float ExtraDamagePercent => extraDamagePercent;
        public float SlowPercent => slowPercent;
        public Sprite Icon => icon;
        public GameObject VfxPrefab => vfxPrefab;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(slowPercent * maxStacks < 100f, name, "con tutti gli accumuli il bersaglio resterebbe fermo");
            report.Require(!IsOnGround || groundRadiusMeters > 0f, name, "groundRadiusMeters deve essere maggiore di 0");
            report.Expect(!string.IsNullOrWhiteSpace(description), name, "descrizione da scrivere");
            report.Expect(vfxPrefab != null, name, "effetto visivo mancante");
        }
    }
}
