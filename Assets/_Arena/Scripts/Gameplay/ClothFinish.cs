using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Waits for the cloth after every character has started its own, so that they all move at the same time.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class ClothFinish : MonoBehaviour
    {
        public CharacterCloth Cloth { private get; set; }

        private void LateUpdate() => Cloth.Finish();
    }
}
