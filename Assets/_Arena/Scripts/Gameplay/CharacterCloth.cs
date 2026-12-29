using System;
using System.Collections.Generic;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Moves the hood, the mantle and the robe of a character. The bones of the cloth are in the model and tell
    /// everything with their name, such as "Cloth_Mantle_3_2": piece, column, row. Only for show: no colliders,
    /// nothing that the rules of the game can see.
    /// </summary>
    public sealed class CharacterCloth
    {
        public const string Prefix = "Cloth_";

        // Shape, shape at the hem, bend, weight, drag, slack at the hem, how deep it sinks.
        private static readonly Dictionary<string, ClothSolver.Fabric> Fabrics = new Dictionary<string, ClothSolver.Fabric>
        {
            // Stiff wool that rests on the head and is late when the head turns.
            ["Hood"] = new ClothSolver.Fabric(0.18f, 0.16f, 0.5f, 0.35f, 5f, 0.05f, 0.004f),
            ["Mantle"] = new ClothSolver.Fabric(0.05f, 0.02f, 0.25f, 0.8f, 3f, 0.3f),
            ["Robe"] = new ClothSolver.Fabric(0.06f, 0.012f, 0.2f, 0.9f, 2.5f, 0.55f),
            ["Flap"] = new ClothSolver.Fabric(0.08f, 0.03f, 0.4f, 1f, 2.5f, 0.3f)
        };

        /// <summary>
        /// Joints at the two ends, radius in meters, and how far the limb hangs in the pose the cloth was made for.
        /// The head is larger than it is, so that the hood never comes closer than it was sewn.
        /// </summary>
        private static readonly (string from, string to, float radius, float hangDegrees)[] Limbs =
        {
            ("Hips", "Spine1", 0.13f, 0f), ("Spine1", "Neck", 0.13f, 0f), ("Head", "HeadTop_End", 0.2f, 0f),
            ("LeftShoulder", "LeftArm", 0.085f, 0f), ("RightShoulder", "RightArm", 0.085f, 0f),
            ("LeftArm", "LeftForeArm", 0.08f, 31f), ("RightArm", "RightForeArm", 0.08f, 31f),
            ("LeftForeArm", "LeftHand", 0.075f, 46f), ("RightForeArm", "RightHand", 0.075f, 46f),
            ("LeftUpLeg", "LeftLeg", 0.115f, 0f), ("RightUpLeg", "RightLeg", 0.115f, 0f),
            ("LeftLeg", "LeftFoot", 0.095f, 0f), ("RightLeg", "RightFoot", 0.095f, 0f)
        };

        private const string BonePrefix = "mixamorig:";
        /// <summary>Part of the movement of the fighter that the cloth feels.</summary>
        private const float FeltMovement = 0.3f;
        /// <summary>More than this in one frame is not a movement: the fighter was put somewhere else.</summary>
        private const float TeleportMeters = 1.5f;
        private const float FloorClearance = 0.015f;
        /// <summary>The robe is cut open at the front: each side goes with its leg, or a step would leave it behind the thigh.</summary>
        private const float RobeFollowsLeg = 0.6f;
        private const float RobeHalfWidth = 0.2f;

        private readonly Transform _fighter;
        private readonly Transform[] _bones;
        private readonly Transform[] _anchors;
        private readonly Vector3[] _inAnchor;
        private readonly Transform[] _legs;
        private readonly Vector3[] _inLeg;
        private readonly float[] _legShare;
        private readonly Quaternion[] _anchorRest;
        private readonly Quaternion[] _boneRest;
        private readonly (Transform from, Transform to)[] _limbs;
        private readonly ClothSolver _solver;
        private Vector3 _lastPosition;
        private bool _isReady;

        /// <returns>Null when the model has no cloth.</returns>
        public static CharacterCloth Of(Transform fighter, Transform model)
        {
            var bones = new List<Transform>();
            foreach (Transform bone in model.GetComponentsInChildren<Transform>())
            {
                if (bone.name.StartsWith(Prefix, StringComparison.Ordinal)) bones.Add(bone);
            }

            return bones.Count == 0 ? null : new CharacterCloth(fighter, model, bones.ToArray());
        }

        /// <summary>To be created while the model is still in the pose of its file.</summary>
        private CharacterCloth(Transform fighter, Transform model, Transform[] bones)
        {
            _fighter = fighter;
            _bones = bones;
            int count = bones.Length;
            _anchors = new Transform[count];
            _inAnchor = new Vector3[count];
            _legs = new Transform[count];
            _inLeg = new Vector3[count];
            _legShare = new float[count];
            _anchorRest = new Quaternion[count];
            _boneRest = new Quaternion[count];
            var names = new string[count];
            var rest = new Vector3[count];
            var isFixed = new bool[count];
            var fabric = new ClothSolver.Fabric[count];
            Quaternion toModel = Quaternion.Inverse(model.rotation);
            for (int i = 0; i < count; i++)
            {
                names[i] = bones[i].name.Substring(Prefix.Length);
                _anchors[i] = bones[i].parent;
                _inAnchor[i] = _anchors[i].InverseTransformPoint(bones[i].position);
                _anchorRest[i] = toModel * _anchors[i].rotation;
                _boneRest[i] = toModel * bones[i].rotation;
                rest[i] = model.InverseTransformPoint(bones[i].position);
                // The hood is sewn all along the neck: both ends of each of its rows.
                isFixed[i] = names[i].EndsWith("_0", StringComparison.Ordinal) || _anchors[i].name == BonePrefix + "Neck";
                fabric[i] = FabricOf(names[i]);
            }

            var joints = new Dictionary<string, Transform>();
            foreach (Transform joint in model.GetComponentsInChildren<Transform>()) joints[joint.name] = joint;
            Transform left = joints[BonePrefix + "LeftUpLeg"], right = joints[BonePrefix + "RightUpLeg"];
            Vector3 middle = model.InverseTransformPoint((left.position + right.position) * 0.5f);
            float leftSide = Mathf.Sign(model.InverseTransformPoint(left.position).x - middle.x);
            for (int i = 0; i < count; i++)
            {
                if (!names[i].StartsWith("Robe", StringComparison.Ordinal) || isFixed[i]) continue;
                float side = (rest[i].x - middle.x) * leftSide;
                _legs[i] = side > 0f ? left : right;
                _inLeg[i] = _legs[i].InverseTransformPoint(bones[i].position);
                _legShare[i] = RobeFollowsLeg * Mathf.Clamp01(Mathf.Abs(side) / RobeHalfWidth * 2f);
            }

            _limbs = new (Transform, Transform)[Limbs.Length];
            var body = new ClothSolver.Capsule[Limbs.Length];
            for (int i = 0; i < Limbs.Length; i++)
            {
                _limbs[i] = (joints[BonePrefix + Limbs[i].from], joints[BonePrefix + Limbs[i].to]);
                Vector3 from = model.InverseTransformPoint(_limbs[i].from.position);
                Vector3 to = model.InverseTransformPoint(_limbs[i].to.position);
                body[i] = new ClothSolver.Capsule { From = from, To = to, Radius = Limbs[i].radius };
            }

            Hang(body);
            _solver = new ClothSolver(names, rest, isFixed, fabric, body);
            for (int i = 0; i < Limbs.Length; i++) _solver.Bodies[i].Radius = Limbs[i].radius;
        }

        /// <summary>After the pose of the frame is complete.</summary>
        public void Tick(float deltaSeconds)
        {
            // Behind the menus the characters are larger: the cloth is computed at its own size.
            float scale = _fighter.lossyScale.y;
            float toCloth = 1f / scale;
            for (int i = 0; i < _bones.Length; i++)
            {
                Vector3 target = _anchors[i].TransformPoint(_inAnchor[i]);
                if (_legs[i] != null) target = Vector3.Lerp(target, _legs[i].TransformPoint(_inLeg[i]), _legShare[i]);
                _solver.Targets[i] = target * toCloth;
            }

            float floor = _fighter.position.y * toCloth;
            for (int i = 0; i < _limbs.Length; i++)
            {
                _solver.Bodies[i].From = _limbs[i].from.position * toCloth;
                _solver.Bodies[i].To = _limbs[i].to.position * toCloth;
                // Sitting on an edge the legs hang below the feet of the fighter.
                floor = Mathf.Min(floor, _solver.Bodies[i].To.y - 0.1f);
            }

            Vector3 position = _fighter.position * toCloth;
            Vector3 moved = position - _lastPosition;
            _lastPosition = position;
            if (!_isReady || moved.sqrMagnitude > TeleportMeters * TeleportMeters)
            {
                _solver.Reset();
                _isReady = true;
            }
            else
            {
                _solver.Carry(moved * (1f - FeltMovement));
                _solver.Tick(deltaSeconds, floor + FloorClearance);
            }

            for (int i = 0; i < _bones.Length; i++)
            {
                Quaternion turn = _solver.Turn(i, _anchors[i].rotation * Quaternion.Inverse(_anchorRest[i]));
                _bones[i].SetPositionAndRotation(_solver.Positions[i] * scale, turn * _boneRest[i]);
            }
        }

        private static ClothSolver.Fabric FabricOf(string name)
        {
            foreach (KeyValuePair<string, ClothSolver.Fabric> fabric in Fabrics)
            {
                if (name.StartsWith(fabric.Key, StringComparison.Ordinal)) return fabric.Value;
            }

            throw new ArgumentException("Pezzo di stoffa sconosciuto: " + name);
        }

        /// <summary>The model is saved with its arms out, but the mantle was made over arms that hang.</summary>
        private static void Hang(ClothSolver.Capsule[] body)
        {
            for (int i = 0; i < Limbs.Length; i++)
            {
                if (Limbs[i].hangDegrees == 0f) continue;
                Vector3 along = body[i].To - body[i].From;
                float radians = Limbs[i].hangDegrees * Mathf.Deg2Rad;
                Vector3 hanging = along * Mathf.Cos(radians) + Vector3.down * (along.magnitude * Mathf.Sin(radians));
                // The forearm begins where the arm, two places before in the list, ends.
                if (Limbs[i].from.EndsWith("ForeArm", StringComparison.Ordinal)) body[i].From = body[i - 2].To;
                body[i].To = body[i].From + hanging;
            }
        }
    }
}
