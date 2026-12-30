using UnityEngine;

namespace Arena.Data
{
    /// <summary>An element is an asset, not an enum, so new ones need no code.</summary>
    [CreateAssetMenu(menuName = "Arena/Personaggi/Elemento", fileName = "ELM_Nuovo")]
    public sealed class ElementData : DataDefinition
    {
        [SerializeField] private Color color = Color.white;
        [Tooltip("Quanto le abilità illuminano ciò che hanno intorno. Il fuoco è luce, la roccia e l'acqua no.")]
        [SerializeField, Range(0, 1)] private float glow = 1f;

        public Color Color => color;
        /// <summary>The light that the abilities throw around them.</summary>
        public Color LightColor => color * glow;
    }
}
