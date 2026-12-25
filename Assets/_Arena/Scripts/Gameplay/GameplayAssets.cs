using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>What to show for content that has no model or effect yet.</summary>
    [CreateAssetMenu(menuName = "Arena/Segnaposto", fileName = "GPL_Assets")]
    public sealed class GameplayAssets : ScriptableObject
    {
        [SerializeField] private GameObject placeholderModel;
        [Tooltip("Largo 1 metro: viene scalato al diametro dell'abilità.")]
        [SerializeField] private GameObject placeholderProjectile;
        [Tooltip("Largo 1 metro: viene scalato al diametro dell'abilità.")]
        [SerializeField] private GameObject placeholderArea;

        [Tooltip("Nuvola di polvere di salti e atterraggi.")]
        [SerializeField] private GameObject dust;

        /// <summary>Can be null.</summary>
        public GameObject Dust => dust;

        public GameObject ModelOf(CharacterData character) =>
            character.ModelPrefab != null ? character.ModelPrefab : placeholderModel;

        /// <summary>Null for abilities that show nothing in the world.</summary>
        public GameObject EffectOf(AbilityData ability)
        {
            if (ability.EffectPrefab != null) return ability.EffectPrefab;
            switch (ability.Delivery)
            {
                case AbilityDelivery.Projectile: return placeholderProjectile;
                case AbilityDelivery.Area: return placeholderArea;
                case AbilityDelivery.Dive: return placeholderArea;
                case AbilityDelivery.Wave: return placeholderArea;
                case AbilityDelivery.Dash when ability.Damage > 0f: return placeholderArea;
                default: return null;
            }
        }
    }
}
