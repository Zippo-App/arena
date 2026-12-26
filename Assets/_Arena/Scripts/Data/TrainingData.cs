using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>One target of the training area. Its place is the spawn point with the same number, after the player.</summary>
    [Serializable]
    public sealed class TrainingDummy
    {
        [SerializeField] private string displayName;
        [Tooltip("Da chi prende la velocità e l'attacco.")]
        [SerializeField] private CharacterData character;
        [Tooltip("Quanto si sposta a destra e a sinistra del suo posto. Con 0 sta fermo.")]
        [SerializeField, Min(0)] private float patrolMeters;
        [Tooltip("Velocità dello spostamento, rispetto a quella del personaggio.")]
        [SerializeField, Range(0, 1)] private float patrolSpeed = 0.5f;

        [Tooltip("Ogni quanti secondi usa l'attacco leggero del personaggio, dritto davanti a sé. Con 0 non attacca.")]
        [SerializeField, Min(0)] private float secondsBetweenShots;

        public string DisplayName => displayName;
        public CharacterData Character => character;
        public float PatrolMeters => patrolMeters;
        public float PatrolSpeed => patrolSpeed;
        public float SecondsBetweenShots => secondsBetweenShots;
    }

    /// <summary>The training area: who the player starts with and the targets to hit.</summary>
    [CreateAssetMenu(menuName = "Arena/Addestramento", fileName = "TRN_Default")]
    public sealed class TrainingData : DataDefinition
    {
        [SerializeField] private ArenaData arena;
        [Tooltip("Personaggio all'ingresso. Si cambia dal menu.")]
        [SerializeField] private CharacterData startingCharacter;
        [SerializeField] private GameObject dummyPrefab;
        [SerializeField] private List<TrainingDummy> dummies = new List<TrainingDummy>();
        [Tooltip("Vita di ogni manichino, qualunque sia il personaggio.")]
        [SerializeField, Min(1)] private float dummyHealth = 1500f;
        [Tooltip("Secondi senza subire colpi dopo i quali un manichino torna intero.")]
        [SerializeField, Min(0.1f)] private float recoverySeconds = 4f;
        [Tooltip("Secondi a terra prima di rialzarsi.")]
        [SerializeField, Min(0.1f)] private float respawnSeconds = 2f;
        [Tooltip("Quanti tentativi ricorda Combo Check.")]
        [SerializeField, Min(1)] private int comboHistory = 4;

        public ArenaData Arena => arena;
        public CharacterData StartingCharacter => startingCharacter;
        public GameObject DummyPrefab => dummyPrefab;
        public IReadOnlyList<TrainingDummy> Dummies => dummies;
        public float DummyHealth => dummyHealth;
        public float RecoverySeconds => recoverySeconds;
        public float RespawnSeconds => respawnSeconds;
        public int ComboHistory => comboHistory;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(arena != null && arena.Purpose == ArenaPurpose.Training, name, "area di addestramento mancante");
            report.Require(startingCharacter != null, name, "personaggio iniziale mancante");
            report.Require(dummyPrefab != null, name, "modello del manichino mancante");
            report.Require(dummies.Count > 0, name, "nessun manichino");
            report.Require(
                dummies.All(dummy => dummy.Character != null && !string.IsNullOrWhiteSpace(dummy.DisplayName)),
                name, "manichino senza nome o senza personaggio");
        }
    }
}
