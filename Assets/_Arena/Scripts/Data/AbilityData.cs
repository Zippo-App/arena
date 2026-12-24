using System.Collections.Generic;
using Arena.Core;
using UnityEngine;
using UnityEngine.Video;

namespace Arena.Data
{
    /// <summary>How an ability reaches the world.</summary>
    public enum AbilityDelivery
    {
        /// <summary>Costs and animation only.</summary>
        None = 0,
        /// <summary>Quick movement of the user.</summary>
        Dash = 1,
        /// <summary>Flies towards the crosshair and hits the first obstacle.</summary>
        Projectile = 2,
        /// <summary>Strikes the ground at the crosshair after a delay.</summary>
        Area = 3
    }

    [CreateAssetMenu(menuName = "Arena/Personaggi/Abilità", fileName = "ABL_Personaggio_Nuova")]
    public sealed class AbilityData : DataDefinition
    {
        [SerializeField] private CombatInput input;
        [SerializeField, TextArea] private string description;

        [Header("Tempi")]
        [Tooltip("Secondi tra il comando e il colpo.")]
        [SerializeField, Min(0)] private float windupSeconds = 0.15f;
        [Tooltip("Secondi dopo il colpo prima di poter agire di nuovo.")]
        [SerializeField, Min(0)] private float recoverySeconds = 0.3f;

        [Header("Effetto")]
        [SerializeField] private AbilityDelivery delivery;
        [SerializeField, Min(0)] private float damage;
        [Tooltip("Gittata del proiettile o dell'area, oppure distanza dello scatto.")]
        [SerializeField, Min(0)] private float rangeMeters = 28;
        [Tooltip("Raggio del proiettile o dell'area.")]
        [SerializeField, Min(0)] private float radiusMeters = 0.2f;
        [Tooltip("Velocità del proiettile o dello scatto.")]
        [SerializeField, Min(0)] private float metersPerSecond = 50;
        [Tooltip("Solo area: secondi tra la comparsa del segnale a terra e il danno.")]
        [SerializeField, Min(0)] private float impactDelaySeconds;
        [Tooltip("Proiettile o segnale dell'area. Se manca si usa un segnaposto.")]
        [SerializeField] private GameObject effectPrefab;
        [Tooltip("Effetti e proiettili da caricare prima che il match inizi.")]
        [SerializeField] private List<GameObject> preloadPrefabs = new List<GameObject>();

        [Header("Roster")]
        [SerializeField] private Sprite icon;
        [SerializeField] private VideoClip preview;

        public CombatInput Input => input;
        public string Description => description;
        public float WindupSeconds => windupSeconds;
        public float RecoverySeconds => recoverySeconds;
        public AbilityDelivery Delivery => delivery;
        public float Damage => damage;
        public float RangeMeters => rangeMeters;
        public float RadiusMeters => radiusMeters;
        public float MetersPerSecond => metersPerSecond;
        public float ImpactDelaySeconds => impactDelaySeconds;
        public GameObject EffectPrefab => effectPrefab;
        public IReadOnlyList<GameObject> PreloadPrefabs => preloadPrefabs;
        public Sprite Icon => icon;
        public VideoClip Preview => preview;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            bool moves = delivery == AbilityDelivery.Dash || delivery == AbilityDelivery.Projectile;
            report.Require(!moves || metersPerSecond > 0, name, "metersPerSecond deve essere maggiore di 0");
            report.Require(delivery == AbilityDelivery.None || rangeMeters > 0, name, "rangeMeters deve essere maggiore di 0");
            report.Require(delivery != AbilityDelivery.Area || radiusMeters > 0, name, "radiusMeters deve essere maggiore di 0");
            report.Expect(delivery != AbilityDelivery.None, name, "effetto da definire");
            report.Expect(!string.IsNullOrWhiteSpace(description), name, "descrizione da scrivere");
            report.Expect(preview != null, name, "video anteprima mancante");
        }
    }
}
