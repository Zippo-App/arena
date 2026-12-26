using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>One sound, with some recordings that take turns so it never repeats the same way.</summary>
    [Serializable]
    public sealed class SoundCue
    {
        [SerializeField] private AudioClip[] clips = Array.Empty<AudioClip>();
        [SerializeField, Range(0, 1)] private float volume = 1;
        [Tooltip("Variazione casuale dell'altezza, in semitoni.")]
        [SerializeField, Range(0, 6)] private float pitchSemitones = 1;
        [Tooltip("Oltre questa distanza non si sente.")]
        [SerializeField, Min(1)] private float maxMeters = 45;
        [Tooltip("Tempo minimo tra due volte, per i suoni che possono arrivare insieme.")]
        [SerializeField, Min(0)] private float minSecondsBetween = 0.03f;

        public IReadOnlyList<AudioClip> Clips => clips;
        public float Volume => volume;
        public float PitchSemitones => pitchSemitones;
        public float MaxMeters => maxMeters;
        public float MinSecondsBetween => minSecondsBetween;

        public void Validate(ValidationReport report, string source, string label) =>
            report.Require(clips.Length > 0 && clips.All(clip => clip != null), source, $"suono mancante: {label}");
    }

    [Serializable]
    public sealed class AbilitySounds
    {
        [SerializeField] private AbilityData ability;
        [Tooltip("All'inizio del gesto. Facoltativo.")]
        [SerializeField] private SoundCue gesture = new SoundCue();
        [Tooltip("Quando il colpo parte o compare il segnale a terra. Facoltativo.")]
        [SerializeField] private SoundCue launch = new SoundCue();
        [Tooltip("Quando il colpo arriva. Facoltativo.")]
        [SerializeField] private SoundCue impact = new SoundCue();

        public AbilityData Ability => ability;
        public SoundCue Gesture => gesture;
        public SoundCue Launch => launch;
        public SoundCue Impact => impact;
    }

    /// <summary>All the sounds of the game and when they are heard.</summary>
    [CreateAssetMenu(menuName = "Arena/Suoni", fileName = "SND_Default")]
    public sealed class SoundData : DataDefinition
    {
        [Header("Abilità")]
        [SerializeField] private List<AbilitySounds> abilities = new List<AbilitySounds>();

        [Header("Corpi")]
        [SerializeField] private SoundCue run;
        [SerializeField] private SoundCue jump;
        [SerializeField] private SoundCue land;
        [Tooltip("Conferma per chi colpisce.")]
        [SerializeField] private SoundCue hitDealt;
        [SerializeField] private SoundCue heavyHitDealt;
        [Tooltip("Per chi subisce.")]
        [SerializeField] private SoundCue hitTaken;
        [Tooltip("Danno da cui un colpo suona pesante.")]
        [SerializeField, Min(0)] private float heavyHitDamage = 100;
        [SerializeField] private SoundCue eliminated;

        [Tooltip("Volume degli attacchi dei manichini, che si ripetono di continuo.")]
        [SerializeField, Range(0, 1)] private float dummyVolume = 0.3f;

        [Header("Regole, solo per il giocatore")]
        [SerializeField] private SoundCue comboCompleted;
        [SerializeField] private SoundCue comboMissed;
        [SerializeField] private SoundCue signatureCancel;
        [SerializeField] private SoundCue burnoutBegins;
        [SerializeField] private SoundCue burnoutEnds;
        [SerializeField] private SoundCue ultimateReady;
        [SerializeField] private SoundCue heartbeat;
        [Tooltip("Parte di Vita sotto cui si sente il battito.")]
        [SerializeField, Range(0, 1)] private float heartbeatHealth = 0.25f;

        [Header("Match e interfaccia")]
        [SerializeField] private SoundCue countdown;
        [SerializeField] private SoundCue fight;
        [SerializeField] private SoundCue victory;
        [SerializeField] private SoundCue defeat;
        [SerializeField] private SoundCue hover;
        [SerializeField] private SoundCue click;

        [Header("Ambiente e musica")]
        [SerializeField] private AudioClip ambience;
        [SerializeField, Range(0, 1)] private float ambienceVolume = 0.5f;
        [SerializeField] private AudioClip menuMusic;
        [Tooltip("Stessa durata: suonano insieme e si aggiungono quando il combattimento si accende.")]
        [SerializeField] private AudioClip[] matchMusic = Array.Empty<AudioClip>();
        [SerializeField, Range(0, 1)] private float musicVolume = 0.6f;
        [Tooltip("Quanto deve essere acceso il combattimento per sentire ogni strato della musica, da 0 a 1.")]
        [SerializeField] private float[] matchMusicFrom = Array.Empty<float>();
        [SerializeField, Min(0.1f)] private float musicFadeSeconds = 1.5f;
        [Tooltip("Dopo quanti secondi senza colpi la musica torna calma.")]
        [SerializeField, Min(1)] private float calmSeconds = 9;

        public SoundCue Run => run;
        public SoundCue Jump => jump;
        public SoundCue Land => land;
        public SoundCue HitTaken => hitTaken;
        public SoundCue Eliminated => eliminated;
        public float DummyVolume => dummyVolume;
        public SoundCue ComboCompleted => comboCompleted;
        public SoundCue ComboMissed => comboMissed;
        public SoundCue SignatureCancel => signatureCancel;
        public SoundCue BurnoutBegins => burnoutBegins;
        public SoundCue BurnoutEnds => burnoutEnds;
        public SoundCue UltimateReady => ultimateReady;
        public SoundCue Heartbeat => heartbeat;
        public float HeartbeatHealth => heartbeatHealth;
        public SoundCue Countdown => countdown;
        public SoundCue Fight => fight;
        public SoundCue Victory => victory;
        public SoundCue Defeat => defeat;
        public SoundCue Hover => hover;
        public SoundCue Click => click;
        public AudioClip Ambience => ambience;
        public float AmbienceVolume => ambienceVolume;
        public AudioClip MenuMusic => menuMusic;
        public IReadOnlyList<AudioClip> MatchMusic => matchMusic;
        public IReadOnlyList<float> MatchMusicFrom => matchMusicFrom;
        public float MusicVolume => musicVolume;
        public float MusicFadeSeconds => musicFadeSeconds;
        public float CalmSeconds => calmSeconds;

        /// <summary>A shot on the head always sounds heavy.</summary>
        public SoundCue HitDealt(float damage, bool isHeadShot) => isHeadShot || damage >= heavyHitDamage ? heavyHitDealt : hitDealt;

        /// <summary>Null for abilities without sounds.</summary>
        public AbilitySounds For(string abilityId) => abilities.Find(sounds => sounds.Ability != null && sounds.Ability.Id == abilityId);

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(abilities.All(sounds => sounds.Ability != null), name, "abilità mancante nei suoni");
            run.Validate(report, name, "corsa");
            jump.Validate(report, name, "salto");
            land.Validate(report, name, "atterraggio");
            hitDealt.Validate(report, name, "colpo a segno");
            heavyHitDealt.Validate(report, name, "colpo pesante a segno");
            hitTaken.Validate(report, name, "colpo subito");
            eliminated.Validate(report, name, "eliminazione");
            comboCompleted.Validate(report, name, "combo valida");
            comboMissed.Validate(report, name, "combo interrotta");
            signatureCancel.Validate(report, name, "annullamento con E");
            burnoutBegins.Validate(report, name, "inizio Burnout");
            burnoutEnds.Validate(report, name, "fine Burnout");
            ultimateReady.Validate(report, name, "Ultimate pronta");
            heartbeat.Validate(report, name, "battito");
            countdown.Validate(report, name, "conto alla rovescia");
            fight.Validate(report, name, "inizio");
            victory.Validate(report, name, "vittoria");
            defeat.Validate(report, name, "sconfitta");
            hover.Validate(report, name, "passaggio sui pulsanti");
            click.Validate(report, name, "pressione dei pulsanti");
            report.Require(ambience != null, name, "ambiente mancante");
            report.Require(menuMusic != null, name, "musica dei menu mancante");
            report.Require(matchMusic.Length > 0 && matchMusic.All(clip => clip != null), name, "musica del match mancante");
            report.Require(matchMusicFrom.Length == matchMusic.Length, name, "serve una soglia per ogni strato della musica");
        }
    }
}
