using System.Collections.Generic;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>The look of a status with stacks: one piece for each of them, slowly turning around the fighter.</summary>
    public sealed class StackedEffect : MonoBehaviour
    {
        [Tooltip("Un pezzo per ogni accumulo, nell'ordine in cui compaiono.")]
        [SerializeField] private GameObject[] pieces = new GameObject[0];
        [SerializeField] private float degreesPerSecond = 60f;

        public IReadOnlyList<GameObject> Pieces => pieces;

        public void Show(int stacks)
        {
            for (int index = 0; index < pieces.Length; index++)
            {
                bool isShown = index < stacks;
                if (pieces[index].activeSelf != isShown) pieces[index].SetActive(isShown);
            }
        }

        private void Update() => transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f);
    }
}
