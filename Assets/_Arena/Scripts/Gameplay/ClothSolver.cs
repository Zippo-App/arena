using System.Collections.Generic;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Moves the points of hanging cloth: hood, mantle, robe. Each point has weight, keeps its distance from its
    /// neighbours, is pulled back to the shape the cloth was sewn in and stays out of the body. Only for show.
    /// </summary>
    public sealed class ClothSolver
    {
        /// <summary>How a piece of cloth behaves. Pulls are a share of the distance closed in 1/60 of a second.</summary>
        public readonly struct Fabric
        {
            public readonly float Shape, ShapeAtHem, Bend, Weight, Drag, SlackAtHem;
            /// <summary>Resting on a part of the body it follows, the cloth goes at most this deep under the shape it was sewn in.</summary>
            public readonly float SinkMeters;

            public Fabric(float shape, float shapeAtHem, float bend, float weight, float drag, float slackAtHem,
                float sinkMeters = float.PositiveInfinity)
            {
                Shape = shape;
                ShapeAtHem = shapeAtHem;
                Bend = bend;
                Weight = weight;
                Drag = drag;
                SlackAtHem = slackAtHem;
                SinkMeters = sinkMeters;
            }
        }

        /// <summary>A part of the body, from one joint to the next.</summary>
        public struct Capsule
        {
            public Vector3 From, To;
            public float Radius;
        }

        private struct Link
        {
            public int A, B;
            public float Length, Stiffness;
            public bool IsLimit;
        }

        private const float StepSeconds = 1f / 60f;
        private const int MaxSteps = 4;
        private const int Iterations = 5;
        private const float GravityMetersPerSecond2 = 9.81f;
        /// <summary>Two pieces sewn side by side open at most this much more than at rest.</summary>
        private const float SeamSlackMeters = 0.05f;

        /// <summary>Cloth sewn farther than this from a part of the body never meets it: the hood and the knees.</summary>
        private const float NeverMeetsMeters = 0.5f;
        /// <summary>Cloth that rests on the body may sink this little into its own thickness.</summary>
        private const float RestShare = 0.97f;

        private readonly int _count;
        private readonly Vector3[] _rest;
        private readonly bool[] _isFixed;
        private readonly Fabric[] _fabric;
        private readonly float[] _shape;
        private readonly float[] _slack;
        private readonly int[] _before, _after, _above, _below;
        /// <summary>1 when the normal of the cloth points away from the body, or -1.</summary>
        private readonly float[] _outside;
        private readonly Quaternion[] _restFrames;
        private readonly Vector3[] _previous;
        private readonly Vector3[] _lastTargets;
        private readonly Vector3[] _stepTargets;
        private readonly List<Link> _links = new List<Link>();
        private readonly List<Vector2Int> _edges = new List<Vector2Int>();
        private readonly Capsule[] _lastBodies;
        private readonly Capsule[] _stepBodies;
        /// <summary>Distance that each point keeps from each capsule: cloth that touches the body at rest may go on touching it.</summary>
        private readonly float[,] _clearance;
        /// <summary>For each capsule, the points and the edges that can meet it.</summary>
        private readonly int[][] _near;
        private readonly Vector2Int[][] _nearEdges;

        public Vector3[] Positions { get; }
        /// <summary>Where each point would be if the cloth were rigid. Written by the caller before every tick.</summary>
        public Vector3[] Targets { get; }
        public Capsule[] Bodies { get; }

        /// <param name="names">Piece, column and row of each point, such as "RobeB_3_2". Row 0 is sewn.</param>
        /// <param name="restBodies">The body in the pose the cloth was made for.</param>
        public ClothSolver(string[] names, Vector3[] rest, bool[] isFixed, Fabric[] fabric, Capsule[] restBodies)
        {
            _count = names.Length;
            _rest = rest;
            _isFixed = isFixed;
            _fabric = fabric;
            _shape = new float[_count];
            _slack = new float[_count];
            _before = new int[_count];
            _after = new int[_count];
            _above = new int[_count];
            _below = new int[_count];
            _outside = new float[_count];
            _restFrames = new Quaternion[_count];
            _previous = new Vector3[_count];
            _lastTargets = new Vector3[_count];
            _stepTargets = new Vector3[_count];
            Positions = new Vector3[_count];
            Targets = new Vector3[_count];
            Bodies = new Capsule[restBodies.Length];
            _lastBodies = new Capsule[restBodies.Length];
            _stepBodies = new Capsule[restBodies.Length];
            _clearance = new float[_count, restBodies.Length];

            Weave(names);
            var meets = new bool[_count, restBodies.Length];
            for (int i = 0; i < _count; i++)
            {
                _restFrames[i] = Frame(_rest, i, Quaternion.identity);
                float closest = float.PositiveInfinity;
                for (int b = 0; b < restBodies.Length; b++)
                {
                    float distance = Vector3.Distance(_rest[i], Closest(restBodies[b], _rest[i]));
                    _clearance[i, b] = Mathf.Min(restBodies[b].Radius, distance * RestShare);
                    meets[i, b] = distance < NeverMeetsMeters;
                    if (distance >= closest) continue;
                    closest = distance;
                    Vector3 away = _rest[i] - Closest(restBodies[b], _rest[i]);
                    _outside[i] = Vector3.Dot(Normal(_rest, i), away) < 0f ? -1f : 1f;
                }
            }

            _near = new int[restBodies.Length][];
            _nearEdges = new Vector2Int[restBodies.Length][];
            for (int b = 0; b < restBodies.Length; b++)
            {
                var points = new List<int>();
                for (int i = 0; i < _count; i++)
                {
                    if (!_isFixed[i] && meets[i, b]) points.Add(i);
                }

                _near[b] = points.ToArray();
                _nearEdges[b] = _edges.FindAll(edge => meets[edge.x, b] && meets[edge.y, b]).ToArray();
            }
        }

        /// <summary>Puts the cloth back in its shape: after a jump to another place, or when it appears.</summary>
        public void Reset()
        {
            for (int i = 0; i < _count; i++) Positions[i] = _previous[i] = _lastTargets[i] = Targets[i];
            for (int b = 0; b < Bodies.Length; b++) _lastBodies[b] = Bodies[b];
        }

        /// <summary>The cloth follows a part of the movement of the fighter without swinging, or a run would lift it like a flag.</summary>
        public void Carry(Vector3 offset)
        {
            for (int i = 0; i < _count; i++)
            {
                Positions[i] += offset;
                _previous[i] += offset;
            }
        }

        public void Tick(float deltaSeconds, float floorHeight)
        {
            if (deltaSeconds <= 0f) return;
            int steps = Mathf.Clamp(Mathf.CeilToInt(deltaSeconds / StepSeconds - 0.01f), 1, MaxSteps);
            float seconds = Mathf.Min(deltaSeconds, MaxSteps * StepSeconds) / steps;
            for (int step = 1; step <= steps; step++)
            {
                // A fast arm would jump over the cloth if it moved all at once.
                float share = (float)step / steps;
                for (int i = 0; i < _count; i++) _stepTargets[i] = Vector3.Lerp(_lastTargets[i], Targets[i], share);
                for (int b = 0; b < Bodies.Length; b++)
                {
                    _stepBodies[b].From = Vector3.Lerp(_lastBodies[b].From, Bodies[b].From, share);
                    _stepBodies[b].To = Vector3.Lerp(_lastBodies[b].To, Bodies[b].To, share);
                    _stepBodies[b].Radius = Bodies[b].Radius;
                }

                Step(seconds, floorHeight);
            }

            for (int i = 0; i < _count; i++) _lastTargets[i] = Targets[i];
            for (int b = 0; b < Bodies.Length; b++) _lastBodies[b] = Bodies[b];
        }

        /// <summary>How much the cloth around a point has turned from the way it was sewn.</summary>
        public Quaternion Turn(int point, Quaternion anchorTurn) =>
            Frame(Positions, point, anchorTurn) * Quaternion.Inverse(_restFrames[point]);

        private void Step(float seconds, float floorHeight)
        {
            float sixtieths = seconds / StepSeconds;
            for (int i = 0; i < _count; i++)
            {
                if (_isFixed[i])
                {
                    _previous[i] = Positions[i];
                    Positions[i] = _stepTargets[i];
                    continue;
                }

                Vector3 velocity = (Positions[i] - _previous[i]) / seconds;
                velocity *= Mathf.Exp(-_fabric[i].Drag * seconds);
                velocity.y -= GravityMetersPerSecond2 * _fabric[i].Weight * seconds;
                _previous[i] = Positions[i];
                Positions[i] += velocity * seconds;
                float pull = 1f - Mathf.Pow(1f - _shape[i], sixtieths);
                Positions[i] = Vector3.Lerp(Positions[i], _stepTargets[i], pull);
            }

            for (int iteration = 0; iteration < Iterations; iteration++)
            {
                foreach (Link link in _links) Hold(link);
                LeaveBody();
            }

            for (int i = 0; i < _count; i++)
            {
                if (_isFixed[i]) continue;
                Vector3 away = Positions[i] - _stepTargets[i];
                if (_fabric[i].SinkMeters < _slack[i])
                {
                    Vector3 outside = Normal(_stepTargets, i) * _outside[i];
                    float sunk = -_fabric[i].SinkMeters - Vector3.Dot(away, outside);
                    if (sunk > 0f) away += outside * sunk;
                    Positions[i] = _stepTargets[i] + away;
                }

                if (away.sqrMagnitude > _slack[i] * _slack[i]) Positions[i] = _stepTargets[i] + away.normalized * _slack[i];
                if (Positions[i].y < floorHeight) Positions[i].y = floorHeight;
            }
        }

        private void Hold(Link link)
        {
            Vector3 between = Positions[link.B] - Positions[link.A];
            float length = between.magnitude;
            if (length < 1e-5f || (link.IsLimit && length < link.Length)) return;
            float weightA = _isFixed[link.A] ? 0f : 1f;
            float weightB = _isFixed[link.B] ? 0f : 1f;
            if (weightA + weightB == 0f) return;
            Vector3 correction = between * ((length - link.Length) / length * link.Stiffness / (weightA + weightB));
            Positions[link.A] += correction * weightA;
            Positions[link.B] -= correction * weightB;
        }

        private void LeaveBody()
        {
            for (int b = 0; b < _stepBodies.Length; b++)
            {
                foreach (int i in _near[b]) Positions[i] += Way(b, Positions[i], _clearance[i, b]);

                // Between two points there is cloth too.
                foreach (Vector2Int edge in _nearEdges[b])
                {
                    float clearance = Mathf.Min(_clearance[edge.x, b], _clearance[edge.y, b]);
                    Vector3 way = Way(b, (Positions[edge.x] + Positions[edge.y]) * 0.5f, clearance);
                    if (way == Vector3.zero) continue;
                    bool isFirstFixed = _isFixed[edge.x], isSecondFixed = _isFixed[edge.y];
                    if (!isFirstFixed) Positions[edge.x] += way * (isSecondFixed ? 2f : 1f);
                    if (!isSecondFixed) Positions[edge.y] += way * (isFirstFixed ? 2f : 1f);
                }
            }
        }

        /// <summary>The shortest way out of a part of the body.</summary>
        private Vector3 Way(int body, Vector3 point, float clearance)
        {
            Vector3 away = point - Closest(_stepBodies[body], point);
            float squared = away.sqrMagnitude;
            if (squared >= clearance * clearance || squared < 1e-10f) return Vector3.zero;
            float distance = Mathf.Sqrt(squared);
            return away * ((clearance - distance) / distance);
        }

        private static Vector3 Closest(Capsule capsule, Vector3 point)
        {
            Vector3 along = capsule.To - capsule.From;
            float squared = along.sqrMagnitude;
            if (squared < 1e-10f) return capsule.From;
            return capsule.From + along * Mathf.Clamp01(Vector3.Dot(point - capsule.From, along) / squared);
        }

        private Vector3 Normal(Vector3[] points, int i) =>
            Vector3.Cross(points[_after[i]] - points[_before[i]], points[_below[i]] - points[_above[i]]).normalized;

        private Quaternion Frame(Vector3[] points, int i, Quaternion alone)
        {
            Vector3 across = points[_after[i]] - points[_before[i]];
            if (_after[i] == _before[i]) across = alone * Vector3.right;
            Vector3 down = points[_below[i]] - points[_above[i]];
            Vector3 normal = Vector3.Cross(across, down);
            return normal.sqrMagnitude < 1e-10f ? alone : Quaternion.LookRotation(down, normal);
        }

        private void Weave(string[] names)
        {
            var places = new Dictionary<string, int>();
            for (int i = 0; i < _count; i++) places[names[i]] = i;
            int At(string piece, int column, int row) =>
                places.TryGetValue(piece + "_" + column + "_" + row, out int found) ? found : -1;

            for (int i = 0; i < _count; i++)
            {
                string[] parts = names[i].Split('_');
                string piece = parts[0];
                int column = int.Parse(parts[1]), row = int.Parse(parts[2]);
                int Neighbour(int columns, int rows)
                {
                    int found = At(piece, column + columns, row + rows);
                    return found < 0 ? i : found;
                }

                _before[i] = Neighbour(-1, 0);
                _after[i] = Neighbour(1, 0);
                _above[i] = Neighbour(0, -1);
                _below[i] = Neighbour(0, 1);

                int lastRow = row;
                while (At(piece, column, lastRow + 1) >= 0) lastRow++;
                float down = lastRow == 0 ? 0f : (float)row / lastRow;
                _shape[i] = Mathf.Lerp(_fabric[i].Shape, _fabric[i].ShapeAtHem, down);
                _slack[i] = _fabric[i].SlackAtHem * Mathf.Lerp(0.35f, 1f, down);

                Tie(i, At(piece, column + 1, row), 1f, true);
                Tie(i, At(piece, column, row + 1), 1f, true);
                Tie(i, At(piece, column + 1, row + 1), 0.5f, false);
                Tie(i, At(piece, column + 1, row - 1), 0.5f, false);
                Tie(i, At(piece, column + 2, row), _fabric[i].Bend, false);
                Tie(i, At(piece, column, row + 2), _fabric[i].Bend, false);
            }

            // The panels of the robe overlap at the hips. Without a tie the wind of a run would open them.
            for (int row = 1; ; row++)
            {
                int left = At("RobeL", 2, row), right = At("RobeR", 0, row);
                if (left < 0 && right < 0) break;
                Overlap(left, At("RobeB", 0, row));
                Overlap(right, At("RobeB", 6, row));
            }
        }

        private void Tie(int a, int b, float stiffness, bool isEdge)
        {
            if (b < 0 || (_isFixed[a] && _isFixed[b])) return;
            _links.Add(new Link { A = a, B = b, Length = Vector3.Distance(_rest[a], _rest[b]), Stiffness = stiffness });
            if (isEdge) _edges.Add(new Vector2Int(a, b));
        }

        private void Overlap(int a, int b)
        {
            if (a < 0 || b < 0) return;
            float length = Vector3.Distance(_rest[a], _rest[b]) + SeamSlackMeters;
            _links.Add(new Link { A = a, B = b, Length = length, Stiffness = 0.6f, IsLimit = true });
        }
    }
}
