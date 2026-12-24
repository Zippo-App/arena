using System.Collections.Generic;
using UnityEngine;

namespace Arena.App
{
    /// <summary>Placed once in every arena scene. Points must be listed in order around the arena.</summary>
    public sealed class ArenaSpawnPoints : MonoBehaviour
    {
        [SerializeField] private List<Transform> points = new List<Transform>();

        public IReadOnlyList<Transform> Points => points;

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            foreach (Transform point in points)
            {
                if (point == null) continue;
                Gizmos.DrawWireSphere(point.position, 0.5f);
                Gizmos.DrawRay(point.position, point.forward * 2f);
            }
        }
    }
}
