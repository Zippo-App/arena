using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Follows the local fighter from behind the right shoulder.</summary>
    public sealed class ShoulderCamera : MonoBehaviour
    {
        private const float MaxAimDistance = 100f;

        private CameraData _data;
        private ISettingsService _settings;
        private Transform _target;
        private Camera _camera;
        private float _menuFieldOfView;
        private float _distance;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }

        /// <summary>The first thing under the crosshair, or a far point in that direction.</summary>
        public Vector3 AimPoint
        {
            get
            {
                // Starts level with the fighter: what stands between camera and fighter is not a target.
                Vector3 start = transform.position + transform.forward * _distance;
                return Physics.Raycast(start, transform.forward, out RaycastHit hit, MaxAimDistance)
                    ? hit.point
                    : start + transform.forward * MaxAimDistance;
            }
        }

        public void Begin(CameraData data, ISettingsService settings, Transform target)
        {
            _data = data;
            _settings = settings;
            _target = target;
            _camera = GetComponent<Camera>();
            _menuFieldOfView = _camera.fieldOfView;
            Yaw = target.eulerAngles.y;
            Follow();
        }

        /// <summary>Moves to another fighter, still looking in the same direction.</summary>
        public void Retarget(Transform target) => _target = target;

        public void Look(float mouseX, float mouseY)
        {
            float degrees = _data.DegreesPerMouseUnit * _settings.GetNumber(SettingIds.CameraSensitivity);
            Yaw = Mathf.Repeat(Yaw + mouseX * degrees, 360f);
            Pitch = Mathf.Clamp(Pitch - mouseY * degrees, _data.MinPitch, _data.MaxPitch);
        }

        private void LateUpdate() => Follow();

        private void OnDestroy()
        {
            if (_camera != null) _camera.fieldOfView = _menuFieldOfView;
        }

        private void Follow()
        {
            // Read every frame, because settings can change during the match.
            _camera.fieldOfView = _settings.GetNumber(SettingIds.CameraFov);
            Quaternion rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 pivot = _target.position + Vector3.up * _data.PivotHeight;
            Vector3 offset = rotation * new Vector3(_data.ShoulderOffset, 0f, -_data.Distance);
            float length = offset.magnitude;

            // The fighter's own collider is ignored, because the cast starts inside it.
            if (Physics.SphereCast(pivot, _data.CollisionRadius, offset / length, out RaycastHit hit, length))
                offset *= hit.distance / length;

            _distance = _data.Distance * offset.magnitude / length;
            transform.SetPositionAndRotation(pivot + offset, rotation);
        }
    }
}
