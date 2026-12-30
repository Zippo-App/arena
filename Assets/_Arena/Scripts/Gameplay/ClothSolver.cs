using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Arena.Gameplay
{
    /// <summary>
    /// Moves the points of hanging cloth: hood, mantle, robe. Each point has weight, keeps its distance from its
    /// neighbours, is pulled back to the shape the cloth was sewn in and stays out of the body. Only for show.
    /// </summary>
    public sealed class ClothSolver : IDisposable
    {
        /// <summary>How a piece of cloth behaves. Pulls are a share of the distance closed in 1/60 of a second.</summary>
        public readonly struct Fabric
        {
            public readonly float Shape, ShapeAtHem, Bend, Weight, Drag, SlackAtHem;
            /// <summary>How far under the shape it was sewn in it may go, in meters.</summary>
            public readonly float SinkMeters;

            public Fabric(float shape, float shapeAtHem, float bend, float weight, float drag, float slackAtHem,
                float sinkMeters = 100f)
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

        /// <summary>A point of the cloth as it was sewn.</summary>
        public struct Point
        {
            /// <summary>Piece, column and row, such as "RobeB_3_2". Row 0 is sewn.</summary>
            public string Name;
            public float3 Rest;
            public bool IsFixed;
            public Fabric Fabric;
            /// <summary>The part of the body that carries it, and the limb that takes it along a little.</summary>
            public int Anchor, Limb;
            public float LimbShare;
        }

        /// <summary>A part of the body that carries cloth: where its joint is and how much it has turned since the cloth was sewn.</summary>
        public struct Anchor
        {
            public float3 Position;
            public quaternion Turn;
        }

        /// <summary>A part of the body that cloth can not enter, from one joint to the next.</summary>
        public struct Capsule
        {
            public float3 From, To;
            public float Radius;
            /// <summary>The limb it belongs to, for a leg: the cloth that follows it never belongs behind it. Read when the cloth is made.</summary>
            public int Limb;
            /// <summary>1 pushes the robe out at once, less lets it brush past: a hand that swings by the hip. Read when the cloth is made.</summary>
            public float RobePush;
        }

        private struct Knot
        {
            public float3 Rest;
            public quaternion InverseRestFrame;
            public int Before, After, Above, Below;
            public int Anchor, Limb;
            public bool IsRobe;
            public float LimbShare, Freedom, Shape, Slack, Weight, Drag, Sink, Outside, LengthToAbove;
        }

        private struct Link
        {
            public int A, B;
            public float Length, Stiffness;
            public bool IsLimit;
        }

        /// <summary>A place of the cloth that can meet a capsule: a point, the middle of an edge or of a square.</summary>
        private struct Contact
        {
            public int Body, A, B, C, D;
            public float Clearance, Push;
        }

        private const float StepSeconds = 1f / 60f;
        private const int MaxSteps = 3;
        private const int Iterations = 7;
        private const float GravityMetersPerSecond2 = 9.81f;
        /// <summary>Two pieces sewn side by side open at most this much more than at rest.</summary>
        private const float SeamSlackMeters = 0.05f;
        /// <summary>Wool does not grow longer than this.</summary>
        private const float MaxStretch = 1.08f;
        private const float MaxWidthStretch = 1.2f;
        private const int WidthIterations = 3;
        /// <summary>Cloth sewn farther than this from a part of the body never meets it: the hood and the knees.</summary>
        private const float NeverMeetsMeters = 0.45f;
        /// <summary>Cloth that rests on the body may sink this little into its own thickness.</summary>
        private const float RestShare = 0.97f;
        /// <summary>How far behind a leg the cloth still belongs over it, and how fast it comes back: slowly at first, or it would jerk.</summary>
        private const float WrongSideMeters = 0.16f, ReturnMeters = 0.01f, ReturnGrowthMeters = 0.0003f, FirstReturnMeters = 0.002f;
        /// <summary>Only the front of the robe comes back: behind, the heels go in and out of the hem.</summary>
        private const float FrontShare = 0.3f;
        /// <summary>In a run the legs go in and out of the slits of the robe: pulling the cloth over them would twist it.</summary>
        private const float RunningLegMetersPerSecond = 1.5f;

        /// <summary>How much more than in the step before a point can move, in a step of 1/60 of a second.</summary>
        private const float MostChangeMeters = 0.045f;

        private readonly Dictionary<string, int> _places = new Dictionary<string, int>();
        private NativeArray<Knot> _knots;
        private NativeArray<Link> _links;
        private NativeArray<Contact> _contacts;
        private NativeArray<int> _downwards;
        private NativeArray<float3> _anchorRests, _previous, _targets, _lastTargets, _stepTargets, _returns, _moves;
        private NativeArray<Capsule> _lastBodies, _stepBodies;
        private NativeArray<float> _lastSeconds;
        private JobHandle _step;
        private bool _isReady;

        /// <summary>Written by the caller before every tick.</summary>
        public NativeArray<Anchor> Anchors;
        public NativeArray<Capsule> Bodies;
        /// <summary>Where the points are and how much the cloth around them has turned.</summary>
        public NativeArray<float3> Positions;
        public NativeArray<quaternion> Turns;

        /// <param name="anchorRests">The joints that carry the cloth, in the pose it was sewn in.</param>
        /// <param name="restBodies">The body in the same pose.</param>
        public ClothSolver(Point[] points, float3[] anchorRests, Capsule[] restBodies)
        {
            for (int i = 0; i < points.Length; i++) _places[points[i].Name] = i;
            var knots = new Knot[points.Length];
            var links = new List<Link>();
            var patches = new List<int4>();
            for (int i = 0; i < points.Length; i++) knots[i] = Sew(points, i, links, patches);
            SewPanels(points, links);
            var rests = new NativeArray<float3>(Array.ConvertAll(points, point => point.Rest), Allocator.Temp);
            for (int i = 0; i < points.Length; i++)
            {
                knots[i].InverseRestFrame = math.inverse(ClothStep.Frame(rests, knots[i], quaternion.identity));
                knots[i].Outside = OutsideOf(rests, knots[i], restBodies);
            }

            // The cloth over the front of its own leg comes first.
            var contacts = new List<Contact>();
            var overLegs = new List<Contact>();
            for (int body = 0; body < restBodies.Length; body++)
            {
                foreach (int4 patch in patches) Meet(points, knots, rests, restBodies[body], body, patch, contacts, overLegs);
            }

            rests.Dispose();
            _returns = Keep(new float3[overLegs.Count]);
            contacts.InsertRange(0, overLegs);
            var downwards = new List<int>();
            for (int row = 1; downwards.Count < points.Length && row < 32; row++)
            {
                for (int i = 0; i < points.Length; i++)
                {
                    // The hood is an arch sewn at both ends: it does not hang from a row above.
                    if (RowOf(points[i].Name) == row && knots[i].Freedom > 0f && !IsHood(points[i].Name)) downwards.Add(i);
                }
            }

            _knots = Keep(knots);
            _links = Keep(links.ToArray());
            _contacts = Keep(contacts.ToArray());
            _downwards = Keep(downwards.ToArray());
            _anchorRests = Keep(anchorRests);
            _previous = Keep(new float3[points.Length]);
            _lastSeconds = Keep(new[] { StepSeconds });
            _moves = Keep(new float3[points.Length]);
            _targets = Keep(new float3[points.Length]);
            _lastTargets = Keep(new float3[points.Length]);
            _stepTargets = Keep(new float3[points.Length]);
            _lastBodies = Keep(restBodies);
            _stepBodies = Keep(restBodies);
            Bodies = Keep(restBodies);
            Anchors = Keep(new Anchor[anchorRests.Length]);
            Positions = Keep(new float3[points.Length]);
            Turns = Keep(new quaternion[points.Length]);
        }

        public void Dispose()
        {
            _step.Complete();
            _knots.Dispose();
            _links.Dispose();
            _contacts.Dispose();
            _returns.Dispose();
            _downwards.Dispose();
            _anchorRests.Dispose();
            _previous.Dispose();
            _moves.Dispose();
            _lastSeconds.Dispose();
            _targets.Dispose();
            _lastTargets.Dispose();
            _stepTargets.Dispose();
            _lastBodies.Dispose();
            _stepBodies.Dispose();
            Bodies.Dispose();
            Anchors.Dispose();
            Positions.Dispose();
            Turns.Dispose();
        }

        /// <summary>Puts the cloth back in its shape at the next tick: after a jump to another place, or when it appears.</summary>
        public void Reset() => _isReady = false;

        /// <param name="carried">Movement that the cloth follows without swinging, or a run would lift it like a flag.</param>
        public void Tick(float deltaSeconds, float floorHeight, float3 carried)
        {
            Begin(deltaSeconds, floorHeight, carried);
            Finish();
        }

        /// <summary>Starts the tick on another thread. Until <see cref="Finish"/> nothing here can be read or written.</summary>
        public void Begin(float deltaSeconds, float floorHeight, float3 carried)
        {
            _step = new ClothStep
            {
                Knots = _knots, Links = _links, Contacts = _contacts, Downwards = _downwards, AnchorRests = _anchorRests,
                Anchors = Anchors, Bodies = Bodies, LastBodies = _lastBodies, StepBodies = _stepBodies,
                Positions = Positions, Previous = _previous, Targets = _targets, LastTargets = _lastTargets,
                StepTargets = _stepTargets, Returns = _returns, Moves = _moves, LastSeconds = _lastSeconds, Turns = Turns,
                DeltaSeconds = deltaSeconds, FloorHeight = floorHeight, Carried = carried, StartsAgain = !_isReady
            }.Schedule();
            JobHandle.ScheduleBatchedJobs();
            _isReady = true;
        }

        public void Finish() => _step.Complete();

        [BurstCompile]
        private struct ClothStep : IJob
        {
            [ReadOnly] public NativeArray<Knot> Knots;
            [ReadOnly] public NativeArray<Link> Links;
            [ReadOnly] public NativeArray<Contact> Contacts;
            [ReadOnly] public NativeArray<int> Downwards;
            [ReadOnly] public NativeArray<float3> AnchorRests;
            [ReadOnly] public NativeArray<Anchor> Anchors;
            [ReadOnly] public NativeArray<Capsule> Bodies;
            public NativeArray<Capsule> LastBodies, StepBodies;
            public NativeArray<float3> Positions, Previous, Targets, LastTargets, StepTargets, Returns, Moves;
            [WriteOnly] public NativeArray<quaternion> Turns;
            public NativeArray<float> LastSeconds;
            public float DeltaSeconds, FloorHeight;
            public float3 Carried;
            public bool StartsAgain;

            public void Execute()
            {
                for (int i = 0; i < Knots.Length; i++)
                {
                    Knot knot = Knots[i];
                    Targets[i] = math.lerp(CarriedBy(knot.Anchor, knot.Rest), CarriedBy(knot.Limb, knot.Rest), knot.LimbShare);
                    if (StartsAgain) LastSeconds[0] = StepSeconds;
                    if (StartsAgain) Positions[i] = Previous[i] = LastTargets[i] = Targets[i];
                    else
                    {
                        Positions[i] += Carried;
                        Previous[i] += Carried;
                        LastTargets[i] += Carried;
                    }
                }

                if (!StartsAgain && DeltaSeconds > 0f)
                {
                    for (int b = 0; b < Bodies.Length; b++)
                    {
                        Capsule last = LastBodies[b];
                        last.From += Carried;
                        last.To += Carried;
                        LastBodies[b] = last;
                    }

                    int steps = math.clamp((int)math.ceil(DeltaSeconds / StepSeconds - 0.01f), 1, MaxSteps);
                    float seconds = math.min(DeltaSeconds, MaxSteps * StepSeconds) / steps;
                    for (int step = 1; step <= steps; step++)
                    {
                        // A fast arm would jump over the cloth if it moved all at once.
                        MoveBody((float)step / steps);
                        Step(seconds, 1f / steps);
                    }
                }

                for (int i = 0; i < Knots.Length; i++)
                {
                    LastTargets[i] = Targets[i];
                    Turns[i] = math.mul(Frame(Positions, Knots[i], Anchors[Knots[i].Anchor].Turn), Knots[i].InverseRestFrame);
                }

                for (int b = 0; b < Bodies.Length; b++) LastBodies[b] = Bodies[b];
            }

            private float3 CarriedBy(int anchor, float3 rest) =>
                Anchors[anchor].Position + math.rotate(Anchors[anchor].Turn, rest - AnchorRests[anchor]);

            private void MoveBody(float share)
            {
                for (int i = 0; i < Knots.Length; i++) StepTargets[i] = math.lerp(LastTargets[i], Targets[i], share);
                for (int b = 0; b < Bodies.Length; b++)
                {
                    StepBodies[b] = new Capsule
                    {
                        From = math.lerp(LastBodies[b].From, Bodies[b].From, share),
                        To = math.lerp(LastBodies[b].To, Bodies[b].To, share),
                        Radius = Bodies[b].Radius
                    };
                }
            }

            private void Step(float seconds, float share)
            {
                float sixtieths = seconds / StepSeconds;
                for (int i = 0; i < Knots.Length; i++)
                {
                    Knot knot = Knots[i];
                    float3 position = Positions[i];
                    // The frames do not last the same: what goes on is the speed.
                    float3 velocity = (position - Previous[i]) / LastSeconds[0];
                    Moves[i] = velocity * seconds;
                    Previous[i] = position;
                    if (knot.Freedom == 0f)
                    {
                        Positions[i] = StepTargets[i];
                        continue;
                    }

                    velocity *= math.exp(-knot.Drag * seconds);
                    velocity.y -= GravityMetersPerSecond2 * knot.Weight * seconds;
                    float pull = 1f - math.pow(1f - knot.Shape, sixtieths);
                    Positions[i] = math.lerp(position + velocity * seconds, StepTargets[i], pull);
                }

                LastSeconds[0] = seconds;
                FindCrossed();
                for (int iteration = 0; iteration < Iterations; iteration++)
                {
                    for (int i = 0; i < Links.Length; i++) Hold(Links[i]);
                    KeepLength(false);
                    for (int i = 0; i < Contacts.Length; i++) LeaveBody(i);
                }

                float most = MostChangeMeters * sixtieths * sixtieths;
                for (int i = 0; i < Knots.Length; i++)
                {
                    if (Knots[i].IsRobe) StaySmooth(i, (Targets[i] - LastTargets[i]) * share, most);
                    StayNear(i, Knots[i]);
                }
                KeepLength(true);
                // What moved the points last could have pulled them apart.
                for (int iteration = 0; iteration < WidthIterations; iteration++)
                {
                    for (int i = 0; i < Knots.Length; i++) KeepWidth(i, Knots[i].After);
                }
            }

            /// <summary>
            /// A limb that swings through the cloth moves it over a few steps, never at once. Anything between going on
            /// as before and going with the body is free.
            /// </summary>
            private void StaySmooth(int point, float3 withBody, float most)
            {
                float3 change = Positions[point] - Previous[point] - Moves[point];
                float3 between = withBody - Moves[point];
                float squared = math.lengthsq(between);
                if (squared > 1e-10f) change -= between * math.saturate(math.dot(change, between) / squared);
                float length = math.length(change);
                if (Knots[point].Freedom == 0f || length <= most) return;
                Positions[point] -= change * (1f - most / length);
            }

            private void KeepWidth(int a, int b)
            {
                float freedomA = Knots[a].Freedom, freedomB = Knots[b].Freedom;
                float3 between = Positions[b] - Positions[a];
                float length = math.length(between), most = math.distance(Knots[a].Rest, Knots[b].Rest) * MaxWidthStretch;
                if (length <= most || freedomA + freedomB == 0f) return;
                float3 correction = between * ((length - most) / length / (freedomA + freedomB));
                Positions[a] += correction * freedomA;
                Positions[b] -= correction * freedomB;
            }

            private void Hold(Link link)
            {
                float3 between = Positions[link.B] - Positions[link.A];
                float length = math.length(between);
                float freedomA = Knots[link.A].Freedom, freedomB = Knots[link.B].Freedom;
                if (length < 1e-5f || (link.IsLimit && length < link.Length) || freedomA + freedomB == 0f) return;
                float3 correction = between * ((length - link.Length) / length * link.Stiffness / (freedomA + freedomB));
                Positions[link.A] += correction * freedomA;
                Positions[link.B] -= correction * freedomB;
            }

            /// <summary>From the seam to the hem, so that nothing hangs longer than it was cut.</summary>
            private void KeepLength(bool onlyRobe)
            {
                for (int i = 0; i < Downwards.Length; i++)
                {
                    int point = Downwards[i];
                    Knot knot = Knots[point];
                    if (onlyRobe && !knot.IsRobe) continue;
                    float3 above = Positions[knot.Above];
                    float3 between = Positions[point] - above;
                    float length = math.length(between), most = knot.LengthToAbove * MaxStretch;
                    if (length > most) Positions[point] = above + between * (most / length);
                }
            }

            /// <summary>Which cloth a leg went through and has to come back over it. Looked for once a step, among the first contacts.</summary>
            private void FindCrossed()
            {
                for (int i = 0; i < Returns.Length; i++)
                {
                    Contact contact = Contacts[i];
                    float before = math.length(Returns[i]);
                    Returns[i] = default;
                    float3 place = Middle(contact);
                    float3 away = place - Closest(StepBodies[contact.Body], place);
                    float squared = math.lengthsq(away);
                    if (squared >= WrongSideMeters * WrongSideMeters) continue;
                    float3 outside = Normal(StepTargets, Knots[contact.A]) * Knots[contact.A].Outside;
                    float over = math.dot(away, outside);
                    float surface = contact.Clearance * contact.Clearance - (squared - over * over);
                    // Once it comes back it goes on up to the surface, or it would fall behind the leg again.
                    if (surface <= 0f || over >= (before > 0f ? math.sqrt(surface) : 0f)) continue;
                    float calm = 1f - SpeedOf(contact.Body) / RunningLegMetersPerSecond;
                    if (calm > 0f) Returns[i] = outside * math.min(math.max(before, FirstReturnMeters) + ReturnGrowthMeters, ReturnMeters * calm);
                }
            }

            private float3 Middle(Contact contact) =>
                (Positions[contact.A] + Positions[contact.B] + Positions[contact.C] + Positions[contact.D]) * 0.25f;

            private void LeaveBody(int i)
            {
                Contact contact = Contacts[i];
                if (i < Returns.Length && math.lengthsq(Returns[i]) > 0f) Push(contact, Returns[i]);
                else LeaveBody(contact);
            }

            private void LeaveBody(Contact contact)
            {
                float3 place = Middle(contact);
                float3 away = place - Closest(StepBodies[contact.Body], place);
                float squared = math.lengthsq(away);
                if (squared >= contact.Clearance * contact.Clearance || squared < 1e-10f) return;
                float distance = math.sqrt(squared);
                float3 way = away * ((contact.Clearance - distance) / distance * contact.Push);
                Push(contact, way);
            }

            /// <summary>How fast the end of a limb moves around the hips, where the first part of the body is, or the fighter moves.</summary>
            private float SpeedOf(int body)
            {
                float3 moved = Bodies[body].To - Bodies[0].From - (LastBodies[body].To - LastBodies[0].From);
                return DeltaSeconds > 0f ? math.max(math.length(moved), math.length(Carried)) / DeltaSeconds : 0f;
            }

            private void Push(Contact contact, float3 way)
            {
                // The same point more than once, for an edge or a point alone, must not be pushed twice.
                Positions[contact.A] += way * Knots[contact.A].Freedom;
                if (contact.B != contact.A) Positions[contact.B] += way * Knots[contact.B].Freedom;
                if (contact.C != contact.A && contact.C != contact.B) Positions[contact.C] += way * Knots[contact.C].Freedom;
                if (contact.D != contact.A && contact.D != contact.B && contact.D != contact.C)
                    Positions[contact.D] += way * Knots[contact.D].Freedom;
            }

            private void StayNear(int point, Knot knot)
            {
                if (knot.Freedom == 0f) return;
                float3 target = StepTargets[point];
                float3 away = Positions[point] - target;
                if (knot.Sink < knot.Slack)
                {
                    float3 outside = Normal(StepTargets, knot) * knot.Outside;
                    away += outside * math.max(0f, -knot.Sink - math.dot(away, outside));
                }

                float distance = math.length(away);
                if (distance > knot.Slack) away *= knot.Slack / distance;
                float3 position = target + away;
                position.y = math.max(position.y, FloorHeight);
                Positions[point] = position;
            }

            public static float3 Closest(Capsule capsule, float3 point)
            {
                float3 along = capsule.To - capsule.From;
                float squared = math.lengthsq(along);
                return squared < 1e-10f
                    ? capsule.From
                    : capsule.From + along * math.saturate(math.dot(point - capsule.From, along) / squared);
            }

            public static float3 Normal(NativeArray<float3> points, Knot knot) =>
                math.normalizesafe(math.cross(points[knot.After] - points[knot.Before], points[knot.Below] - points[knot.Above]));

            public static quaternion Frame(NativeArray<float3> points, Knot knot, quaternion alone)
            {
                float3 across = knot.After == knot.Before
                    ? math.rotate(alone, new float3(1f, 0f, 0f))
                    : points[knot.After] - points[knot.Before];
                float3 down = points[knot.Below] - points[knot.Above];
                float3 normal = math.cross(across, down);
                return math.lengthsq(normal) < 1e-10f
                    ? alone
                    : quaternion.LookRotation(math.normalize(down), math.normalize(normal));
            }
        }

        private static NativeArray<T> Keep<T>(T[] values) where T : struct => new NativeArray<T>(values, Allocator.Persistent);

        private static bool IsHood(string name) => name.StartsWith("Hood", StringComparison.Ordinal);
        private static bool IsRobe(string name) => name.StartsWith("Robe", StringComparison.Ordinal);
        private static int RowOf(string name) => int.Parse(name.Substring(name.LastIndexOf('_') + 1));

        private int At(string piece, int column, int row) =>
            _places.TryGetValue(piece + "_" + column + "_" + row, out int found) ? found : -1;

        private Knot Sew(Point[] points, int i, List<Link> links, List<int4> patches)
        {
            Point point = points[i];
            string[] parts = point.Name.Split('_');
            string piece = parts[0];
            int column = int.Parse(parts[1]), row = int.Parse(parts[2]);
            int Neighbour(int columns, int rows)
            {
                int found = At(piece, column + columns, row + rows);
                return found < 0 ? i : found;
            }

            void Tie(int columns, int rows, float stiffness)
            {
                int other = At(piece, column + columns, row + rows);
                if (other < 0 || (point.IsFixed && points[other].IsFixed)) return;
                float length = math.distance(point.Rest, points[other].Rest);
                links.Add(new Link { A = i, B = other, Length = length, Stiffness = stiffness });
            }

            Tie(1, 0, 1f);
            Tie(0, 1, 1f);
            Tie(1, 1, 0.5f);
            Tie(1, -1, 0.5f);
            Tie(2, 0, point.Fabric.Bend);
            Tie(0, 2, point.Fabric.Bend);

            // Between the points there is cloth too.
            int after = Neighbour(1, 0), below = Neighbour(0, 1), across = At(piece, column + 1, row + 1);
            patches.Add(new int4(i, i, i, i));
            if (after != i) patches.Add(new int4(i, i, after, after));
            if (below != i) patches.Add(new int4(i, i, below, below));
            if (across >= 0 && after != i && below != i) patches.Add(new int4(i, after, below, across));

            int lastRow = row;
            while (At(piece, column, lastRow + 1) >= 0) lastRow++;
            float down = lastRow == 0 ? 0f : (float)row / lastRow;
            int above = Neighbour(0, -1);
            return new Knot
            {
                Rest = point.Rest, Anchor = point.Anchor, Limb = point.Limb, LimbShare = point.LimbShare,
                Before = Neighbour(-1, 0), After = after, Above = above, Below = below,
                LengthToAbove = math.distance(point.Rest, points[above].Rest),
                Freedom = point.IsFixed ? 0f : 1f, IsRobe = IsRobe(point.Name),
                Shape = math.lerp(point.Fabric.Shape, point.Fabric.ShapeAtHem, down),
                Slack = point.Fabric.SlackAtHem * math.lerp(0.35f, 1f, down),
                Weight = point.Fabric.Weight, Drag = point.Fabric.Drag, Sink = point.Fabric.SinkMeters
            };
        }

        /// <summary>The panels of the robe overlap at the hips. Without a tie the wind of a run would open them.</summary>
        private void SewPanels(Point[] points, List<Link> links)
        {
            void Overlap(int a, int b)
            {
                if (a < 0 || b < 0) return;
                float length = math.distance(points[a].Rest, points[b].Rest) + SeamSlackMeters;
                links.Add(new Link { A = a, B = b, Length = length, Stiffness = 0.6f, IsLimit = true });
            }

            for (int row = 1; At("RobeB", 0, row) >= 0; row++)
            {
                Overlap(At("RobeL", 2, row), At("RobeB", 0, row));
                Overlap(At("RobeR", 0, row), At("RobeB", 6, row));
            }
        }

        private static void Meet(Point[] points, Knot[] knots, NativeArray<float3> rests, Capsule capsule, int body, int4 patch,
            List<Contact> contacts, List<Contact> overLegs)
        {
            float3 place = (points[patch.x].Rest + points[patch.y].Rest + points[patch.z].Rest + points[patch.w].Rest) * 0.25f;
            float3 away = place - ClothStep.Closest(capsule, place);
            float distance = math.length(away);
            float free = 0f;
            for (int k = 0; k < 4; k++) free += points[patch[k]].IsFixed ? 0f : 0.25f;
            if (free == 0f || distance > NeverMeetsMeters) return;
            float3 outside = ClothStep.Normal(rests, knots[patch.x]) * knots[patch.x].Outside;
            bool isOver = capsule.Limb > 0 && capsule.Limb == points[patch.x].Limb && math.dot(away, outside) > 0f
                && outside.z > FrontShare;
            (isOver ? overLegs : contacts).Add(new Contact
            {
                Body = body, A = patch.x, B = patch.y, C = patch.z, D = patch.w,
                Clearance = math.min(capsule.Radius, distance * RestShare), Push = math.min(2f, 1f / free) * (IsRobe(points[patch.x].Name) ? capsule.RobePush : 1f)
            });
        }

        /// <summary>1 when the normal of the cloth points away from the body, or -1.</summary>
        private static float OutsideOf(NativeArray<float3> rests, Knot knot, Capsule[] bodies)
        {
            float closest = float.PositiveInfinity;
            float3 away = default;
            foreach (Capsule body in bodies)
            {
                float3 way = knot.Rest - ClothStep.Closest(body, knot.Rest);
                if (math.length(way) >= closest) continue;
                closest = math.length(way);
                away = way;
            }

            return math.dot(ClothStep.Normal(rests, knot), away) < 0f ? -1f : 1f;
        }
    }
}
