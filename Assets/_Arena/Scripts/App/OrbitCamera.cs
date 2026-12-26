using System;
using System.Collections.Generic;
using UnityEngine;

namespace Arena.App
{
    /// <summary>Where a character is behind the menus, and what it does there.</summary>
    [Serializable]
    public struct StageSpot
    {
        [SerializeField] private Vector3 position;
        [SerializeField] private float yaw;
        [Tooltip("1 è la grandezza vera.")]
        [SerializeField, Min(0.1f)] private float scale;
        [Tooltip("Movimento che si ripete. Vuoto: il personaggio sta in guardia.")]
        [SerializeField] private AnimationClip clip;

        public Vector3 Position => position;
        public Quaternion Rotation => Quaternion.Euler(0f, yaw, 0f);
        public float Scale => scale;
        public AnimationClip Clip => clip;
    }

    /// <summary>
    /// The view behind the menus: the characters in the arena, with a camera that breathes slowly
    /// from side to side. The buttons are on the left, so the characters stay on the right.
    /// </summary>
    public sealed class OrbitCamera : MonoBehaviour
    {
        [Tooltip("Punto attorno a cui si muove la camera.")]
        [SerializeField] private Vector3 lookAt = new Vector3(1.6f, 2f, -16f);
        [SerializeField, Min(1)] private float radius = 4.6f;
        [SerializeField] private float height = 0.1f;
        [Tooltip("Quanto si sposta da ogni lato.")]
        [SerializeField] private float swayDegrees = 3f;
        [SerializeField, Min(1)] private float swaySeconds = 22f;
        [SerializeField, Range(20, 90)] private float fieldOfView = 35f;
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
