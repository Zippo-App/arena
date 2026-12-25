using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;
using UnityEngine.Video;

namespace Arena.Data
{
    /// <summary>The ability released when a given valid combo is cancelled with E.</summary>
    [Serializable]
    public sealed class SignatureCancelVariant
    {
        [SerializeField] private string comboId;
        [SerializeField] private AbilityData ability;

        public string ComboId => comboId;
        public AbilityData Ability => ability;
    }

    [Serializable]
    public sealed class ComboPreview
    {
        [SerializeField] private string comboId;
        [SerializeField] private VideoClip clip;

        public string ComboId => comboId;
        public VideoClip Clip => clip;
    }

    [CreateAssetMenu(menuName = "Arena/Personaggi/Personaggio", fileName = "CHR_Nuovo")]
    public sealed class CharacterData : DataDefinition
    {
        [SerializeField] private ElementData element;
        [SerializeField, Min(1)] private float maxHealth = 1000;
        [SerializeField, Min(0.1f)] private float moveSpeed = 6;
        [SerializeField] private StatusEffectData statusEffect;

        [Header("Moveset")]
        [Tooltip("Una abilità per ciascun comando: Shift, MS, MD, E, F, Q.")]
        [SerializeField] private List<AbilityData> abilities = new List<AbilityData>();
        [Tooltip("Una variante di E per ogni combo cancellabile.")]
        [SerializeField] private List<SignatureCancelVariant> signatureCancels = new List<SignatureCancelVariant>();

        [Tooltip("Cosa diventa MD quando il mirino è su un proprio pilastro o muro. Facoltativo.")]
        [SerializeField] private AbilityData structureThrow;

        [Header("Presentazione")]
        [SerializeField] private GameObject modelPrefab;
        [SerializeField] private Sprite portrait;
        [SerializeField] private List<ComboPreview> comboPreviews = new List<ComboPreview>();

        public ElementData Element => element;
        public float MaxHealth => maxHealth;
        public float MoveSpeed => moveSpeed;
        public StatusEffectData StatusEffect => statusEffect;
        public IReadOnlyList<AbilityData> Abilities => abilities;
        public IReadOnlyList<SignatureCancelVariant> SignatureCancels => signatureCancels;
        /// <summary>Replaces the heavy attack while aiming at an own structure. Null for characters that do not raise any.</summary>
        public AbilityData StructureThrow => structureThrow;
        public GameObject ModelPrefab => modelPrefab;
        public Sprite Portrait => portrait;
        public IReadOnlyList<ComboPreview> ComboPreviews => comboPreviews;

        /// <summary>Base moves first, then the variants of E and the throw. The order is the same on every machine.</summary>
        public IReadOnlyList<AbilityData> AllAbilities =>
            abilities.Concat(signatureCancels.Select(variant => variant.Ability))
                .Concat(structureThrow != null ? new[] { structureThrow } : Array.Empty<AbilityData>()).ToList();

        public AbilityData GetAbility(CombatInput input) =>
            abilities.Find(ability => ability != null && ability.Input == input);

        public AbilityData GetSignatureCancel(string comboId) =>
            signatureCancels.Find(variant => variant.ComboId == comboId)?.Ability;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(element != null, name, "elemento mancante");
            report.Require(maxHealth > 0, name, "maxHealth deve essere maggiore di 0");
            report.Require(moveSpeed > 0, name, "moveSpeed deve essere maggiore di 0");
            report.Require(abilities.All(ability => ability != null), name, "riferimento vuoto tra le abilità");
            report.Require(statusEffect != null || AllAbilities.All(ability => ability == null || ability.Target.StatusStacks == 0),
                name, "un'abilità lascia accumuli ma manca l'effetto di stato");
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
        }

        /// <summary>Checks the links between this character and the combos in use.</summary>
        public void ValidateAgainst(ComboRuleset combos, ValidationReport report)
        {
            foreach (ComboDefinition combo in combos.Combos)
            {
                int count = signatureCancels.Count(variant => variant.ComboId == combo.Id && variant.Ability != null);
                int expected = combo.SignatureCancellable ? 1 : 0;
                report.Require(count == expected, name, $"{combo.Id}: attese {expected} varianti di E, trovate {count}");
            }

            foreach (string comboId in signatureCancels.Select(variant => variant.ComboId)
                         .Concat(comboPreviews.Select(preview => preview.ComboId)))
                report.Require(combos.TryGetCombo(comboId, out _), name, $"combo '{comboId}' inesistente");
        }
    }
}
