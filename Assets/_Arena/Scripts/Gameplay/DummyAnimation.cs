using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>A training target on a hinge: it falls backwards, and rises when it is in use again.</summary>
    public sealed class DummyAnimation : MonoBehaviour, IFighterAnimation
    {
        [Tooltip("Parte che si piega, con l'origine nel perno.")]
        [SerializeField] private Transform hinge;
        [SerializeField, Range(0, 90)] private float fallDegrees = 80f;
        [SerializeField, Min(1)] private float degreesPerSecond = 260f;
        [Tooltip("Quanto si inclina mentre si sposta, per ogni metro al secondo.")]
        [SerializeField, Min(0)] private float leanDegrees = 2.5f;

        private bool _isDown;
        private Vector3 _lean;
        private float _angle;

        public void Tick(Vector3 velocity, float deltaSeconds)
        {
            _isDown = false;
            Vector3 local = transform.InverseTransformDirection(velocity);
            var lean = new Vector3(local.z, 0f, -local.x) * leanDegrees;
            _lean = Vector3.Lerp(_lean, Vector3.ClampMagnitude(lean, 25f), 8f * deltaSeconds);
        }

        public void Play(AbilityData ability)
        {
        }

        public void Die(float metersAboveGround)
        {
            _isDown = true;
            _lean = Vector3.zero;
            transform.position += Vector3.down * metersAboveGround;
        }

        private void Update()
        {
            _angle = Mathf.MoveTowards(_angle, _isDown ? -fallDegrees : 0f, degreesPerSecond * Time.deltaTime);
            hinge.localRotation = Quaternion.Euler(_angle, 0f, 0f) * Quaternion.Euler(_lean);
        }
    }
}
