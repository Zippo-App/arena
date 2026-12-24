using UnityEngine;

namespace Arena.Data
{
    /// <summary>A mark left on the target, such as Crepa or Bruciatura.</summary>
    [CreateAssetMenu(menuName = "Arena/Personaggi/Effetto di stato", fileName = "STS_Nuovo")]
    public sealed class StatusEffectData : DataDefinition
    {
        [SerializeField, TextArea] private string description;
        [SerializeField] private Sprite icon;
        [SerializeField] private GameObject vfxPrefab;

        public string Description => description;
        public Sprite Icon => icon;
        public GameObject VfxPrefab => vfxPrefab;
    }
}
