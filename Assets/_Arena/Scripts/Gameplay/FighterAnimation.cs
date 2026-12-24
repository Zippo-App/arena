using System;
using System.Collections.Generic;
using Arena.Data;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Arena.Gameplay
{
    /// <summary>The clip played for an ability.</summary>
    [Serializable]
    public sealed class FighterGesture
    {
        [SerializeField] private AbilityData ability;
        [SerializeField] private AnimationClip clip;

        public AbilityData Ability => ability;
        public AnimationClip Clip => clip;
    }

    /// <summary>
    /// Shows a character model and moves it. The legs follow the movement while the chest keeps aiming.
    /// Gestures take the whole body when standing still and only the upper part when running.
    /// </summary>
    public sealed class FighterAnimation : MonoBehaviour, IFighterAnimation
    {
        private const float BlendSeconds = 0.1f;
        private const float GestureBlendSeconds = 0.06f;
        private const float TurnDegreesPerSecond = 720f;
        /// <summary>The legs never turn more than this from the aim, to keep the waist natural.</summary>
        private const float MaxLegTurn = 65f;
        private const float RunningMetersPerSecond = 0.6f;
        private const float AirborneMetersPerSecond = 1.6f;
        /// <summary>Longer than the top of a jump, where the vertical speed is close to zero.</summary>
        private const float AirborneMemorySeconds = 0.18f;
        private const float FallMetersPerSecond = 9f;
        /// <summary>How fast the model comes back after a recoil.</summary>
        private const float RecoilReturn = 14f;

        private const int Idle = 0;
        private const int Run = 1;
        private const int Jump = 2;
        private const int Death = 3;

        private const int BaseLayer = 0;
        private const int WholeBodyLayer = 1;
        private const int UpperBodyLayer = 2;

        [Header("Modello")]
        [Tooltip("File CHR_ importato.")]
        [SerializeField] private GameObject model;
        [Tooltip("Uno per ogni slot del modello, nello stesso ordine.")]
        [SerializeField] private Material[] materials = Array.Empty<Material>();
        [Tooltip("Ossa del busto, dal bacino al petto.")]
        [SerializeField] private string[] spineBones = Array.Empty<string>();

        [Header("Movimento")]
        [SerializeField] private AnimationClip idle;
        [SerializeField] private AnimationClip run;
        [SerializeField] private AnimationClip jump;
        [SerializeField] private AnimationClip death;
        [Tooltip("Velocità a cui la corsa non scivola.")]
        [SerializeField, Min(0.1f)] private float runMetersPerSecond = 6f;

        [Header("Abilità, con il colpo al 40% della clip")]
        [SerializeField] private List<FighterGesture> gestures = new List<FighterGesture>();

        private readonly float[] _baseWeights = { 1f, 0f, 0f, 0f };
        private Transform _model;
        private Transform[] _spine;
        private PlayableGraph _graph;
        private AnimationLayerMixerPlayable _layers;
        private AnimationMixerPlayable _base;
        private AnimationMixerPlayable _wholeBody;
        private AnimationMixerPlayable _upperBody;
        private float[] _gestureWeights;

        private int _gesture = -1;
        private AbilityData _ability;
        private float _gestureSeconds;
        private float _gestureWeight;
        private float _runWeight;
        private float _airborneSeconds;
        private float _legTurn;
        private float _spineTurn;
        private float _fallMeters;
        private bool _isDead;
        private HitFlash _flash;
        private float _frozenSeconds;
        private Vector3 _recoil;

        private bool IsDashing => _ability != null && _ability.Delivery == AbilityDelivery.Dash;

        private void Awake()
        {
            GameObject instance = Instantiate(model, transform);
            instance.name = model.name;
            _model = instance.transform;
            foreach (Renderer part in instance.GetComponentsInChildren<Renderer>())
            {
                part.sharedMaterials = materials;
                // The bounds of the standing pose would hide the model during wide gestures.
                if (part is SkinnedMeshRenderer skin) skin.localBounds = new Bounds(skin.localBounds.center, Vector3.one * 4f);
            }

            _flash = new HitFlash(instance.GetComponentsInChildren<Renderer>());
            _spine = Array.ConvertAll(spineBones, bone => Find(_model, bone));
            BuildGraph(instance);
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        public void Tick(Vector3 velocity, float deltaSeconds)
        {
            var horizontal = new Vector3(velocity.x, 0f, velocity.z);
            float speed = horizontal.magnitude;
            bool isRunning = speed > RunningMetersPerSecond;
            // At the top of a jump the vertical speed is zero for a moment.
            _airborneSeconds = Mathf.Abs(velocity.y) > AirborneMetersPerSecond ? AirborneMemorySeconds : _airborneSeconds - deltaSeconds;

            TickGesture(deltaSeconds);
            int state = _airborneSeconds > 0f ? Jump : isRunning ? Run : Idle;
            BlendBase(state, deltaSeconds);

            float angle = isRunning ? Vector3.SignedAngle(transform.forward, horizontal, Vector3.up) : 0f;
            bool isBackwards = Mathf.Abs(angle) > 100f;
            _base.GetInput(Run).SetSpeed((isBackwards ? -1f : 1f) * Mathf.Clamp(speed / runMetersPerSecond, 0.5f, 1.6f));
            TurnLegs(angle, isBackwards, deltaSeconds);

            _runWeight = Mathf.MoveTowards(_runWeight, state == Idle ? 0f : 1f, deltaSeconds / BlendSeconds);
            _layers.SetInputWeight(WholeBodyLayer, _gestureWeight * (IsDashing ? 1f : 1f - _runWeight));
            _layers.SetInputWeight(UpperBodyLayer, _gestureWeight);
        }

        public void Play(AbilityData ability)
        {
            int index = gestures.FindIndex(gesture => gesture.Ability == ability);
            if (index < 0 || _isDead) return;
            _gesture = index;
            _ability = ability;
            _gestureSeconds = 0f;
        }

        public void React(Vector3 direction, HitFeel feel, float flashStrength)
        {
            _flash.Begin(flashStrength, feel.FlashSeconds);
            if (_isDead) return;
            _recoil = transform.InverseTransformDirection(direction) * feel.RecoilMeters;
            _model.localPosition = _recoil;
            if (feel.FreezeSeconds <= _frozenSeconds) return;
            _frozenSeconds = feel.FreezeSeconds;
            _layers.SetSpeed(0d);
        }

        public void Die(float metersAboveGround)
        {
            Unfreeze();
            _recoil = Vector3.zero;
            _isDead = true;
            _gesture = -1;
            _fallMeters = metersAboveGround;
            _base.GetInput(Death).SetTime(0d);
            _base.GetInput(Death).SetSpeed(1d);
        }

        private void Update()
        {
            float deltaSeconds = Time.deltaTime;
            _flash.Tick(deltaSeconds);
            if (!_isDead)
            {
                Recover(deltaSeconds);
                return;
            }
            BlendBase(Death, deltaSeconds);
            _gestureWeight = Mathf.MoveTowards(_gestureWeight, 0f, deltaSeconds / BlendSeconds);
            _layers.SetInputWeight(WholeBodyLayer, 0f);
            _layers.SetInputWeight(UpperBodyLayer, _gestureWeight);
            TurnLegs(0f, false, deltaSeconds);
            _model.localPosition = Vector3.MoveTowards(
                _model.localPosition, Vector3.down * _fallMeters, FallMetersPerSecond * deltaSeconds);
        }

        private void Recover(float deltaSeconds)
        {
            if (_frozenSeconds > 0f)
            {
                _frozenSeconds -= deltaSeconds;
                if (_frozenSeconds > 0f) return;
                Unfreeze();
            }
            if (_recoil == Vector3.zero) return;
            _recoil = _recoil.sqrMagnitude > 0.0001f ? Vector3.Lerp(_recoil, Vector3.zero, RecoilReturn * deltaSeconds) : Vector3.zero;
            _model.localPosition = _recoil;
        }

        private void Unfreeze()
        {
            _frozenSeconds = 0f;
            _layers.SetSpeed(1d);
        }

        /// <summary>After the clips: turns the chest back towards the aim.</summary>
        private void LateUpdate()
        {
            if (Mathf.Abs(_spineTurn) < 0.1f) return;
            Quaternion turn = Quaternion.AngleAxis(-_spineTurn / _spine.Length, Vector3.up);
            foreach (Transform bone in _spine) bone.rotation = turn * bone.rotation;
        }

        private void TickGesture(float deltaSeconds)
        {
            bool isPlaying = _gesture >= 0;
            _gestureWeight = Mathf.MoveTowards(_gestureWeight, isPlaying ? 1f : 0f, deltaSeconds / (isPlaying ? GestureBlendSeconds : BlendSeconds));
            if (!isPlaying)
            {
                if (_gestureWeight <= 0f) _ability = null;
                return;
            }

            _gestureSeconds += deltaSeconds;
            double clipSeconds = GestureTiming.ClipSeconds(
                _gestureSeconds, _ability.WindupSeconds, _ability.RecoverySeconds, gestures[_gesture].Clip.length);
            // A frozen gesture jumps forward at the end, so the hit of the ability keeps its moment.
            if (_frozenSeconds <= 0f)
            {
                _wholeBody.GetInput(_gesture).SetTime(clipSeconds);
                _upperBody.GetInput(_gesture).SetTime(clipSeconds);
            }

            // With the layers hidden there is nothing to blend from.
            float step = _gestureWeight <= deltaSeconds / GestureBlendSeconds ? 1f : deltaSeconds / GestureBlendSeconds;
            Blend(_gestureWeights, _gesture, step);
            Apply(_wholeBody, _gestureWeights);
            Apply(_upperBody, _gestureWeights);

            if (_gestureSeconds >= _ability.WindupSeconds + _ability.RecoverySeconds) _gesture = -1;
        }

        private void TurnLegs(float angle, bool isBackwards, float deltaSeconds)
        {
            float legs = isBackwards ? Mathf.DeltaAngle(180f, angle) : angle;
            // A dodge goes where the body moves; a backward dash keeps facing the enemy.
            bool turnsWholeBody = IsDashing && _ability.DashDirection == DashDirection.Movement;
            float target = turnsWholeBody ? angle
                : IsDashing ? 0f
                : Mathf.Clamp(legs, -MaxLegTurn, MaxLegTurn);

            _legTurn = turnsWholeBody
                ? Mathf.MoveTowardsAngle(_legTurn, target, TurnDegreesPerSecond * 3f * deltaSeconds)
                : Mathf.MoveTowards(Mathf.DeltaAngle(0f, _legTurn), target, TurnDegreesPerSecond * deltaSeconds);
            _spineTurn = turnsWholeBody || _isDead ? 0f : Mathf.Clamp(_legTurn, -MaxLegTurn, MaxLegTurn);
            _model.localRotation = Quaternion.Euler(0f, _legTurn, 0f);
        }

        private void BlendBase(int state, float deltaSeconds)
        {
            if (state == Jump && _baseWeights[Jump] <= 0f) _base.GetInput(Jump).SetTime(0d);
            Blend(_baseWeights, state, deltaSeconds / BlendSeconds);
            Apply(_base, _baseWeights);
        }

        /// <summary>The weights always add up to 1.</summary>
        private static void Blend(float[] weights, int target, float step)
        {
            float total = 0f;
            for (int index = 0; index < weights.Length; index++)
            {
                weights[index] = Mathf.MoveTowards(weights[index], index == target ? 1f : 0f, step);
                total += weights[index];
            }
            for (int index = 0; index < weights.Length && total > 0f; index++) weights[index] /= total;
        }

        private static void Apply(AnimationMixerPlayable mixer, float[] weights)
        {
            for (int index = 0; index < weights.Length; index++) mixer.SetInputWeight(index, weights[index]);
        }

        private void BuildGraph(GameObject instance)
        {
            if (!instance.TryGetComponent(out Animator animator)) animator = instance.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            _graph = PlayableGraph.Create(name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _layers = AnimationLayerMixerPlayable.Create(_graph, 3);

            _base = Mixer(BaseLayer, new[] { idle, run, jump, death });
            _base.GetInput(Death).SetSpeed(0d);
            AnimationClip[] clips = gestures.ConvertAll(gesture => gesture.Clip).ToArray();
            _wholeBody = Mixer(WholeBodyLayer, clips);
            _upperBody = Mixer(UpperBodyLayer, clips);
            for (int index = 0; index < clips.Length; index++)
            {
                // The time of a gesture comes from its ability.
                _wholeBody.GetInput(index).SetSpeed(0d);
                _upperBody.GetInput(index).SetSpeed(0d);
            }
            _gestureWeights = new float[clips.Length];

            _base.SetInputWeight(Idle, 1f);
            _layers.SetInputWeight(BaseLayer, 1f);
            _layers.SetLayerMaskFromAvatarMask(UpperBodyLayer, UpperBodyMask());

            AnimationPlayableOutput.Create(_graph, "Model", animator).SetSourcePlayable(_layers);
            _graph.Play();
        }

        private AnimationMixerPlayable Mixer(int layer, AnimationClip[] clips)
        {
            AnimationMixerPlayable mixer = AnimationMixerPlayable.Create(_graph, clips.Length);
            for (int index = 0; index < clips.Length; index++)
                _graph.Connect(AnimationClipPlayable.Create(_graph, clips[index]), 0, mixer, index);
            _graph.Connect(mixer, 0, _layers, layer);
            return mixer;
        }

        private AvatarMask UpperBodyMask()
        {
            Transform[] bones = _model.GetComponentsInChildren<Transform>();
            var mask = new AvatarMask { transformCount = bones.Length };
            for (int index = 0; index < bones.Length; index++)
            {
                mask.SetTransformPath(index, PathOf(bones[index]));
                mask.SetTransformActive(index, bones[index].IsChildOf(_spine[0]));
            }
            return mask;
        }

        private string PathOf(Transform bone)
        {
            string path = bone == _model ? string.Empty : bone.name;
            for (Transform parent = bone.parent; bone != _model && parent != _model; parent = parent.parent)
                path = parent.name + "/" + path;
            return path;
        }

        private static Transform Find(Transform root, string boneName)
        {
            foreach (Transform bone in root.GetComponentsInChildren<Transform>())
                if (bone.name == boneName) return bone;
            throw new MissingReferenceException($"Osso '{boneName}' non trovato in {root.name}");
        }
    }
}
