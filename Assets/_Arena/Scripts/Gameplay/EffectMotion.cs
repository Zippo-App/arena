using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Makes a piece of an effect grow, turn, tremble and disappear. It starts again every time the effect
    /// is taken from the pool. The scale of the ability is on the parent, so it is never touched.
    /// </summary>
    public sealed class EffectMotion : MonoBehaviour
    {
        [Tooltip("Attesa prima di comparire.")]
        [SerializeField, Min(0)] private float delaySeconds;
        [SerializeField, Min(0)] private float growSeconds = 0.15f;
        [Tooltip("Scala da cui parte, asse per asse. Con Y a 0 esce dal terreno.")]
        [SerializeField] private Vector3 startScale = Vector3.zero;
        [Tooltip("Da dove arriva, rispetto alla misura dell'effetto. Con Y a -1 la roccia sale da sotto terra senza deformarsi.")]
        [SerializeField] private Vector3 startOffset;
        [Tooltip("Dove va mentre sparisce, rispetto alla misura dell'effetto.")]
        [SerializeField] private Vector3 endOffset;
        [Tooltip("Quanto supera la misura finale prima di assestarsi.")]
        [SerializeField, Range(0, 1)] private float overshoot;

        [Tooltip("Dopo quanti secondi sparisce. Con 0 resta.")]
        [SerializeField, Min(0)] private float holdSeconds;
        [SerializeField, Min(0.01f)] private float shrinkSeconds = 0.2f;
        [SerializeField] private Vector3 endScale = Vector3.one;
        [Tooltip("Si consuma a pezzi mentre sparisce.")]
        [SerializeField] private bool dissolves = true;

        [SerializeField] private Vector3 degreesPerSecond;
        [Tooltip("Tremolio in altezza, per il fuoco.")]
        [SerializeField, Range(0, 1)] private float flicker;
        [SerializeField, Min(0)] private float flickerPerSecond = 9f;

        private static readonly int Dissolve = Shader.PropertyToID("_Dissolve");

        private Renderer _renderer;
        private MaterialPropertyBlock _properties;
        private float _dissolved;
        private Vector3 _scale;
        private Vector3 _position;
        private bool _moves;
        private Quaternion _rotation;
        private float _seconds;

        private void Awake()
        {
            _scale = transform.localScale;
            _rotation = transform.localRotation;
            _position = transform.localPosition;
            _moves = startOffset != Vector3.zero || endOffset != Vector3.zero;
            _renderer = GetComponent<Renderer>();
            _properties = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            _seconds = 0f;
            transform.localRotation = _rotation;
            Apply();
        }

        private void Update()
        {
            _seconds += Time.deltaTime;
            transform.localRotation = _rotation * Quaternion.Euler(degreesPerSecond * _seconds);
            Apply();
        }

        private void Apply()
        {
            float seconds = _seconds - delaySeconds;
            Vector3 scale;
            float gone = 0f;
            if (seconds < 0f) scale = Vector3.zero;
            else if (holdSeconds > 0f && seconds > growSeconds + holdSeconds)
            {
                gone = Mathf.Clamp01((seconds - growSeconds - holdSeconds) / shrinkSeconds);
                scale = gone < 1f ? Vector3.Lerp(Vector3.one, endScale, gone) : Vector3.zero;
            }
            else scale = Vector3.LerpUnclamped(startScale, Vector3.one, Grow(seconds));

            if (flicker > 0f) scale.y *= 1f + flicker * Mathf.Sin(_seconds * flickerPerSecond * Mathf.PI * 2f);
            transform.localScale = Vector3.Scale(_scale, scale);
            if (_moves) transform.localPosition = _position + (gone > 0f ? endOffset * (gone * gone) : startOffset * (1f - Grow(Mathf.Max(seconds, 0f))));
            if (dissolves) SetDissolve(gone);
        }

        private void SetDissolve(float amount)
        {
            if (_renderer == null || Mathf.Approximately(amount, _dissolved)) return;
            _dissolved = amount;
            // The same block also carries the light of StructureHighlight.
            _renderer.GetPropertyBlock(_properties);
            _properties.SetFloat(Dissolve, amount);
            // Without properties the renderer goes back to the faster shared path.
            _renderer.SetPropertyBlock(amount > 0f ? _properties : null);
        }

        /// <summary>Fast start and hard stop, with an optional bounce.</summary>
        private float Grow(float seconds)
        {
            if (seconds >= growSeconds) return 1f;
            float progress = seconds / growSeconds;
            float eased = 1f - (1f - progress) * (1f - progress);
            return eased + overshoot * Mathf.Sin(progress * Mathf.PI);
        }
    }
}
