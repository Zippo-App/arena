using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    [CreateAssetMenu(menuName = "Arena/Personaggi/Personaggio", fileName = "CHR_Nuovo")]
    public sealed class CharacterData : DataDefinition
    {
        [SerializeField] private ElementData element;
        [SerializeField, Min(1)] private float maxHealth = 1000;
        [SerializeField, Min(0.1f)] private float moveSpeed = 6;
        [SerializeField] private StatusEffectData statusEffect;
        [Tooltip("Quello che lasciano le abilità che stordiscono. Facoltativo.")]
        [SerializeField] private StatusEffectData stunEffect;

        [Header("Moveset")]
        [Tooltip("Una abilità per ciascun comando: Shift, MS, MD, E, F, Q.")]
        [SerializeField] private List<AbilityData> abilities = new List<AbilityData>();
        [Tooltip("Le combo di questo personaggio, ognuna con l'abilità che apre con E.")]
        [SerializeField] private List<ComboDefinition> combos = new List<ComboDefinition>();

        [Tooltip("Cosa diventa MD quando il mirino è su un proprio pilastro o muro. Facoltativo.")]
        [SerializeField] private AbilityData structureThrow;

        [Header("Presentazione")]
        [SerializeField] private GameObject modelPrefab;
        [Tooltip("Figura intera, al centro. La stessa scala per tutti i personaggi.")]
        [SerializeField] private Sprite portrait;
        [Tooltip("Primo piano, per i riquadri piccoli. La stessa scala per tutti i personaggi.")]
        [SerializeField] private Sprite closeUp;

        public ElementData Element => element;
        public float MaxHealth => maxHealth;
        public float MoveSpeed => moveSpeed;
        public StatusEffectData StatusEffect => statusEffect;
        /// <summary>Null for characters that never stun.</summary>
        public StatusEffectData StunEffect => stunEffect;
        public IReadOnlyList<AbilityData> Abilities => abilities;
        public IReadOnlyList<ComboDefinition> Combos => combos;
        /// <summary>Replaces the heavy attack while aiming at an own structure. Null for characters that do not raise any.</summary>
        public AbilityData StructureThrow => structureThrow;
        public GameObject ModelPrefab => modelPrefab;
        public Sprite Portrait => portrait;
        public Sprite CloseUp => closeUp;

        /// <summary>Base moves first, then those of the combos and the throw. The order is the same on every machine.</summary>
        public IReadOnlyList<AbilityData> AllAbilities =>
            abilities.Concat(combos.Select(combo => combo.Ability))
                .Concat(structureThrow != null ? new[] { structureThrow } : Array.Empty<AbilityData>()).ToList();

        public AbilityData GetAbility(CombatInput input)
        {
            foreach (AbilityData ability in abilities)
                if (ability != null && ability.Input == input) return ability;
            return null;
        }

        /// <summary>What E releases after this combo.</summary>
        public AbilityData GetComboAbility(string comboId) => combos.Find(combo => combo.Id == comboId)?.Ability;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(element != null, name, "elemento mancante");
            report.Require(maxHealth > 0, name, "maxHealth deve essere maggiore di 0");
            report.Require(moveSpeed > 0, name, "moveSpeed deve essere maggiore di 0");
            report.Require(abilities.All(ability => ability != null), name, "riferimento vuoto tra le abilità");
            report.Require(statusEffect != null || AllAbilities.All(ability => ability == null || ability.Target.StatusStacks == 0),
                name, "un'abilità lascia accumuli ma manca l'effetto di stato");
            report.Require((stunEffect != null && stunEffect.Stuns) || AllAbilities.All(ability => ability == null || !ability.Attached.Stuns),
                name, "un'abilità stordisce ma manca lo stordimento");
            report.Require(structureThrow == null || (structureThrow.Delivery == AbilityDelivery.Structure && structureThrow.Input == CombatInput.Heavy),
                name, "il lancio delle strutture deve essere un MD di tipo Structure");
            foreach (CombatInput input in Enum.GetValues(typeof(CombatInput)))
            {
                int count = abilities.Count(ability => ability != null && ability.Input == input);
                report.Require(count == 1, name, $"serve esattamente una abilità per {input}, trovate {count}");
            }

            report.Expect(statusEffect != null, name, "effetto di stato mancante");
            report.Expect(modelPrefab != null, name, "modello mancante");
            report.Expect(portrait != null, name, "ritratto mancante");
            report.Expect(closeUp != null, name, "primo piano mancante");
        }

        /// <summary>Checks the combos of this character against the rules they share with the others.</summary>
        public void ValidateAgainst(ComboRuleset rules, ValidationReport report)
        {
            report.Require(combos.Count > 0, name, "nessuna combo definita");
            report.Require(combos.Select(combo => combo.Id).Distinct().Count() == combos.Count, name, "id combo duplicati");
            report.Require(
                combos.Select(combo => string.Join("-", combo.Inputs)).Distinct().Count() == combos.Count,
                name, "due combo hanno la stessa sequenza");

            foreach (ComboDefinition combo in combos)
            {
                report.Require(IsValidId(combo.Id), name, $"id combo '{combo.Id}' non valido");
                report.Require(!string.IsNullOrWhiteSpace(combo.DisplayName), name, $"{combo.Id}: displayName mancante");
                report.Require(combo.Inputs.Count == rules.HitsRequired, name, $"{combo.Id}: servono esattamente {rules.HitsRequired} input");
                report.Require(combo.Inputs.All(input => input == CombatInput.Light || input == CombatInput.Heavy), name, $"{combo.Id}: solo MS e MD");
                report.Require(combo.Ability != null && combo.Ability.Input == CombatInput.Signature, name, $"{combo.Id}: manca l'abilità di E");
            }
        }
    }
}
