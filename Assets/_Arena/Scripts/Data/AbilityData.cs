using System;
using System.Collections.Generic;
using System.IO;
using Arena.Core;
using UnityEngine;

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
        Structure = 4,
        /// <summary>The user leaps during the windup, then dives towards the crosshair. It strikes around the place of the contact.</summary>
        Dive = 5,
        /// <summary>A front as wide as lengthMeters that runs along the ground from the user. It hits each enemy once and can carry them along.</summary>
        Wave = 6
    }

    public enum AreaShape
    {
        Circle = 0,
        /// <summary>Across the direction of the user, as wide as lengthMeters.</summary>
        Wall = 1,
        /// <summary>From the user towards the crosshair, as long as the range.</summary>
        Line = 2,
        /// <summary>Two walls that cross in the middle, each as wide as lengthMeters.</summary>
        Cross = 3,
        /// <summary>Two walls that rise at the sides of the aimed point and close on it, as long as lengthMeters.</summary>
        ClosingWalls = 4,
        /// <summary>From the user towards the crosshair, as long as the range and wider and wider. Obstacles cover from it.</summary>
        Cone = 5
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
        [Tooltip("Metri di spinta, in direzione opposta al colpo. Un'onda trascina con sé fino a questi metri, nel verso in cui va.")]
        [SerializeField, Min(0)] private float pushMeters;
        [Tooltip("Altezza a cui il bersaglio viene sollevato.")]
        [SerializeField, Min(0)] private float liftMeters;
        [Tooltip("Danno a chi è già In Aria, al posto di quello normale. Invece di essere sollevato viene schiantato a terra. Con 0 non fa differenza.")]
        [SerializeField, Min(0)] private float airborneDamage;

        public int StatusStacks => statusStacks;
        public float DamagePerConsumedStack => damagePerConsumedStack;
        public float PushMeters => pushMeters;
        public float LiftMeters => liftMeters;
        public float AirborneDamage => airborneDamage;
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
        [Tooltip("Lascia l'effetto di stato solo al primo contatto con ogni nemico, non a ogni colpo.")]
        [SerializeField] private bool leavesStatusOnce;
        [Tooltip("Finché dura rimanda indietro i proiettili di MS e MD nemici che entrano nel raggio. Tornano verso chi li ha lanciati.")]
        [SerializeField] private bool reflectsProjectiles;
        [Tooltip("Insegue il nemico più vicino a questa velocità. Con 0 resta ferma.")]
        [SerializeField, Min(0)] private float pursuitMetersPerSecond;
        [Tooltip("Anche i colpi ripetuti spingono e sollevano.")]
        [SerializeField] private bool ticksMoveTargets;
        [Tooltip("Chi è preso dal primo colpo viene attirato al centro a questa velocità finché l'area dura. Spinta e sollevamento arrivano solo con l'esplosione finale.")]
        [SerializeField, Min(0)] private float pullMetersPerSecond;

        [Tooltip("Finché dura, chi l'ha creata recupera Vita pari a questa percentuale di tutto il danno che infligge.")]
        [SerializeField, Range(0, 100)] private float healPercent;

        public float Seconds => seconds;
        public float TickSeconds => tickSeconds;
        public float TickDamage => tickDamage;
        public float FinalDamage => finalDamage;
        public float BlockHeightMeters => blockHeightMeters;
        public float BlockRadiusMeters => blockRadiusMeters;
        public bool Blocks => blockHeightMeters > 0f;
        public bool DestroysProjectiles => destroysProjectiles;
        public bool LeavesStatusOnce => leavesStatusOnce;
        public bool ReflectsProjectiles => reflectsProjectiles;
        public float PursuitMetersPerSecond => pursuitMetersPerSecond;
        public bool TicksMoveTargets => ticksMoveTargets;
        public float PullMetersPerSecond => pullMetersPerSecond;
        public float HealPercent => healPercent;
    }

    /// <summary>What a projectile leaves on the enemy it hits. It follows them, and nothing takes it away before the end.</summary>
    [Serializable]
    public sealed class AttachedEffect
    {
        [Tooltip("Con 0 il proiettile non lascia nulla su chi colpisce.")]
        [SerializeField, Min(0)] private float seconds;
        [Tooltip("Ogni quanti secondi fa danno. Con 0 non fa danno finché dura.")]
        [SerializeField, Min(0)] private float tickSeconds;
        [SerializeField, Min(0)] private float tickDamage;
        [Tooltip("Danno quando finisce.")]
        [SerializeField, Min(0)] private float finalDamage;
        [Tooltip("Lascia lo stordimento del personaggio.")]
        [SerializeField] private bool stuns;
        [Tooltip("Il prefab, lungo 1 metro, va da chi ha colpito al bersaglio. Altrimenti sta sul bersaglio.")]
        [SerializeField] private bool linksToUser;
        [SerializeField] private GameObject prefab;
        [Tooltip("Compare per un momento quando finisce. Facoltativo.")]
        [SerializeField] private GameObject endPrefab;

        public float Seconds => seconds;
        public float TickSeconds => tickSeconds;
        public float TickDamage => tickDamage;
        public float FinalDamage => finalDamage;
        public bool Stuns => stuns;
        public bool LinksToUser => linksToUser;
        public GameObject Prefab => prefab;
        public GameObject EndPrefab => endPrefab;
        public bool Exists => seconds > 0f;
    }

    /// <summary>One command that shoots several projectiles, one after the other.</summary>
    [Serializable]
    public sealed class Salvo
    {
        [SerializeField, Min(1)] private int count = 1;
        [SerializeField, Min(0)] private float secondsBetween;
        [Tooltip("Apertura a ventaglio tra un proiettile e il successivo.")]
        [SerializeField, Range(0, 45)] private float spreadDegrees;

        public int Count => count;
        public float SecondsBetween => secondsBetween;

        /// <summary>How much a shot turns from the aim. The fan is centered on it.</summary>
        public float DegreesOf(int shot) => (shot - (count - 1) / 2f) * spreadDegrees;
    }

    /// <summary>What a dash leaves on its way. Who steps on it gets the stacks of the ability, once for each dash.</summary>
    [Serializable]
    public sealed class DashTrail
    {
        [Tooltip("Con 0 lo scatto non lascia nulla.")]
        [SerializeField, Min(0)] private float seconds;
        [SerializeField, Min(0)] private float radiusMeters = 0.6f;
        [Tooltip("Largo 1 metro: ripetuto lungo il percorso.")]
        [SerializeField] private GameObject prefab;
        [Tooltip("Resta all'altezza di chi scatta e guarda dove va. Altrimenti sta a terra, girato a caso.")]
        [SerializeField] private bool followsDash;

        public float Seconds => seconds;
        public float RadiusMeters => radiusMeters;
        public GameObject Prefab => prefab;
        public bool FollowsDash => followsDash;
        public bool Exists => seconds > 0f;
    }

    /// <summary>The walls of <see cref="AreaShape.ClosingWalls"/>. They close after impactDelaySeconds.</summary>
    [Serializable]
    public sealed class ClosingWallsShape
    {
        [Tooltip("Distanza di ogni parete dal punto mirato.")]
        [SerializeField, Min(0)] private float distanceMeters;
        [Tooltip("Durata della chiusura, dal primo movimento allo schianto.")]
        [SerializeField, Min(0)] private float closingSeconds = 0.25f;
        [SerializeField, Min(0)] private float heightMeters = 4;
        [SerializeField, Min(0)] private float thicknessMeters = 1;

        public float DistanceMeters => distanceMeters;
        public float ClosingSeconds => closingSeconds;
        public float HeightMeters => heightMeters;
        public float ThicknessMeters => thicknessMeters;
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
        [Tooltip("Solo muri e onde: larghezza di ognuno.")]
        [SerializeField, Min(0)] private float lengthMeters;
        [Tooltip("Solo cono: apertura in gradi. Il raggio è la metà della larghezza alla partenza.")]
        [SerializeField, Range(0, 120)] private float coneDegrees;
        [Tooltip("Differenza di altezza entro cui colpisce. Con 0 vale quella comune, 3 metri. L'esplosione finale usa sempre almeno quella comune.")]
        [SerializeField, Min(0)] private float heightMeters;
        [SerializeField] private ClosingWallsShape closingWalls = new ClosingWallsShape();
        [SerializeField] private LingeringArea lingering = new LingeringArea();

        [Header("Proiettile")]
        [Tooltip("All'impatto colpisce tutti entro questo raggio. Con 0 colpisce solo chi tocca.")]
        [SerializeField, Min(0)] private float explosionRadiusMeters;
        [Tooltip("Attraversa i nemici e torna a chi l'ha lanciato, colpendo sia all'andata sia al ritorno. Un'onda colpisce una volta sola e trascina solo al ritorno.")]
        [SerializeField] private bool returns;
        [Tooltip("Insegue il nemico più vicino girando al massimo di questi gradi al secondo. Con 0 va dritto.")]
        [SerializeField, Min(0)] private float homingDegreesPerSecond;
        [Tooltip("Dopo ogni nemico colpito rimbalza su un altro vicino, al massimo queste volte.")]
        [SerializeField, Min(0)] private int bounces;
        [Tooltip("Distanza massima tra un nemico e il successivo.")]
        [SerializeField, Min(0)] private float bounceMeters;
        [SerializeField] private Salvo salvo = new Salvo();
        [SerializeField] private AttachedEffect attached = new AttachedEffect();

        [Header("Scatto")]
        [SerializeField] private DashDirection dashDirection;
        [Tooltip("Passa sotto terra: durante lo scatto i colpi non lo raggiungono.")]
        [SerializeField] private bool isUnderground;
        [Tooltip("Metri dello scatto che comincia in volo. Resta alla stessa altezza e alla fine salta di nuovo con una capriola. Con 0 in volo è uguale a terra.")]
        [SerializeField, Min(0)] private float airRangeMeters;
        [Tooltip("Altezza del salto alla fine dello scatto in volo.")]
        [SerializeField, Min(0)] private float airJumpMeters;
        [SerializeField] private DashTrail trail = new DashTrail();

        [Header("Picchiata")]
        [Tooltip("Altezza del salto durante la preparazione.")]
        [SerializeField, Min(0)] private float leapMeters;
        [Tooltip("Secondi per arrivare in alto. Il resto della preparazione si passa fermi in aria.")]
        [SerializeField, Min(0)] private float leapSeconds = 0.3f;
        [Tooltip("Distanza da un nemico a cui la picchiata lo colpisce.")]
        [SerializeField, Min(0)] private float contactMeters = 1.2f;

        [Header("Aspetto, prefab di 1 metro scalati alle misure dell'abilità")]
        [Tooltip("Intorno a chi usa l'abilità durante la preparazione. Facoltativo.")]
        [SerializeField] private GameObject chargePrefab;
        [Tooltip("Proiettile o segnale dell'area. Se manca si usa un segnaposto.")]
        [SerializeField] private GameObject effectPrefab;
        [Tooltip("Compare per un momento quando il colpo arriva.")]
        [SerializeField] private GameObject impactPrefab;
        [Tooltip("Al posto del precedente quando schianta a terra chi è In Aria. Facoltativo.")]
        [SerializeField] private GameObject slamPrefab;
        [Tooltip("Quello che resta a terra. Se manca resta il segnale dell'area.")]
        [SerializeField] private GameObject lingeringPrefab;
        [Tooltip("Effetti e proiettili da caricare prima che il match inizi.")]
        [SerializeField] private List<GameObject> preloadPrefabs = new List<GameObject>();

        [Header("Roster")]
        [SerializeField] private Sprite icon;
        [Tooltip("Nome del file in Assets/StreamingAssets/Previews. I video restano file separati, così un aggiornamento scarica solo quelli cambiati.")]
        [SerializeField] private string previewFile;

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
        public float ConeDegrees => coneDegrees;
        public float HeightMeters => heightMeters;
        public LingeringArea Lingering => lingering;
        public float ExplosionRadiusMeters => explosionRadiusMeters;
        public bool Returns => returns;
        public float HomingDegreesPerSecond => homingDegreesPerSecond;
        public int Bounces => bounces;
        public float BounceMeters => bounceMeters;
        public Salvo Salvo => salvo;
        public AttachedEffect Attached => attached;
        public ClosingWallsShape ClosingWalls => closingWalls;
        public DashDirection DashDirection => dashDirection;
        public bool IsUnderground => isUnderground;
        public float AirJumpMeters => airJumpMeters;
        /// <summary>A dash that starts in the air is another one, and ends with a jump.</summary>
        public bool HasAirDash => airRangeMeters > 0f;
        public float DashMeters(bool startsInAir) => startsInAir && HasAirDash ? airRangeMeters : rangeMeters;
        public DashTrail Trail => trail;
        public float LeapMeters => leapMeters;
        public float LeapSeconds => leapSeconds;
        public float ContactMeters => contactMeters;
        public GameObject ChargePrefab => chargePrefab;
        public GameObject EffectPrefab => effectPrefab;
        public GameObject ImpactPrefab => impactPrefab;
        /// <summary>What is seen instead of the impact when it slams somebody to the ground.</summary>
        public GameObject SlamPrefab => slamPrefab != null ? slamPrefab : impactPrefab;
        public GameObject LingeringPrefab => lingeringPrefab;
        /// <summary>Everything that has to be ready before the match starts.</summary>
        public IEnumerable<GameObject> AllPrefabs
        {
            get
            {
                if (impactPrefab != null) yield return impactPrefab;
                if (slamPrefab != null) yield return slamPrefab;
                if (lingeringPrefab != null) yield return lingeringPrefab;
                if (chargePrefab != null) yield return chargePrefab;
                if (trail.Prefab != null) yield return trail.Prefab;
                if (attached.Prefab != null) yield return attached.Prefab;
                if (attached.EndPrefab != null) yield return attached.EndPrefab;
                foreach (GameObject prefab in preloadPrefabs)
                    if (prefab != null) yield return prefab;
            }
        }
        /// <summary>An area without a range stays around who uses it, instead of going where they aim.</summary>
        public bool IsAroundUser => delivery == AbilityDelivery.Area && shape == AreaShape.Circle && rangeMeters <= 0f;
        public Sprite Icon => icon;
        /// <summary>Full path of the video, or null.</summary>
        public string PreviewPath =>
            string.IsNullOrEmpty(previewFile) ? null : Path.Combine(Application.streamingAssetsPath, "Previews", previewFile);

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            bool moves = delivery == AbilityDelivery.Dash || delivery == AbilityDelivery.Projectile || delivery == AbilityDelivery.Structure
                || delivery == AbilityDelivery.Dive || delivery == AbilityDelivery.Wave;
            report.Require(!moves || metersPerSecond > 0, name, "metersPerSecond deve essere maggiore di 0");
            report.Require(delivery == AbilityDelivery.None || rangeMeters > 0 || IsAroundUser, name, "rangeMeters deve essere maggiore di 0");
            report.Require((delivery != AbilityDelivery.Area && delivery != AbilityDelivery.Dive) || radiusMeters > 0, name, "radiusMeters deve essere maggiore di 0");
            bool hasLength = shape == AreaShape.Wall || shape == AreaShape.Cross || shape == AreaShape.ClosingWalls;
            report.Require(!hasLength || lengthMeters > 0, name, "lengthMeters deve essere maggiore di 0");
            report.Require(lingering.TickDamage <= 0 || lingering.TickSeconds > 0, name, "tickSeconds deve essere maggiore di 0");
            report.Require(!lingering.Blocks || lingering.BlockRadiusMeters > 0, name, "blockRadiusMeters deve essere maggiore di 0");
            report.Require(!lingering.DestroysProjectiles || lingering.Seconds > 0, name, "per distruggere i proiettili l'area deve durare");
            report.Require(shape != AreaShape.ClosingWalls || (closingWalls.DistanceMeters > 0 && closingWalls.ClosingSeconds > 0), name,
                "le pareti devono avere distanza e durata della chiusura");
            report.Require(shape != AreaShape.Cone || coneDegrees > 0, name, "coneDegrees deve essere maggiore di 0");
            report.Require(delivery != AbilityDelivery.Wave || (shape == AreaShape.Wall && radiusMeters > 0), name,
                "un'onda deve avere forma Wall e radiusMeters maggiore di 0");
            report.Require(!attached.Exists || delivery == AbilityDelivery.Projectile, name, "solo un proiettile può restare su chi colpisce");
            report.Require(!attached.Exists || attached.Prefab != null, name, "prefab di quello che resta sul bersaglio mancante");
            report.Require(attached.TickDamage <= 0 || attached.TickSeconds > 0, name, "attached.tickSeconds deve essere maggiore di 0");
            report.Require(lingering.HealPercent <= 0 || lingering.Seconds > 0, name, "per curare l'area deve durare");
            report.Require(bounces == 0 || bounceMeters > 0, name, "bounceMeters deve essere maggiore di 0");
            report.Require((!lingering.ReflectsProjectiles && lingering.PursuitMetersPerSecond <= 0 && lingering.PullMetersPerSecond <= 0)
                || lingering.Seconds > 0, name, "per riflettere, inseguire o attirare l'area deve durare");
            report.Require(!lingering.Blocks || lingering.PursuitMetersPerSecond <= 0, name, "un ostacolo solido non può inseguire");
            report.Require(salvo.Count == 1 || delivery == AbilityDelivery.Projectile, name, "solo i proiettili possono partire in serie");
            report.Require(delivery != AbilityDelivery.Dive || (leapMeters > 0 && leapSeconds > 0 && windupSeconds >= leapSeconds), name,
                "il salto deve finire entro la preparazione");
            report.Require(!trail.Exists || trail.Prefab != null, name, "prefab della scia mancante");
            report.Expect(delivery != AbilityDelivery.None, name, "effetto da definire");
            report.Expect(!string.IsNullOrWhiteSpace(description), name, "descrizione da scrivere");
            // It is part of the heavy attack, which has its own video.
            report.Expect(PreviewPath != null || delivery == AbilityDelivery.Structure, name, "video anteprima mancante");
            report.Require(PreviewPath == null || File.Exists(PreviewPath), name, $"il video {previewFile} non esiste");
        }
    }
}
