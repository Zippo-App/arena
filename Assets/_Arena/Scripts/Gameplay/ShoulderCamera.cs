using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Follows the local fighter from behind the right shoulder.</summary>
    public sealed class ShoulderCamera : MonoBehaviour
    {
        private const float MaxAimDistance = 100f;
        private const float ChestHeight = 1.1f;

        private CameraData _data;
        private FeelData _feel;
        private ISettingsService _settings;
        private Transform _target;
        private Camera _camera;
        private float _menuFieldOfView;
        private float _distance;
        private Vector3 _position;
        private Quaternion _rotation;
        private float _trauma;
        private float _shakeSeconds;
        private float _extraFov;
        private float _introSeconds;
        private float _introSecondsLeft;
        private bool _isOutro;
        private float _outroSeconds;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }

        public Vector3 TargetPosition => _target.position;

        /// <summary>Starts level with the fighter: what stands between camera and fighter is not a target.</summary>
        public Vector3 AimOrigin => _position + _rotation * Vector3.forward * _distance;

        /// <summary>The first thing under the crosshair, or a far point in that direction. Shakes never move it.</summary>
        public Vector3 AimPoint
        {
            get
            {
                Vector3 forward = _rotation * Vector3.forward;
                Vector3 start = AimOrigin;
                return Physics.Raycast(start, forward, out RaycastHit hit, MaxAimDistance)
                    ? hit.point
                    : start + forward * MaxAimDistance;
            }
        }

        public void Begin(CameraData data, FeelData feel, ISettingsService settings, Transform target)
        {
            _data = data;
            _feel = feel;
            _settings = settings;
            _target = target;
            _camera = GetComponent<Camera>();
            _menuFieldOfView = _camera.fieldOfView;
            Yaw = target.eulerAngles.y;
            Follow();
        }

        /// <summary>Moves to another fighter, still looking in the same direction.</summary>
        public void Retarget(Transform target) => _target = target;

        /// <summary>Looks straight ahead in this direction.</summary>
        public void Face(float yaw)
        {
            Yaw = yaw;
            Pitch = 0f;
        }

        /// <summary>Goes around the fighter, from the face to the shoulder.</summary>
        public void BeginIntro(float seconds)
        {
            _introSeconds = seconds;
            _introSecondsLeft = seconds;
            Follow();
        }

        /// <summary>Turns slowly around the fighter, until the match is closed.</summary>
        public void BeginOutro() => _isOutro = true;

        /// <summary>From 0 to 1. Shakes add up, but never over the limit.</summary>
        public void Shake(float amount) => _trauma = Mathf.Min(1f, _trauma + amount);

        /// <summary>Widens the view for a moment, or narrows it with a negative value.</summary>
        public void Kick(float degrees)
        {
            if (Mathf.Abs(degrees) > Mathf.Abs(_extraFov)) _extraFov = degrees * _settings.GetNumber(SettingIds.CameraShake);
        }

        public void Look(float mouseX, float mouseY)
        {
            float degrees = _data.DegreesPerMouseUnit * _settings.GetNumber(SettingIds.CameraSensitivity);
            Yaw = Mathf.Repeat(Yaw + mouseX * degrees, 360f);
            Pitch = Mathf.Clamp(Pitch - mouseY * degrees, _data.MinPitch, _data.MaxPitch);
        }

        private void LateUpdate()
        {
            // Real time: at the end of the match the game slows down but the camera does not.
            float deltaSeconds = Time.unscaledDeltaTime;
            _trauma = Mathf.Max(0f, _trauma - _feel.ShakeDecay * deltaSeconds);
            _shakeSeconds += deltaSeconds;
            _extraFov = Mathf.Lerp(_extraFov, 0f, _feel.FovReturnPerSecond * deltaSeconds);
            _introSecondsLeft = Mathf.Max(0f, _introSecondsLeft - deltaSeconds);
            if (_isOutro) _outroSeconds += deltaSeconds;
            Follow();
        }

        private void OnDestroy()
        {
            if (_camera != null) _camera.fieldOfView = _menuFieldOfView;
        }

        private void Follow()
        {
            // Read every frame, because settings can change during the match.
            _camera.fieldOfView = _settings.GetNumber(SettingIds.CameraFov) + _extraFov;
            _rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 pivot = _target.position + Vector3.up * _data.PivotHeight;
            Vector3 offset = _rotation * new Vector3(_data.ShoulderOffset, 0f, -_data.Distance);
            float length = offset.magnitude;

            // The fighter's own collider is ignored, because the cast starts inside it.
            if (Physics.SphereCast(pivot, _data.CollisionRadius, offset / length, out RaycastHit hit, length))
                offset *= hit.distance / length;

            _distance = _data.Distance * offset.magnitude / length;
            _position = pivot + offset;
            if (_isOutro) ShowAround(OutroAngle(), 1f);
            else if (_introSecondsLeft > 0f) ShowAround(IntroAngle(), Mathf.SmoothStep(0f, 1f, _introSecondsLeft / _introSeconds));
            else transform.SetPositionAndRotation(_position, _rotation);
            ApplyShake();
        }

        private float IntroAngle() => Mathf.Lerp(0f, _data.IntroDegrees, Mathf.SmoothStep(0f, 1f, _introSecondsLeft / _introSeconds));

        private float OutroAngle() => _data.OutroDegreesPerSecond * _outroSeconds;

        /// <summary>Looks at the fighter from an angle. With an amount of zero it is the normal view.</summary>
        private void ShowAround(float degrees, float amount)
        {
            Vector3 chest = _target.position + Vector3.up * ChestHeight;
            Quaternion turn = Quaternion.Euler(8f, Yaw + degrees, 0f);
            Vector3 back = turn * Vector3.back;
            float distance = _data.ShowDistance;
            if (Physics.SphereCast(chest, _data.CollisionRadius, back, out RaycastHit hit, distance)) distance = hit.distance;
            transform.SetPositionAndRotation(
                Vector3.Lerp(_position, chest + back * distance, amount), Quaternion.Slerp(_rotation, turn, amount));
        }

        /// <summary>Smooth waves instead of random jumps, stronger than linear when the shake is strong.</summary>
        private void ApplyShake()
        {
            float strength = _trauma * _trauma * _settings.GetNumber(SettingIds.CameraShake);
            if (strength <= 0f) return;
            float time = _shakeSeconds * _feel.ShakePerSecond;
            var offset = new Vector3(Mathf.Sin(time * 1.7f), Mathf.Sin(time * 2.3f + 1f), 0f) * (_feel.ShakeMeters * strength);
            var turn = new Vector3(Mathf.Sin(time * 1.9f + 2f), Mathf.Sin(time * 1.3f), Mathf.Sin(time * 1.1f + 4f)) * (_feel.ShakeDegrees * strength);
            transform.SetPositionAndRotation(
                transform.position + transform.rotation * offset, transform.rotation * Quaternion.Euler(turn));
        }
    }
}
