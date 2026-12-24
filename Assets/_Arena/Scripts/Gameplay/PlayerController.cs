using Arena.Combat;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Keyboard and mouse. Keys come from <see cref="ControlsData"/>.</summary>
    public sealed class PlayerController : FighterController
    {
        private const string MouseX = "Mouse X";
        private const string MouseY = "Mouse Y";

        private readonly Fighter _fighter;
        private readonly ControlsData _controls;
        private readonly ShoulderCamera _camera;

        public PlayerController(Fighter fighter, ControlsData controls, ShoulderCamera camera)
        {
            _fighter = fighter;
            _controls = controls;
            _camera = camera;
            Yaw = camera.Yaw;
        }

        public override void Tick(float deltaSeconds)
        {
            _camera.Look(Input.GetAxisRaw(MouseX), Input.GetAxisRaw(MouseY));
            Yaw = _camera.Yaw;
            AimPoint = _camera.AimPoint;

            var direction = new Vector3(Axis(_controls.Left, _controls.Right), 0f, Axis(_controls.Back, _controls.Forward));
            MoveDirection = Quaternion.Euler(0f, Yaw, 0f) * Vector3.ClampMagnitude(direction, 1f);

            foreach (CombatBinding binding in _controls.Combat)
                if (Input.GetKeyDown(binding.Key)) _fighter.TryUse(binding.Input);
        }

        private static float Axis(KeyCode negative, KeyCode positive) =>
            (Input.GetKey(positive) ? 1f : 0f) - (Input.GetKey(negative) ? 1f : 0f);
    }
}
