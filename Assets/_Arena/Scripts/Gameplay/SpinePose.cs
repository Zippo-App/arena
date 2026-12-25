using System;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Adjusts the chest after the clips: it keeps facing the aim whatever the legs do, looks up and down,
    /// and bends away from the hits.
    /// </summary>
    public sealed class SpinePose
    {
        /// <summary>Part of the vertical aim taken by the back. The head takes some more.</summary>
        private const float BackPitch = 0.5f;
        private const float HeadPitch = 0.3f;
        private const float MaxPitch = 50f;
        private const float FlinchStiffness = 260f;
        private const float FlinchDamping = 20f;
        private const float MaxFlinch = 28f;

        private readonly Transform _root;
        private readonly Transform _rig;
        private readonly Transform _hips;
        private readonly Transform _hipsOfTheChest;
        private readonly Transform _head;
        private readonly Transform[] _spine;
        private Vector2 _flinch;
        private Vector2 _flinchSpeed;

        /// <summary>
        /// In every clip the marker bone, which moves nothing, is turned like the hips. The marker follows the
        /// gestures of the upper body and the hips do not, so their difference is the correction for the chest.
        /// </summary>
        public SpinePose(Transform root, Transform hips, Transform marker, Transform head, Transform[] spine)
        {
            _root = root;
            _rig = hips.parent;
            _hips = hips;
            _hipsOfTheChest = marker;
            _head = head;
            _spine = spine;
        }

        /// <summary>Towards the aim, in degrees. Positive looks up.</summary>
        public float Pitch { get; set; }

        /// <summary>The direction is horizontal, in world space.</summary>
        public void Flinch(Vector3 direction, float degrees)
        {
            Vector3 local = _root.InverseTransformDirection(direction);
            _flinchSpeed += new Vector2(local.x, local.z) * (degrees * Mathf.Sqrt(FlinchStiffness) * 1.8f);
        }

        public void Tick(float deltaSeconds)
        {
            // Small steps, so the spring is stable at low frame rates.
            int steps = Mathf.Clamp(Mathf.CeilToInt(deltaSeconds * 120f), 1, 12);
            float step = Mathf.Min(deltaSeconds, 0.1f) / steps;
            for (int index = 0; index < steps; index++)
            {
                _flinchSpeed -= (_flinch * FlinchStiffness + _flinchSpeed * FlinchDamping) * step;
                _flinch = Vector2.ClampMagnitude(_flinch + _flinchSpeed * step, MaxFlinch);
            }
        }

        /// <summary>After the clips. The twist brings the chest back from the turn of the legs, in degrees.</summary>
        public void Apply(float twist, float weight)
        {
            if (weight <= 0f) return;

            Quaternion chest = _hipsOfTheChest.localRotation * Quaternion.Inverse(_hips.localRotation);
            Quaternion correction = _rig.rotation * chest * Quaternion.Inverse(_rig.rotation);
            float pitch = Mathf.Clamp(Pitch, -MaxPitch, MaxPitch);
            Quaternion bend = Quaternion.AngleAxis(-pitch * BackPitch, _root.right)
                * Quaternion.AngleAxis(_flinch.y, _root.right) * Quaternion.AngleAxis(-_flinch.x, _root.forward);
            Quaternion total = bend * Quaternion.AngleAxis(twist, _root.up) * correction;

            Quaternion part = Quaternion.Slerp(Quaternion.identity, total, weight / _spine.Length);
            foreach (Transform bone in _spine) bone.rotation = part * bone.rotation;
            _head.rotation = Quaternion.AngleAxis(-pitch * HeadPitch * weight, _root.right) * _head.rotation;
        }
    }
}
