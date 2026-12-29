using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Data;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Arena.Gameplay
{
    /// <summary>
    /// Shows a character model and moves it with the clips of its <see cref="MotionData"/>. The legs follow the
    /// movement, the chest keeps aiming. Actions, such as gestures and reactions to hits, take the whole body when
    /// standing still and only the upper part when running.
    /// </summary>
    public sealed class FighterAnimation : MonoBehaviour, IFighterAnimation
    {
        /// <summary>From the least to the most important: a weaker action does not interrupt a stronger one.</summary>
        private enum ActionKind { Landing, Reaction, Gesture, Victory, Death }

        private const string HipsBone = "mixamorig:Hips";
        private const string HeadBone = "mixamorig:Head";
        /// <summary>Written by Tools/Blender/animazioni.py, see <see cref="SpinePose"/>.</summary>
        private const string MarkerBone = "mixamorig:HeadTop_End";
        private static readonly string[] FeetBones =
            { "mixamorig:LeftFoot", "mixamorig:RightFoot", "mixamorig:LeftToeBase", "mixamorig:RightToeBase" };

        /// <summary>For each hand, the wrist and the root of the middle finger: the palm is between them.</summary>
        private static readonly string[] PalmBones =
            { "mixamorig:LeftHand", "mixamorig:LeftHandMiddle1", "mixamorig:RightHand", "mixamorig:RightHandMiddle1" };

        private const float ActionBlendSeconds = 0.07f;
        private const float LiftMetersPerSecond = 1.2f;
        private const float ActionReturnSeconds = 0.22f;
        /// <summary>After the recovery the end of a gesture is still shown, if nothing else happens.</summary>
        private const float GestureTailSeconds = 0.45f;
        private const float GestureTailRunningSeconds = 0.12f;
        /// <summary>An ability used again within this time shows its next clip.</summary>
        private const float SequenceSeconds = 1.3f;
        /// <summary>A clip without a windup, such as a dodge, never plays faster than this.</summary>
        private const float MaxClipSpeed = 1.4f;

        private const float AirBlendSeconds = 0.09f;
        private const float AirborneMetersPerSecond = 1.6f;
        /// <summary>Longer than the top of a jump, where the vertical speed is close to zero.</summary>
        private const float AirborneMemorySeconds = 0.18f;
        /// <summary>Vertical speed that shows the first and the last frame of a jump.</summary>
        private const float JumpMetersPerSecond = 6.5f;
        private const float LandingMetersPerSecond = 3.5f;

        /// <summary>Standing still, the feet stay where they are until the aim turns more than this.</summary>
        private const float MaxStandingTwist = 50f;
        /// <summary>More would break the waist: the chest waits for the legs.</summary>
        private const float MaxTwist = 60f;
        private const float StandingTurnDegreesPerSecond = 260f;
        private const float RunningTurnDegreesPerSecond = 540f;
        private const float DodgeTurnDegreesPerSecond = 2200f;
        /// <summary>Small steps on the spot while the feet turn.</summary>
        private const float TurnStepsMetersPerSecond = 1.3f;

        /// <summary>Acceleration that shows the whole lean.</summary>
        private const float LeanAcceleration = 45f;
        private const float LeanSharpness = 9f;
        private const float PitchSharpness = 14f;
        private const float FlinchDegrees = 5f;
        private const float FlinchDegreesPerRecoilMeter = 70f;

        private const float FlipSeconds = 0.45f;
        /// <summary>The body turns around its middle.</summary>
        private const float FlipPivotMeters = 0.95f;

        private const float FallMetersPerSecond = 9f;
        /// <summary>How fast the model comes back after a recoil.</summary>
        private const float RecoilReturn = 14f;
        /// <summary>A hit older than this does not decide how the fighter falls.</summary>
        private const float DeathHitSeconds = 0.4f;

        private const int BaseLayer = 0;
        private const int WholeBodyLayer = 1;
        private const int UpperBodyLayer = 2;

        private const int Idle = 0;
        private const int Tired = 1;
        private const int AirForward = 2;
        private const int AirBack = 3;
        private const int FirstRun = 4;

        [Tooltip("File CHR_ importato.")]
        [SerializeField] private GameObject model;
        [Tooltip("Uno per ogni slot del modello, nello stesso ordine.")]
        [SerializeField] private Material[] materials = Array.Empty<Material>();
        [Tooltip("Ossa del busto, dal bacino al petto.")]
        [SerializeField] private string[] spineBones = Array.Empty<string>();
        [SerializeField] private MotionData motion;

        private Transform _model;
        private Transform[] _spineBones;
        private SpinePose _spine;
        private CharacterCloth _cloth;
        private Renderer[] _parts;
        private Transform _hips;
        private Transform[] _feet;
        private float[] _feetHeights;
        private Transform[] _palms;
        private float _liftMeters;
        private bool _isOnStage;
        private LocomotionBlend _locomotion;
        private PlayableGraph _graph;
        private AnimationLayerMixerPlayable _layers;
        private AnimationMixerPlayable _base;
        private AnimationMixerPlayable _wholeBody;
        private AnimationMixerPlayable _upperBody;
        private readonly List<AnimationClip> _actionClips = new List<AnimationClip>();

        private bool _isActing;
        private ActionKind _kind;
        private int _action;
        private AbilityData _ability;
        private float _actionSeconds;
        private float _actionStrength;
        private float _actionWeight;
        private float[] _actionWeights;
        private AbilityData _lastAbility;
        private float _sinceLastAbility;
        private int _sequence;

        private float _tiredWeight;
        private float _airborneSeconds;
        private float _airWeight;
        private float _airBackWeight;
        private float _fallSpeed;
        private float _yaw;
        private float _legTurn;
        private bool _isTurning;
        private Vector3 _lastVelocity;
        private Vector3 _lean;
        private float _spineWeight = 1f;

        private bool _isDead;
        private float _fallMeters;
        private HitFlash _flash;
        private HitFeel _lastHit;
        private Vector3 _lastHitDirection;
        private float _sinceLastHit = float.PositiveInfinity;
        private float _frozenSeconds;
        private Vector3 _recoil;
        private float _depthMeters;
        private Vector3 _flipAxis;
        private float _flipSecondsLeft;

        /// <summary>A dodge goes where the body moves; a backward dash keeps facing the enemy.</summary>
        private bool IsDodging => _isActing && _kind == ActionKind.Gesture && IsDash && _ability.DashDirection == DashDirection.Movement;
        private bool IsDash => _ability != null && _ability.Delivery == AbilityDelivery.Dash;

        private void Awake()
        {
            GameObject instance = Instantiate(model, transform);
            instance.name = model.name;
            _model = instance.transform;
            Renderer[] parts = instance.GetComponentsInChildren<Renderer>();
            foreach (Renderer part in parts)
            {
                part.sharedMaterials = materials;
                // The bounds of the standing pose would hide the model during wide gestures.
                if (part is SkinnedMeshRenderer skin)
                {
                    skin.localBounds = new Bounds(skin.localBounds.center, Vector3.one * 4f);
                    // Cloth between four bones would break into steps with the two of the lower quality levels.
                    skin.quality = SkinQuality.Bone4;
                }
            }

            _flash = new HitFlash(parts);
            _hips = Find(HipsBone);
            _feet = Array.ConvertAll(FeetBones, Find);
            _feetHeights = Array.ConvertAll(_feet, foot => transform.InverseTransformPoint(foot.position).y);
            if (motion.StartsFromPalms) _palms = Array.ConvertAll(PalmBones, Find);
            _spineBones = Array.ConvertAll(spineBones, Find);
            _spine = new SpinePose(transform, Find(HipsBone), Find(MarkerBone), Find(HeadBone), _spineBones);
            _locomotion = new LocomotionBlend(motion.RunMetersPerSecond, motion.CycleSeconds);
            _cloth = CharacterCloth.Of(transform, _model);
            if (_cloth != null)
            {
                _parts = parts;
                gameObject.AddComponent<ClothFinish>().Cloth = _cloth;
            }

            _yaw = transform.eulerAngles.y;
            BuildGraph(instance);
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
            _cloth?.Dispose();
            _flash?.Dispose();
        }

        public Vector3? Palm
        {
            get
            {
                if (_palms == null) return null;
                Vector3 left = Vector3.Lerp(_palms[0].position, _palms[1].position, 0.6f);
                Vector3 right = Vector3.Lerp(_palms[2].position, _palms[3].position, 0.6f);
                return Vector3.Dot(left - right, transform.forward) > 0f ? left : right;
            }
        }

        public void Tick(FighterPose pose, float deltaSeconds)
        {
            if (_isDead) Rise();

            Vector3 local = transform.InverseTransformDirection(pose.Velocity);
            var ground = new Vector2(local.x, local.z);
            TickTurn(ground, deltaSeconds);
            TickAir(local, deltaSeconds);
            TickLocomotion(ground, pose, deltaSeconds);
            TickAction(deltaSeconds);
            TickLean(pose.Velocity, deltaSeconds);

            _spine.Pitch = Mathf.Lerp(pose.Pitch, _spine.Pitch, Mathf.Exp(-PitchSharpness * deltaSeconds));
            // In a roll the chest follows the body.
            _flipSecondsLeft = Mathf.Max(0f, _flipSecondsLeft - deltaSeconds);
            _spineWeight = Mathf.MoveTowards(_spineWeight, IsDodging || _flipSecondsLeft > 0f ? 0f : 1f, deltaSeconds / ActionBlendSeconds);
            _model.localRotation = FlipRotation() * Quaternion.AngleAxis(_lean.magnitude, _lean) * Quaternion.Euler(0f, _legTurn, 0f);
            _depthMeters = pose.DepthMeters;
            PlaceModel();
        }

        public void Play(AbilityData ability)
        {
            AbilityGesture gesture = motion.GestureOf(ability);
            if (gesture == null) return;
            bool continues = ability == _lastAbility && _sinceLastAbility < SequenceSeconds;
            _sequence = continues ? (_sequence + 1) % gesture.Clips.Count : 0;
            _lastAbility = ability;
            _sinceLastAbility = 0f;

            if (!Begin(ActionKind.Gesture, gesture.Clips[_sequence], 1f)) return;
            _ability = ability;
            // The feet go under the gesture.
            _isTurning = true;
        }

        public void React(Vector3 direction, HitFeel feel, float flashStrength)
        {
            _flash.Begin(flashStrength, feel.FlashSeconds);
            if (_isDead) return;
            _lastHit = feel;
            _lastHitDirection = transform.InverseTransformDirection(direction);
            _sinceLastHit = 0f;
            _recoil = _lastHitDirection * feel.RecoilMeters;
            PlaceModel();
            _spine.Flinch(direction, FlinchDegrees + feel.RecoilMeters * FlinchDegreesPerRecoilMeter);
            if (feel.Reaction != HitReaction.None) Begin(ActionKind.Reaction, ReactionTo(feel), feel.Reaction == HitReaction.Heavy ? 1f : 0.75f);

            if (feel.FreezeSeconds <= _frozenSeconds) return;
            _frozenSeconds = feel.FreezeSeconds;
            _layers.SetSpeed(0d);
        }

        public void Flip(Vector3 velocity)
        {
            if (_isDead) return;
            Vector3 local = transform.InverseTransformDirection(velocity);
            local.y = 0f;
            _flipAxis = Vector3.Cross(Vector3.up, local.sqrMagnitude > 0.01f ? local.normalized : Vector3.forward);
            _flipSecondsLeft = FlipSeconds;
        }

        private Quaternion FlipRotation() =>
            _flipSecondsLeft > 0f
                ? Quaternion.AngleAxis(360f * Mathf.SmoothStep(0f, 1f, 1f - _flipSecondsLeft / FlipSeconds), _flipAxis)
                : Quaternion.identity;

        /// <summary>Repeats a clip instead of standing still, for the characters behind the menus.</summary>
        public void Loop(AnimationClip clip)
        {
            _isOnStage = true;
            Playable idle = _base.GetInput(Idle);
            _graph.Disconnect(_base, Idle);
            idle.Destroy();
            _graph.Connect(AnimationClipPlayable.Create(_graph, motion.OwnVersionOf(clip)), 0, _base, Idle);
            _base.SetInputWeight(Idle, 1f);
        }

        public void Celebrate() => Begin(ActionKind.Victory, motion.Victory, 1f);

        public void Die(float metersAboveGround)
        {
            Unfreeze();
            _recoil = Vector3.zero;
            _flipSecondsLeft = 0f;
            _isDead = true;
            _fallMeters = metersAboveGround;
            Begin(ActionKind.Death, DeathClip(), 1f);
        }

        private void Update()
        {
            float deltaSeconds = Time.deltaTime;
            _flash.Tick(deltaSeconds);
            _spine.Tick(deltaSeconds);
            _sinceLastAbility += deltaSeconds;
            _sinceLastHit += deltaSeconds;
            if (!_isDead)
            {
                Recover(deltaSeconds);
                return;
            }

            TickAction(deltaSeconds);
            _spineWeight = Mathf.MoveTowards(_spineWeight, 0f, deltaSeconds / ActionReturnSeconds);
            _legTurn = Mathf.MoveTowards(_legTurn, 0f, RunningTurnDegreesPerSecond * deltaSeconds);
            _lean = Vector3.MoveTowards(_lean, Vector3.zero, 60f * deltaSeconds);
            _model.localRotation = Quaternion.AngleAxis(_lean.magnitude, _lean) * Quaternion.Euler(0f, _legTurn, 0f);
            _model.localPosition = Vector3.MoveTowards(
                _model.localPosition, Vector3.down * _fallMeters, FallMetersPerSecond * deltaSeconds);
        }

        /// <summary>After the clips.</summary>
        private void LateUpdate()
        {
            _spine.Apply(-Mathf.Clamp(_legTurn, -MaxTwist, MaxTwist), _spineWeight);
            KeepFeetAboveGround(Time.deltaTime);
            if (_cloth == null) return;
            if (IsSeen()) _cloth.Begin(Time.deltaTime);
            else _cloth.Rest();
        }

        /// <summary>By a camera, or by a light that makes its shadow.</summary>
        private bool IsSeen()
        {
            foreach (Renderer part in _parts)
            {
                if (part.isVisible) return true;
            }

            return false;
        }

        /// <summary>
        /// Halfway between two clips, for example from a roll to standing, the legs can be longer than the body is high.
        /// Only the picture moves, and never at once: the body of the game stays where it is.
        /// </summary>
        private void KeepFeetAboveGround(float deltaSeconds)
        {
            // The clips of the old skeleton stay as they are, and sitting on an edge the feet hang below the ground.
            if (_cloth == null || _isOnStage) return;
            float depth = 0f;
            if (_airWeight <= 0f && _depthMeters <= 0f && _flipSecondsLeft <= 0f && !_isDead)
            {
                for (int index = 0; index < _feet.Length; index++)
                    depth = Mathf.Max(depth, _feetHeights[index] - transform.InverseTransformPoint(_feet[index].position).y);
            }

            _liftMeters = Mathf.MoveTowards(_liftMeters, depth, LiftMetersPerSecond * deltaSeconds);
            _hips.position += transform.up * (_liftMeters * transform.lossyScale.y);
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
            PlaceModel();
        }

        private void PlaceModel()
        {
            Vector3 pivot = Vector3.up * FlipPivotMeters;
            _model.localPosition = _recoil + Vector3.down * _depthMeters + pivot - FlipRotation() * pivot;
        }

        private void Unfreeze()
        {
            _frozenSeconds = 0f;
            _layers.SetSpeed(1d);
        }

        private void Rise()
        {
            _isDead = false;
            _isActing = false;
            _actionWeight = 0f;
            _model.localPosition = Vector3.zero;
            _yaw = transform.eulerAngles.y;
            _lastVelocity = Vector3.zero;
        }

        /// <summary>Standing still the feet keep their place, then catch up with small steps. Running they go with the aim.</summary>
        private void TickTurn(Vector2 ground, float deltaSeconds)
        {
            float yaw = transform.eulerAngles.y;
            _legTurn = Mathf.DeltaAngle(0f, _legTurn - Mathf.DeltaAngle(_yaw, yaw));
            _yaw = yaw;

            if (IsDodging && ground.sqrMagnitude > 1f)
            {
                float direction = Mathf.Atan2(ground.x, ground.y) * Mathf.Rad2Deg;
                _legTurn = Mathf.DeltaAngle(0f, Mathf.MoveTowardsAngle(_legTurn, direction, DodgeTurnDegreesPerSecond * deltaSeconds));
                return;
            }

            bool isRunning = _locomotion.RunWeight > 0.4f && !_isTurning;
            if (Mathf.Abs(_legTurn) > MaxStandingTwist) _isTurning = true;
            if (!isRunning && !_isTurning) return;
            float speed = isRunning || IsActingOnTheSpot ? RunningTurnDegreesPerSecond : StandingTurnDegreesPerSecond;
            // Never left behind by a fast turn of the aim.
            speed = Mathf.Max(speed, (Mathf.Abs(_legTurn) - MaxStandingTwist) * 20f);
            _legTurn = Mathf.MoveTowards(_legTurn, 0f, speed * deltaSeconds);
            if (Mathf.Abs(_legTurn) < 1f) _isTurning = false;
        }

        private bool IsActingOnTheSpot => _isActing && _kind == ActionKind.Gesture;

        private void TickAir(Vector3 velocity, float deltaSeconds)
        {
            bool wasAirborne = _airborneSeconds > 0f;
            // At the top of a jump the vertical speed is zero for a moment.
            _airborneSeconds = Mathf.Abs(velocity.y) > AirborneMetersPerSecond ? AirborneMemorySeconds : _airborneSeconds - deltaSeconds;
            // On the ground again: no need to wait for the memory of the jump.
            if (_fallSpeed > AirborneMetersPerSecond && velocity.y > -0.5f && velocity.y < AirborneMetersPerSecond) _airborneSeconds = 0f;
            bool isAirborne = _airborneSeconds > 0f;

            if (wasAirborne && !isAirborne && _fallSpeed > LandingMetersPerSecond)
                Begin(ActionKind.Landing, motion.Land, Mathf.InverseLerp(LandingMetersPerSecond * 0.5f, JumpMetersPerSecond, _fallSpeed));
            _fallSpeed = isAirborne ? Mathf.Max(0f, -velocity.y) : 0f;

            _airWeight = Mathf.MoveTowards(_airWeight, isAirborne ? 1f : 0f, deltaSeconds / AirBlendSeconds);
            if (!isAirborne) return;
            _airBackWeight = Mathf.MoveTowards(_airBackWeight, velocity.z < -1f ? 1f : 0f, deltaSeconds / AirBlendSeconds);
            float moment = Mathf.InverseLerp(JumpMetersPerSecond, -JumpMetersPerSecond, velocity.y);
            SetMoment(AirForward, motion.AirForward, moment);
            SetMoment(AirBack, motion.AirBack, moment);
        }

        private void TickLocomotion(Vector2 ground, FighterPose pose, float deltaSeconds)
        {
            bool stepsOnTheSpot = _isTurning && ground.sqrMagnitude < 0.25f && !IsActingOnTheSpot;
            _locomotion.Tick(stepsOnTheSpot ? new Vector2(0f, TurnStepsMetersPerSecond) : ground, _frozenSeconds > 0f ? 0f : deltaSeconds);
            _tiredWeight = Mathf.MoveTowards(_tiredWeight, pose.IsTired ? 1f : 0f, deltaSeconds / 0.3f);

            float standing = (1f - _airWeight) * (1f - _locomotion.RunWeight);
            _base.SetInputWeight(Idle, standing * (1f - _tiredWeight));
            _base.SetInputWeight(Tired, standing * _tiredWeight);
            _base.SetInputWeight(AirForward, _airWeight * (1f - _airBackWeight));
            _base.SetInputWeight(AirBack, _airWeight * _airBackWeight);
            for (int index = 0; index < MotionData.Directions; index++)
            {
                _base.SetInputWeight(FirstRun + index, (1f - _airWeight) * _locomotion.RunWeight * _locomotion.Weights[index]);
                SetMoment(FirstRun + index, motion.Runs[index], _locomotion.Phase);
            }
        }

        private void SetMoment(int input, AnimationClip clip, float moment) => _base.GetInput(input).SetTime(clip.length * moment);

        /// <summary>The body bends towards where it accelerates, and into the curves.</summary>
        private void TickLean(Vector3 velocity, float deltaSeconds)
        {
            var ground = new Vector3(velocity.x, 0f, velocity.z);
            Vector3 smooth = Vector3.Lerp(ground, _lastVelocity, Mathf.Exp(-LeanSharpness * deltaSeconds));
            Vector3 acceleration = transform.InverseTransformDirection((smooth - _lastVelocity) / deltaSeconds);
            _lastVelocity = smooth;
            Vector3 towards = Vector3.ClampMagnitude(acceleration / LeanAcceleration, 1f);
            Vector3 lean = IsDodging || _airWeight > 0f ? Vector3.zero : Vector3.Cross(Vector3.up, towards) * motion.LeanDegrees;
            _lean = Vector3.Lerp(lean, _lean, Mathf.Exp(-LeanSharpness * deltaSeconds));
        }

        /// <summary>Returns false when something more important is going on.</summary>
        private bool Begin(ActionKind kind, AnimationClip clip, float strength)
        {
            if (_isActing && _kind > kind) return false;
            _isActing = true;
            _kind = kind;
            _action = _actionClips.IndexOf(clip);
            _ability = null;
            _actionSeconds = 0f;
            _actionStrength = strength;
            return true;
        }

        private void TickAction(float deltaSeconds)
        {
            _actionWeight = _isActing
                ? Mathf.MoveTowards(_actionWeight, _actionStrength, deltaSeconds / ActionBlendSeconds)
                : Mathf.MoveTowards(_actionWeight, 0f, deltaSeconds / ActionReturnSeconds);
            if (_isActing) MoveAction(deltaSeconds);

            float legs = _kind == ActionKind.Death || IsDash ? 1f : (1f - _locomotion.RunWeight) * (1f - _airWeight);
            // Eased, so the body does not start and stop at once.
            float weight = Mathf.SmoothStep(0f, 1f, _actionWeight);
            _layers.SetInputWeight(WholeBodyLayer, weight * legs);
            _layers.SetInputWeight(UpperBodyLayer, weight);
        }

        private void MoveAction(float deltaSeconds)
        {
            _actionSeconds += deltaSeconds;
            float length = _actionClips[_action].length;
            float moment = _actionSeconds;
            float end = length - ActionReturnSeconds;
            if (_ability != null)
            {
                float recovery = _ability.RecoverySeconds;
                if (_ability.WindupSeconds <= 0f) recovery = Mathf.Max(recovery, length / MaxClipSpeed);
                moment = GestureTiming.ClipSeconds(_actionSeconds, _ability.WindupSeconds, recovery, length);
                bool isStanding = _locomotion.RunWeight < 0.1f;
                end = IsDash ? recovery - ActionBlendSeconds
                    : _ability.WindupSeconds + recovery + (isStanding ? GestureTailSeconds : GestureTailRunningSeconds);
            }

            // A frozen action jumps forward at the end, so the hit of the ability keeps its moment.
            if (_frozenSeconds <= 0f)
            {
                _wholeBody.GetInput(_action).SetTime(Mathf.Min(moment, length));
                _upperBody.GetInput(_action).SetTime(Mathf.Min(moment, length));
            }

            // With the layers hidden there is nothing to blend from.
            float step = _actionWeight <= deltaSeconds / ActionBlendSeconds ? 1f : deltaSeconds / ActionBlendSeconds;
            Blend(_actionWeights, _action, step);
            for (int index = 0; index < _actionWeights.Length; index++)
            {
                _wholeBody.SetInputWeight(index, _actionWeights[index]);
                _upperBody.SetInputWeight(index, _actionWeights[index]);
            }

            if (_kind != ActionKind.Death && _actionSeconds >= end) _isActing = false;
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

        private AnimationClip ReactionTo(HitFeel feel)
        {
            Vector3 push = _lastHitDirection;
            if (Mathf.Abs(push.x) > Mathf.Abs(push.z)) return push.x > 0f ? motion.HitLeft : motion.HitRight;
            if (push.z > 0f) return motion.HitBack;
            return feel.Reaction == HitReaction.Heavy ? motion.HitHeavy : motion.HitFront;
        }

        private AnimationClip DeathClip()
        {
            if (_sinceLastHit > DeathHitSeconds) return motion.DeathBack;
            if (_lastHitDirection.z > 0.5f) return motion.DeathForward;
            return _lastHit.Reaction == HitReaction.Heavy ? motion.DeathThrown : motion.DeathBack;
        }

        private void BuildGraph(GameObject instance)
        {
            if (!instance.TryGetComponent(out Animator animator)) animator = instance.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            _graph = PlayableGraph.Create(name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _layers = AnimationLayerMixerPlayable.Create(_graph, 3);

            var baseClips = new List<AnimationClip> { motion.Idle, motion.Tired, motion.AirForward, motion.AirBack };
            baseClips.AddRange(motion.Runs);
            _base = Mixer(BaseLayer, baseClips);
            // Only the standing clips go on by themselves.
            for (int index = AirForward; index < baseClips.Count; index++) _base.GetInput(index).SetSpeed(0d);

            _actionClips.AddRange(new[]
            {
                motion.Land, motion.HitFront, motion.HitHeavy, motion.HitLeft, motion.HitRight, motion.HitBack,
                motion.DeathThrown, motion.DeathBack, motion.DeathForward, motion.Victory
            }.Concat(motion.Gestures.SelectMany(gesture => gesture.Clips)).Distinct());
            _wholeBody = Mixer(WholeBodyLayer, _actionClips);
            _upperBody = Mixer(UpperBodyLayer, _actionClips);
            for (int index = 0; index < _actionClips.Count; index++)
            {
                _wholeBody.GetInput(index).SetSpeed(0d);
                _upperBody.GetInput(index).SetSpeed(0d);
            }
            _actionWeights = new float[_actionClips.Count];

            _base.SetInputWeight(Idle, 1f);
            _layers.SetInputWeight(BaseLayer, 1f);
            _layers.SetLayerMaskFromAvatarMask(UpperBodyLayer, UpperBodyMask());

            AnimationPlayableOutput.Create(_graph, "Model", animator).SetSourcePlayable(_layers);
            _graph.Play();
        }

        private AnimationMixerPlayable Mixer(int layer, IReadOnlyList<AnimationClip> clips)
        {
            AnimationMixerPlayable mixer = AnimationMixerPlayable.Create(_graph, clips.Count);
            for (int index = 0; index < clips.Count; index++)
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
                mask.SetTransformActive(index, bones[index].IsChildOf(_spineBones[0]));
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

        private Transform Find(string boneName)
        {
            foreach (Transform bone in _model.GetComponentsInChildren<Transform>())
                if (bone.name == boneName) return bone;
            throw new MissingReferenceException($"Osso '{boneName}' non trovato in {_model.name}");
        }
    }
}
