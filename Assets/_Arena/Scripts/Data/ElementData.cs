using UnityEngine;

namespace Arena.Data
{
    /// <summary>An element is an asset, not an enum, so new ones need no code.</summary>
    [CreateAssetMenu(menuName = "Arena/Personaggi/Elemento", fileName = "ELM_Nuovo")]
    public sealed class ElementData : DataDefinition
    {
        [SerializeField] private Color color = Color.white;

        public Color Color => color;
    }
}
