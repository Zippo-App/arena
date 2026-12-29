using System;
using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>Hits of one character that open an ability of their own, released with E.</summary>
    [Serializable]
    public sealed class ComboDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private List<CombatInput> inputs = new List<CombatInput>();
        [Tooltip("L'abilità che parte premendo E dopo la combo.")]
        [SerializeField] private AbilityData ability;

        public string Id => id;
        public string DisplayName => displayName;
        public IReadOnlyList<CombatInput> Inputs => inputs;
        public AbilityData Ability => ability;
    }

    /// <summary>What is the same for the combos of every character. The combos are in <see cref="CharacterData"/>.</summary>
    [CreateAssetMenu(menuName = "Arena/Regole/Combo", fileName = "RUL_Combo")]
    public sealed class ComboRuleset : DataDefinition
    {
        [Tooltip("Colpi a segno necessari perché la combo sia valida.")]
        [SerializeField, Min(1)] private int hitsRequired = 3;
        [Tooltip("Oltre questo intervallo tra due attacchi la combo ricomincia.")]
        [SerializeField, Min(0.1f)] private float maxSecondsBetweenAttacks = 1.5f;
        [Tooltip("Tempo per premere E dopo una combo valida.")]
        [SerializeField, Min(0.1f)] private float signatureCancelWindowSeconds = 1f;
        [Tooltip("Un comando premuto in anticipo resta valido per questo tempo.")]
        [SerializeField, Min(0)] private float inputBufferSeconds = 0.3f;

        public int HitsRequired => hitsRequired;
        public float MaxSecondsBetweenAttacks => maxSecondsBetweenAttacks;
        public float SignatureCancelWindowSeconds => signatureCancelWindowSeconds;
        public float InputBufferSeconds => inputBufferSeconds;
    }
}
