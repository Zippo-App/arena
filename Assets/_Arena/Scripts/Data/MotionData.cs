using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>The clips of an ability. Used again within a moment, it shows the next one.</summary>
    [Serializable]
    public sealed class AbilityGesture
    {
        [SerializeField] private AbilityData ability;
        [Tooltip("Una dopo l'altra quando l'abilità si ripete subito. Il colpo è al 40% della clip.")]
        [SerializeField] private List<AnimationClip> clips = new List<AnimationClip>();

        public AbilityData Ability => ability;
        public IReadOnlyList<AnimationClip> Clips => clips;
    }

    /// <summary>
    /// How a character moves: its clips and its way to run. Made by Tools/Blender/animazioni.py.
    /// Only what is seen: speed and times of the abilities come from the other data.
    /// </summary>
    [CreateAssetMenu(menuName = "Arena/Movimenti", fileName = "MOT_Personaggio")]
    public sealed class MotionData : DataDefinition
    {
        /// <summary>One run every 45 degrees.</summary>
        public const int Directions = 8;

        [Header("Fermo")]
        [SerializeField] private AnimationClip idle;
        [Tooltip("Durante il Burnout.")]
        [SerializeField] private AnimationClip tired;

        [Header("Corsa")]
        [Tooltip("Otto clip in senso orario: avanti, avanti destra, destra, indietro destra, indietro, indietro sinistra, sinistra, avanti sinistra. Ognuna è un ciclo di due passi che comincia con il piede sinistro a terra.")]
        [SerializeField] private List<AnimationClip> runs = new List<AnimationClip>();
        [Tooltip("Velocità a cui i piedi non scivolano.")]
        [SerializeField, Min(0.1f)] private float runMetersPerSecond = 6f;
        [Tooltip("Durata di due passi a quella velocità.")]
        [SerializeField, Min(0.1f)] private float cycleSeconds = 0.52f;
        [Tooltip("Quanto il corpo si inclina quando accelera o curva, in gradi.")]
        [SerializeField, Range(0, 20)] private float leanDegrees = 8f;

        [Header("Salto")]
        [Tooltip("Dalla partenza alla caduta: la velocità verticale sceglie il fotogramma.")]
        [SerializeField] private AnimationClip airForward;
        [SerializeField] private AnimationClip airBack;
        [SerializeField] private AnimationClip land;

        [Header("Colpi subiti")]
        [SerializeField] private AnimationClip hitFront;
        [SerializeField] private AnimationClip hitHeavy;
        [SerializeField] private AnimationClip hitLeft;
        [SerializeField] private AnimationClip hitRight;
        [SerializeField] private AnimationClip hitBack;

        [Header("Eliminazione e vittoria")]
        [Tooltip("Colpo forte da davanti.")]
        [SerializeField] private AnimationClip deathThrown;
        [Tooltip("Colpo debole da davanti o di lato.")]
        [SerializeField] private AnimationClip deathBack;
        [Tooltip("Colpo alle spalle.")]
        [SerializeField] private AnimationClip deathForward;
        [SerializeField] private AnimationClip victory;

        [Header("Abilità")]
        [SerializeField] private List<AbilityGesture> gestures = new List<AbilityGesture>();

        [Tooltip("L'elemento nasce dai palmi. Spento per chi lo comanda da lontano, come la Terra.")]
        [SerializeField] private bool startsFromPalms;

        [Header("Dietro i menu")]
        [Tooltip("Le clip comuni rifatte sullo scheletro di questo personaggio: hanno lo stesso nome.")]
        [SerializeField] private List<AnimationClip> menu = new List<AnimationClip>();

        public AnimationClip Idle => idle;
        public AnimationClip Tired => tired;
        public IReadOnlyList<AnimationClip> Runs => runs;
        public float RunMetersPerSecond => runMetersPerSecond;
        public float CycleSeconds => cycleSeconds;
        public float LeanDegrees => leanDegrees;
        public AnimationClip AirForward => airForward;
        public AnimationClip AirBack => airBack;
        public AnimationClip Land => land;
        public AnimationClip HitFront => hitFront;
        public AnimationClip HitHeavy => hitHeavy;
        public AnimationClip HitLeft => hitLeft;
        public AnimationClip HitRight => hitRight;
        public AnimationClip HitBack => hitBack;
        public AnimationClip DeathThrown => deathThrown;
        public AnimationClip DeathBack => deathBack;
        public AnimationClip DeathForward => deathForward;
        public AnimationClip Victory => victory;
        public IReadOnlyList<AbilityGesture> Gestures => gestures;
        public bool StartsFromPalms => startsFromPalms;

        /// <summary>The same movement on the skeleton of this character, or the clip itself.</summary>
        public AnimationClip OwnVersionOf(AnimationClip clip)
        {
            AnimationClip own = menu.Find(candidate => candidate != null && candidate.name == clip.name);
            return own != null ? own : clip;
        }

        public AbilityGesture GestureOf(AbilityData ability) => gestures.Find(gesture => gesture.Ability == ability);

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(runs.Count == Directions, name, $"servono {Directions} clip di corsa");
            var clips = new[]
            {
                idle, tired, airForward, airBack, land, hitFront, hitHeavy, hitLeft, hitRight, hitBack,
                deathThrown, deathBack, deathForward, victory
            };
            report.Require(clips.Concat(runs).All(clip => clip != null), name, "manca una clip");
            foreach (AbilityGesture gesture in gestures)
            {
                report.Require(gesture.Ability != null, name, "gesto senza abilità");
                report.Require(gesture.Clips.Count > 0 && gesture.Clips.All(clip => clip != null), name, "gesto senza clip");
            }
        }
    }
}
