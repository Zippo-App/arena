using System;
using System.Collections.Generic;
using UnityEngine;

namespace Arena.App
{
    /// <summary>Where a character stands behind the menus.</summary>
    [Serializable]
    public struct StageSpot
    {
        [SerializeField] private Vector3 position;
        [SerializeField] private float yaw;

        public Vector3 Position => position;
        public Quaternion Rotation => Quaternion.Euler(0f, yaw, 0f);
    }

    /// <summary>
    /// The view behind the menus: the characters in the arena, with a camera that breathes slowly
    /// from side to side. The buttons are on the left, so the characters stay on the right.
    /// </summary>
    public sealed class OrbitCamera : MonoBehaviour
    {
        [Tooltip("Punto attorno a cui si muove la camera.")]
        [SerializeField] private Vector3 lookAt = new Vector3(0.6f, 1.45f, -16f);
        [SerializeField, Min(1)] private float radius = 4.6f;
        [SerializeField] private float height = 0.1f;
        [Tooltip("Quanto si sposta da ogni lato.")]
        [SerializeField] private float swayDegrees = 7f;
        [SerializeField, Min(1)] private float swaySeconds = 22f;
        [SerializeField, Range(20, 90)] private float fieldOfView = 42f;
        [SerializeField] private StageSpot[] stage = Array.Empty<StageSpot>();

        public IReadOnlyList<StageSpot> Stage => stage;

        private void LateUpdate()
        {
            float angle = Mathf.Sin(Time.unscaledTime / swaySeconds * Mathf.PI * 2f) * swayDegrees;
            Vector3 position = lookAt + Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, height, -radius);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position));
            GetComponent<Camera>().fieldOfView = fieldOfView;
        }
    }
}
