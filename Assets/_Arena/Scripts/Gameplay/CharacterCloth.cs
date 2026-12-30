using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Moves the hood, the mantle and the robe of a character. The bones of the cloth are in the model and tell
    /// everything with their name, such as "Cloth_Mantle_3_2": piece, column, row. Only for show: no colliders,
    /// nothing that the rules of the game can see.
    /// </summary>
    public sealed class CharacterCloth : IDisposable
    {
        /// <summary>A limb that takes the cloth along, and how much it hangs in the pose the cloth was made for.</summary>
        private struct Limb
        {
            public Transform From, To;
            public int Anchor;
            public Vector3 RestDirection;
        }

        public const string Prefix = "Cloth_";
        private const string BonePrefix = "mixamorig:";

        /// <summary>The model is saved with its arms out, but the mantle was made over arms that hang this much.</summary>
        private const float ArmHangDegrees = 31f, ForearmHangDegrees = 46f;
        /// <summary>The robe is cut open at the front: each side goes with its leg, or a step would leave it behind the thigh.</summary>
        private const float RobeFollowsLeg = 0.6f, RobeHalfWidth = 0.1f;
        /// <summary>The mantle goes with the arm where it rests on it, up to this far from the bone. Its front and back do not.</summary>
        private const float MantleFollowsArm = 0.65f, OnTheArmMeters = 0.1f, OffTheArmMeters = 0.2f;
        /// <summary>Part of the movement of the fighter that the cloth feels.</summary>
        private const float FeltMovement = 0.3f;
        /// <summary>More than this in one frame is not a movement: the fighter was put somewhere else.</summary>
        private const float TeleportMeters = 1.5f;
        /// <summary>In a run the forearms swing against the robe: at full strength they would throw it between the legs.</summary>
        private const float ForearmRobePush = 0.1f;
        private const float FloorClearance = 0.05f;

        private readonly Transform _fighter;
        private readonly Transform[] _bones;
        private readonly Quaternion[] _boneRests;
        private readonly Transform[] _anchors;
        private readonly Quaternion[] _inverseAnchorRests;
        private readonly Limb[] _limbs;
        private readonly (Transform from, Transform to, float radius)[] _body;
        private readonly ClothSolver _solver;
        private Vector3 _lastPosition;
        private float _scale;
        private bool _isMoving;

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
            var joints = new Dictionary<string, Transform>();
            foreach (Transform joint in model.GetComponentsInChildren<Transform>()) joints[joint.name] = joint;
            Transform Joint(string name) => joints[BonePrefix + name];
            Vector3 Rest(Transform joint) => model.InverseTransformPoint(joint.position);
            Quaternion toModel = Quaternion.Inverse(model.rotation);

            _anchors = new[] { Joint("Hips"), Joint("Spine2"), Joint("Neck"), Joint("Head") };
            _inverseAnchorRests = Array.ConvertAll(_anchors, anchor => Quaternion.Inverse(toModel * anchor.rotation));
            _limbs = new[]
            {
                LimbOf(Joint("LeftUpLeg"), Joint("LeftLeg"), 0, 0f), LimbOf(Joint("RightUpLeg"), Joint("RightLeg"), 0, 0f),
                LimbOf(Joint("LeftArm"), Joint("LeftForeArm"), 1, ArmHangDegrees),
                LimbOf(Joint("RightArm"), Joint("RightForeArm"), 1, ArmHangDegrees)
            };
            Limb LimbOf(Transform from, Transform to, int anchor, float hangDegrees) => new Limb
            {
                From = from, To = to, Anchor = anchor, RestDirection = Hang(Rest(to) - Rest(from), hangDegrees)
            };

            var anchorRests = new float3[_anchors.Length + _limbs.Length];
            for (int i = 0; i < _anchors.Length; i++) anchorRests[i] = Rest(_anchors[i]);
            for (int i = 0; i < _limbs.Length; i++) anchorRests[_anchors.Length + i] = Rest(_limbs[i].From);

            // Larger than the body, because a point never has to stay farther than where it was sewn.
            _body = new[]
            {
                (Joint("Hips"), Joint("Spine1"), 0.2f), (Joint("Spine1"), Joint("Neck"), 0.2f),
                (Joint("Head"), Joint("HeadTop_End"), 0.2f),
                (Joint("LeftShoulder"), Joint("LeftArm"), 0.09f), (Joint("RightShoulder"), Joint("RightArm"), 0.09f),
                // The side of the chest, up to the armpit: with an arm raised the mantle would fall behind it.
                (Joint("Spine1"), Joint("LeftArm"), 0.16f), (Joint("Spine1"), Joint("RightArm"), 0.16f),
                (Joint("LeftUpLeg"), Joint("LeftLeg"), 0.165f), (Joint("RightUpLeg"), Joint("RightLeg"), 0.165f),
                (Joint("LeftLeg"), Joint("LeftFoot"), 0.15f), (Joint("RightLeg"), Joint("RightFoot"), 0.15f),
                (Joint("LeftArm"), Joint("LeftForeArm"), 0.1f), (Joint("RightArm"), Joint("RightForeArm"), 0.1f),
                (Joint("LeftForeArm"), Joint("LeftHand"), 0.08f), (Joint("RightForeArm"), Joint("RightHand"), 0.08f)
            };
            ClothSolver.Capsule[] restBody = Array.ConvertAll(_body, part => new ClothSolver.Capsule
            {
                From = Rest(part.from), To = Rest(part.to), Radius = part.radius,
                RobePush = part.from.name.EndsWith("ForeArm", StringComparison.Ordinal) ? ForearmRobePush : 1f,
                Limb = !part.from.name.EndsWith("Leg", StringComparison.Ordinal) ? 0
                    : _anchors.Length + (part.from.name.Contains("Left") ? 0 : 1)
            });
            HangArms(restBody);

            _boneRests = Array.ConvertAll(bones, bone => toModel * bone.rotation);
            var points = new ClothSolver.Point[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                string name = bones[i].name.Substring(Prefix.Length);
                Vector3 rest = Rest(bones[i]);
                int anchor = Array.IndexOf(_anchors, bones[i].parent);
                float leftwards = Vector3.Dot(rest - Rest(_anchors[0]), (Rest(_limbs[0].From) - Rest(_limbs[1].From)).normalized);
                points[i] = new ClothSolver.Point
                {
                    Name = name, Rest = rest, Fabric = FabricOf(name), Anchor = anchor, Limb = anchor,
                    // The hood is sewn all along the neck: both ends of each of its rows.
                    IsFixed = name.EndsWith("_0", StringComparison.Ordinal) || bones[i].parent == _anchors[2]
                };
                bool isRobe = name.StartsWith("Robe", StringComparison.Ordinal);
                if (!isRobe && !name.StartsWith("Mantle", StringComparison.Ordinal)) continue;
                points[i].Limb = _anchors.Length + (isRobe ? 0 : 2) + (leftwards > 0f ? 0 : 1);
                points[i].LimbShare = isRobe
                    ? RobeFollowsLeg * Mathf.Clamp01(Mathf.Abs(leftwards) / RobeHalfWidth)
                    : MantleFollowsArm * Mathf.InverseLerp(OffTheArmMeters, OnTheArmMeters,
                        DistanceTo(restBody[restBody.Length - (leftwards > 0f ? 4 : 3)], rest));
                if (points[i].IsFixed) points[i].LimbShare = 0f;
            }

            _solver = new ClothSolver(points, anchorRests, restBody);
        }

        public void Dispose() => _solver.Dispose();

        /// <summary>Nobody sees it: the cloth stops, and starts again from its shape.</summary>
        public void Rest() => _solver.Reset();

        /// <summary>After the pose of the frame is complete. The cloth of all the characters moves at the same time.</summary>
        public void Begin(float deltaSeconds)
        {
            // Behind the menus the characters are larger: the cloth is computed at its own size.
            _scale = _fighter.lossyScale.y;
            float toCloth = 1f / _scale;
            for (int i = 0; i < _anchors.Length; i++)
            {
                Quaternion turn = _anchors[i].rotation * _inverseAnchorRests[i];
                _solver.Anchors[i] = new ClothSolver.Anchor { Position = _anchors[i].position * toCloth, Turn = turn };
            }

            for (int i = 0; i < _limbs.Length; i++)
            {
                Limb limb = _limbs[i];
                Vector3 from = limb.From.position;
                Quaternion carried = _solver.Anchors[limb.Anchor].Turn;
                // Only where the limb points: a forearm that turns the arm around itself does not turn the cloth.
                Quaternion swing = Quaternion.FromToRotation(carried * limb.RestDirection, limb.To.position - from);
                _solver.Anchors[_anchors.Length + i] =
                    new ClothSolver.Anchor { Position = from * toCloth, Turn = swing * carried };
            }

            float floor = _fighter.position.y * toCloth;
            for (int i = 0; i < _body.Length; i++)
            {
                Vector3 to = _body[i].to.position * toCloth;
                _solver.Bodies[i] = new ClothSolver.Capsule
                {
                    From = _body[i].from.position * toCloth, To = to, Radius = _body[i].radius
                };
                // Sitting on an edge the legs hang below the feet of the fighter.
                floor = Mathf.Min(floor, to.y - 0.1f);
            }

            Vector3 position = _fighter.position * toCloth;
            Vector3 moved = position - _lastPosition;
            _lastPosition = position;
            if (moved.sqrMagnitude > TeleportMeters * TeleportMeters) _solver.Reset();
            _solver.Begin(deltaSeconds, floor + FloorClearance, moved * (1f - FeltMovement));
            _isMoving = true;
        }

        /// <summary>Puts the bones where the cloth is. Nothing between <see cref="Begin"/> and this can move the character.</summary>
        public void Finish()
        {
            if (!_isMoving) return;
            _isMoving = false;
            _solver.Finish();
            for (int i = 0; i < _bones.Length; i++)
            {
                _bones[i].SetPositionAndRotation((Vector3)_solver.Positions[i] * _scale, (Quaternion)_solver.Turns[i] * _boneRests[i]);
            }
        }

        private static ClothSolver.Fabric FabricOf(string name)
        {
            // Shape, shape at the hem, bend, weight, drag, slack at the hem, how deep it sinks.
            // The hood is stiff wool that rests on the head and is late when the head turns.
            if (name.StartsWith("Hood", StringComparison.Ordinal)) return new ClothSolver.Fabric(0.18f, 0.16f, 0.5f, 0.35f, 5f, 0.05f, 0.004f);
            if (name.StartsWith("Mantle", StringComparison.Ordinal)) return new ClothSolver.Fabric(0.07f, 0.03f, 0.25f, 0.8f, 3f, 0.2f);
            if (name.StartsWith("Robe", StringComparison.Ordinal)) return new ClothSolver.Fabric(0.06f, 0.012f, 0.2f, 0.9f, 2.5f, 0.55f);
            if (name.StartsWith("Flap", StringComparison.Ordinal)) return new ClothSolver.Fabric(0.08f, 0.03f, 0.4f, 1f, 2.5f, 0.3f);
            throw new ArgumentException("Pezzo di stoffa sconosciuto: " + name);
        }

        private static Vector3 Hang(Vector3 along, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return along * Mathf.Cos(radians) + Vector3.down * (along.magnitude * Mathf.Sin(radians));
        }

        private static float DistanceTo(ClothSolver.Capsule limb, Vector3 point)
        {
            Vector3 along = limb.To - limb.From, from = limb.From;
            return Vector3.Distance(point, from + along * Mathf.Clamp01(Vector3.Dot(point - from, along) / along.sqrMagnitude));
        }

        /// <summary>The last four parts of the body are the arms, then the forearms.</summary>
        private static void HangArms(ClothSolver.Capsule[] body)
        {
            for (int arm = body.Length - 4; arm < body.Length - 2; arm++)
            {
                Vector3 upper = Hang(body[arm].To - body[arm].From, ArmHangDegrees);
                Vector3 lower = Hang(body[arm + 2].To - body[arm + 2].From, ForearmHangDegrees);
                body[arm].To = body[arm].From + (float3)upper;
                body[arm + 2].From = body[arm].To;
                body[arm + 2].To = body[arm].To + (float3)lower;
            }
        }
    }
}
