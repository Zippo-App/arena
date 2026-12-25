using System;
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
        Area = 3,
        /// <summary>Throws a pillar or a wall of the user that is still standing. The damage is dealt where it breaks.</summary>
        Structure = 4
    }

    public enum AreaShape
    {
        Circle = 0,
        /// <summary>Across the direction of the user, as wide as lengthMeters.</summary>
        Wall = 1,
        /// <summary>From the user towards the crosshair, as long as the range.</summary>
        Line = 2
    }

    public enum DashDirection
    {
        /// <summary>Where the user is moving, or forward when standing still.</summary>
        Movement = 0,
        Backward = 1
    }

    /// <summary>What happens to a target, besides the damage.</summary>
    [Serializable]
    public sealed class TargetEffect
    {
        [Tooltip("Accumuli dell'effetto di stato del personaggio lasciati sul bersaglio.")]
        [SerializeField, Min(0)] private int statusStacks;
        [Tooltip("Danno in più per ogni accumulo già presente, che viene consumato. Con 0 non consuma nulla.")]
        [SerializeField, Min(0)] private float damagePerConsumedStack;
        [Tooltip("Metri di spinta, in direzione opposta al colpo.")]
        [SerializeField, Min(0)] private float pushMeters;
        [Tooltip("Altezza a cui il bersaglio viene sollevato.")]
        [SerializeField, Min(0)] private float liftMeters;

        public int StatusStacks => statusStacks;
        public float DamagePerConsumedStack => damagePerConsumedStack;
        public float PushMeters => pushMeters;
        public float LiftMeters => liftMeters;
        public bool Moves => pushMeters > 0f || liftMeters > 0f;
    }

    /// <summary>What an area leaves on the ground after the strike.</summary>
    [Serializable]
    public sealed class LingeringArea
    {
        [Tooltip("Con 0 l'area sparisce subito dopo il colpo.")]
        [SerializeField, Min(0)] private float seconds;
        [Tooltip("Ogni quanti secondi colpisce chi sta dentro. Con 0 non colpisce.")]
        [SerializeField, Min(0)] private float tickSeconds;
        [SerializeField, Min(0)] private float tickDamage;
        [Tooltip("Danno a chi è dentro quando l'area finisce.")]
        [SerializeField, Min(0)] private float finalDamage;
        [Tooltip("Altezza dell'ostacolo solido. Con 0 non è solido. I colpi della squadra di chi lo crea passano attraverso.")]
        [SerializeField, Min(0)] private float blockHeightMeters;
        [Tooltip("Metà dello spessore dell'ostacolo solido.")]
        [SerializeField, Min(0)] private float blockRadiusMeters;
        [Tooltip("Finché dura distrugge i proiettili e le strutture scagliate dai nemici che entrano nel raggio.")]
        [SerializeField] private bool destroysProjectiles;

        public float Seconds => seconds;
        public float TickSeconds => tickSeconds;
        public float TickDamage => tickDamage;
        public float FinalDamage => finalDamage;
        public float BlockHeightMeters => blockHeightMeters;
        public float BlockRadiusMeters => blockRadiusMeters;
        public bool Blocks => blockHeightMeters > 0f;
        public bool DestroysProjectiles => destroysProjectiles;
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
        [Tooltip("Gittata del proiettile o dell'area, oppure distanza dello scatto. Un'area con 0 sta intorno a chi la usa e lo segue.")]
        [SerializeField, Min(0)] private float rangeMeters = 28;
        [Tooltip("Raggio del proiettile o dell'area.")]
        [SerializeField, Min(0)] private float radiusMeters = 0.2f;
        [Tooltip("Velocità del proiettile o dello scatto.")]
        [SerializeField, Min(0)] private float metersPerSecond = 50;
        [Tooltip("Solo area: secondi tra la comparsa del segnale a terra e il danno.")]
        [SerializeField, Min(0)] private float impactDelaySeconds;
        [SerializeField] private TargetEffect target = new TargetEffect();

        [Header("Area")]
        [SerializeField] private AreaShape shape;
        [Tooltip("Solo muro: larghezza.")]
        [SerializeField, Min(0)] private float lengthMeters;
        [SerializeField] private LingeringArea lingering = new LingeringArea();

        [Header("Proiettile")]
        [Tooltip("All'impatto colpisce tutti entro questo raggio. Con 0 colpisce solo chi tocca.")]
        [SerializeField, Min(0)] private float explosionRadiusMeters;
        [Tooltip("Attraversa i nemici e torna a chi l'ha lanciato, colpendo sia all'andata sia al ritorno.")]
        [SerializeField] private bool returns;

        [Header("Scatto")]
        [SerializeField] private DashDirection dashDirection;

        [Header("Aspetto, prefab di 1 metro scalati alle misure dell'abilità")]
        [Tooltip("Proiettile o segnale dell'area. Se manca si usa un segnaposto.")]
        [SerializeField] private GameObject effectPrefab;
        [Tooltip("Compare per un momento quando il colpo arriva.")]
        [SerializeField] private GameObject impactPrefab;
        [Tooltip("Quello che resta a terra. Se manca resta il segnale dell'area.")]
        [SerializeField] private GameObject lingeringPrefab;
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
        public TargetEffect Target => target;
        public AreaShape Shape => shape;
        public float LengthMeters => lengthMeters;
        public LingeringArea Lingering => lingering;
        public float ExplosionRadiusMeters => explosionRadiusMeters;
        public bool Returns => returns;
        public DashDirection DashDirection => dashDirection;
        public GameObject EffectPrefab => effectPrefab;
        public GameObject ImpactPrefab => impactPrefab;
        public GameObject LingeringPrefab => lingeringPrefab;
        /// <summary>Everything that has to be ready before the match starts.</summary>
        public IEnumerable<GameObject> AllPrefabs
        {
            get
            {
                if (impactPrefab != null) yield return impactPrefab;
                if (lingeringPrefab != null) yield return lingeringPrefab;
                foreach (GameObject prefab in preloadPrefabs)
                    if (prefab != null) yield return prefab;
            }
        }
        /// <summary>An area without a range stays around who uses it, instead of going where they aim.</summary>
        public bool IsAroundUser => delivery == AbilityDelivery.Area && shape == AreaShape.Circle && rangeMeters <= 0f;
        public Sprite Icon => icon;
        public VideoClip Preview => preview;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            bool moves = delivery == AbilityDelivery.Dash || delivery == AbilityDelivery.Projectile || delivery == AbilityDelivery.Structure;
            report.Require(!moves || metersPerSecond > 0, name, "metersPerSecond deve essere maggiore di 0");
            report.Require(delivery == AbilityDelivery.None || rangeMeters > 0 || IsAroundUser, name, "rangeMeters deve essere maggiore di 0");
            report.Require(delivery != AbilityDelivery.Area || radiusMeters > 0, name, "radiusMeters deve essere maggiore di 0");
            report.Require(shape != AreaShape.Wall || lengthMeters > 0, name, "lengthMeters deve essere maggiore di 0");
            report.Require(lingering.TickDamage <= 0 || lingering.TickSeconds > 0, name, "tickSeconds deve essere maggiore di 0");
            report.Require(!lingering.Blocks || lingering.BlockRadiusMeters > 0, name, "blockRadiusMeters deve essere maggiore di 0");
            report.Require(!lingering.DestroysProjectiles || lingering.Seconds > 0, name, "per distruggere i proiettili l'area deve durare");
            report.Expect(delivery != AbilityDelivery.None, name, "effetto da definire");
            report.Expect(!string.IsNullOrWhiteSpace(description), name, "descrizione da scrivere");
            // It is part of the heavy attack, which has its own video.
            report.Expect(preview != null || delivery == AbilityDelivery.Structure, name, "video anteprima mancante");
        }
    }
}
