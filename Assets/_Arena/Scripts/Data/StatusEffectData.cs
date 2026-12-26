using System.IO;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>A mark left on the target, such as Bruciatura, or on the ground, such as Crepa.</summary>
    [CreateAssetMenu(menuName = "Arena/Personaggi/Effetto di stato", fileName = "STS_Nuovo")]
    public sealed class StatusEffectData : DataDefinition
    {
        [SerializeField, TextArea] private string description;
        [Tooltip("Secondi dall'ultimo accumulo ricevuto. Se gli accumuli si tolgono uno alla volta, ogni quanti secondi se ne toglie uno.")]
        [SerializeField, Min(0.1f)] private float durationSeconds = 5;
        [SerializeField, Min(1)] private int maxStacks = 3;
        [Tooltip("Gli accumuli si tolgono uno alla volta, e uno nuovo non fa ripartire il tempo. Altrimenti finiscono tutti insieme.")]
        [SerializeField] private bool losesOneStackAtATime;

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

        [Tooltip("Finché dura non ci si muove e non si agisce. Interrompe il gesto in corso.")]
        [SerializeField] private bool stuns;

        [Header("In volo")]
        [Tooltip("Dura finché non si tocca terra. Lo riceve chi viene sollevato da un'abilità che lo lascia, e il personaggio stesso quando è in volo.")]
        [SerializeField] private bool marksAirborne;
        [Tooltip("Percentuale di velocità di discesa persa da chi viene sollevato. Non vale per il personaggio stesso.")]
        [SerializeField, Range(0, 90)] private float fallSlowPercent;

        [Header("Aspetto")]
        [SerializeField] private Sprite icon;
        [Tooltip("Sul personaggio, oppure a terra e largo 1 metro se il segno resta a terra.")]
        [SerializeField] private GameObject vfxPrefab;

        [Header("Roster")]
        [Tooltip("Nome del file in Assets/StreamingAssets/Previews. Solo per l'effetto principale di un personaggio.")]
        [SerializeField] private string previewFile;

        public string Description => description;
        public float DurationSeconds => durationSeconds;
        public int MaxStacks => maxStacks;
        public bool LosesOneStackAtATime => losesOneStackAtATime;
        public float GroundSeconds => groundSeconds;
        public float GroundRadiusMeters => groundRadiusMeters;
        /// <summary>It marks a place instead of a fighter.</summary>
        public bool IsOnGround => groundSeconds > 0f;
        public float DamagePerSecond => damagePerSecond;
        public float ExtraDamagePercent => extraDamagePercent;
        public float SlowPercent => slowPercent;
        public bool Stuns => stuns;
        public bool MarksAirborne => marksAirborne;
        public float FallSlowPercent => fallSlowPercent;
        public Sprite Icon => icon;
        public GameObject VfxPrefab => vfxPrefab;
        /// <summary>Full path of the video, or null.</summary>
        public string PreviewPath =>
            string.IsNullOrEmpty(previewFile) ? null : Path.Combine(Application.streamingAssetsPath, "Previews", previewFile);

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(slowPercent * maxStacks < 100f, name, "con tutti gli accumuli il bersaglio resterebbe fermo");
            report.Require(!IsOnGround || groundRadiusMeters > 0f, name, "groundRadiusMeters deve essere maggiore di 0");
            report.Require(!marksAirborne || !IsOnGround, name, "uno stato di chi vola non può restare a terra");
            report.Expect(!string.IsNullOrWhiteSpace(description), name, "descrizione da scrivere");
            // The Roster shows only the main effect of each character, and none of them stuns.
            report.Expect(PreviewPath != null || stuns, name, "video anteprima mancante");
            report.Require(PreviewPath == null || File.Exists(PreviewPath), name, $"il video {previewFile} non esiste");
            report.Expect(vfxPrefab != null || stuns, name, "effetto visivo mancante");
        }
    }
}
