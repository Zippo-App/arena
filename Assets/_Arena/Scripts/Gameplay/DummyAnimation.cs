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

        [Tooltip("Quanto si piega quando viene colpito, per ogni metro di contraccolpo.")]
        [SerializeField, Min(0)] private float recoilDegrees = 130f;

        private bool _isDown;
        private Vector3 _lean;
        private float _angle;
        private HitFlash _flash;

        public Vector3? Palm => null;

        private void Awake() => _flash = new HitFlash(GetComponentsInChildren<Renderer>());

        public void Tick(FighterPose pose, float deltaSeconds)
        {
            _isDown = false;
            Vector3 local = transform.InverseTransformDirection(pose.Velocity);
            var lean = new Vector3(local.z, 0f, -local.x) * leanDegrees;
            _lean = Vector3.Lerp(_lean, Vector3.ClampMagnitude(lean, 25f), 8f * deltaSeconds);
        }

        public void Play(AbilityData ability)
        {
        }

        public void Flip(Vector3 velocity)
        {
        }

        public void Celebrate()
        {
        }

        public void React(Vector3 direction, HitFeel feel, float flashStrength)
        {
            _flash.Begin(flashStrength, feel.FlashSeconds);
            Vector3 local = transform.InverseTransformDirection(direction);
            // It swings away from the hit and comes back on its own.
            _lean = Vector3.ClampMagnitude(_lean + new Vector3(local.z, 0f, -local.x) * (feel.RecoilMeters * recoilDegrees), 40f);
        }

        public void Die(float metersAboveGround)
        {
            _isDown = true;
            _lean = Vector3.zero;
            transform.position += Vector3.down * metersAboveGround;
        }

        private void Update()
        {
            _flash.Tick(Time.deltaTime);
            _angle = Mathf.MoveTowards(_angle, _isDown ? -fallDegrees : 0f, degreesPerSecond * Time.deltaTime);
            hinge.localRotation = Quaternion.Euler(_angle, 0f, 0f) * Quaternion.Euler(_lean);
        }
    }
}
