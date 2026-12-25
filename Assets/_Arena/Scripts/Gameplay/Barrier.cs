using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// A solid obstacle raised by an ability. It stops fighters and enemy projectiles, but not
    /// the crosshair, so its owner can keep aiming at what is behind it.
    /// </summary>
    public sealed class Barrier
    {
        /// <summary>Unity's built-in "Ignore Raycast" layer.</summary>
        private const int IgnoreRaycastLayer = 2;

        private readonly GameObject _object;

        public Barrier(Transform parent, Vector3 ground, Vector3 direction, Vector3 size)
        {
            _object = new GameObject("Barrier") { layer = IgnoreRaycastLayer };
            _object.transform.SetParent(parent, false);
            _object.transform.SetPositionAndRotation(ground, Quaternion.LookRotation(direction));
            var box = _object.AddComponent<BoxCollider>();
            box.size = size;
            box.center = Vector3.up * (size.y / 2f);
            Collider = box;
        }

        public Collider Collider { get; }

        /// <summary>It stops being solid at once, although Unity destroys it at the end of the frame.</summary>
        public void Remove()
        {
            _object.SetActive(false);
            // The tests of the editor run outside Play, where only the immediate way is allowed.
            if (Application.isPlaying) Object.Destroy(_object);
            else Object.DestroyImmediate(_object);
        }
    }
}
