using UnityEngine;

namespace Arena.App
{
    /// <summary>Slow turn around the arena, used behind the menus.</summary>
    public sealed class OrbitCamera : MonoBehaviour
    {
        [SerializeField] private float radius = 38f;
        [SerializeField] private float height = 17f;
        [SerializeField] private float degreesPerSecond = 3f;
        [Tooltip("Sposta l'arena verso destra, fuori dalla colonna dei pulsanti.")]
        [SerializeField] private float yawOffset = -13f;

        private void LateUpdate()
        {
            Quaternion turn = Quaternion.Euler(0f, Time.time * degreesPerSecond, 0f);
            Vector3 position = turn * new Vector3(0f, height, -radius);
            Quaternion lookAtCenter = Quaternion.LookRotation(-position);
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawOffset, 0f) * lookAtCenter);
        }
    }
}
