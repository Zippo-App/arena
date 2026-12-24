using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>Behaviour of simulated opponents.</summary>
    [CreateAssetMenu(menuName = "Arena/Avversario simulato", fileName = "BOT_Default")]
    public sealed class BotData : DataDefinition
    {
        [Tooltip("Errore massimo di mira, in metri attorno al bersaglio.")]
        [SerializeField, Min(0)] private float aimErrorMeters = 0.9f;
        [Tooltip("Pausa casuale tra una combo e l'altra (minima, massima).")]
        [SerializeField] private Vector2 pauseSeconds = new Vector2(0.4f, 1.6f);
        [Tooltip("Ogni quanto cambia direzione (minimo, massimo).")]
        [SerializeField] private Vector2 strafeSeconds = new Vector2(0.8f, 2.2f);
        [Tooltip("Probabilità di schivare a ogni cambio di direzione.")]
        [SerializeField, Range(0, 1)] private float dodgeChance = 0.25f;
        [Tooltip("Probabilità di usare E oppure F prima di una combo.")]
        [SerializeField, Range(0, 1)] private float abilityChance = 0.3f;
        [Tooltip("Oltre questa Fatica evita le mosse che costano.")]
        [SerializeField, Min(0)] private float cautiousFatigue = 65;

        public float AimErrorMeters => aimErrorMeters;
        public Vector2 PauseSeconds => pauseSeconds;
        public Vector2 StrafeSeconds => strafeSeconds;
        public float DodgeChance => dodgeChance;
        public float AbilityChance => abilityChance;
        public float CautiousFatigue => cautiousFatigue;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(pauseSeconds.y >= pauseSeconds.x && pauseSeconds.x >= 0, name, "pauseSeconds non valido");
            report.Require(strafeSeconds.y >= strafeSeconds.x && strafeSeconds.x > 0, name, "strafeSeconds non valido");
        }
    }
}
