using System.Collections.Generic;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Where a fighter can walk, read from the colliders of the arena: a square of points that starts from one place
    /// and spreads over ground, slopes and low steps. Simulated opponents look here for the way to another floor.
    /// </summary>
    public sealed class WalkableGround
    {
        private const float CellMeters = 0.75f;
        /// <summary>A little wider than a fighter.</summary>
        private const float ClearRadius = 0.4f;
        private const float HeadMeters = 1.8f;
        /// <summary>Between two points: steeper than this is not a slope that can be walked.</summary>
        private const float MaxRisePerMeter = 0.75f;
        /// <summary>
        /// Half way between two points the ground is where a slope would have it, or there is a ledge.
        /// A step twice as high passes: a fighter still walks over it.
        /// </summary>
        private const float LedgeMeters = 0.12f;
        private const float SearchMeters = 1f;
        private const float MaxStartDrop = 20f;
        private const int MaxPoints = 20000;

        private static readonly Vector2Int[] Neighbours =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1)
        };

        private readonly List<Vector3> _points = new List<Vector3>();
        /// <summary>Eight for each point, in the order of the directions. Minus one where the way is closed.</summary>
        private readonly List<int> _links = new List<int>();
        /// <summary>One cell holds more than one point where a floor passes over another.</summary>
        private readonly Dictionary<Vector2Int, List<int>> _cells = new Dictionary<Vector2Int, List<int>>();
        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private readonly Collider[] _overlaps = new Collider[16];
        private int _nextToSpread;

        private readonly List<float> _costs = new List<float>();
        private readonly List<int> _previous = new List<int>();
        private readonly List<int> _searchOf = new List<int>();
        private readonly List<KeyValuePair<float, int>> _open = new List<KeyValuePair<float, int>>();
        private int _search;

        public int Count => _points.Count;
        public bool IsComplete => _points.Count > 0 && (_nextToSpread >= _points.Count || _points.Count >= MaxPoints);

        /// <summary>Reads some more of the arena, so that no frame has to wait for all of it.</summary>
        public void Grow(Vector3 start, int points)
        {
            if (_points.Count == 0 && TryFindGround(start, MaxStartDrop, out Vector3 ground)) Add(CellOf(ground), ground);
            for (; points > 0 && _nextToSpread < _points.Count && _points.Count < MaxPoints; points--) Spread(_nextToSpread++);
        }

        /// <summary>The next places on the way, without the start. False when there is no way, or it is not known yet.</summary>
        public bool TryFindWay(Vector3 from, Vector3 to, List<Vector3> way)
        {
            way.Clear();
            int start = NearestTo(from), end = NearestTo(to);
            if (!IsComplete || start < 0 || end < 0) return false;

            _search++;
            _open.Clear();
            Reach(end, -1, 0f, start);
            while (_open.Count > 0)
            {
                KeyValuePair<float, int> best = TakeNearest();
                int point = best.Value;
                if (point == start) break;
                // An old and longer way to the same point.
                if (best.Key > _costs[point] + Between(point, start) + 0.001f) continue;
                for (int side = 0; side < Neighbours.Length; side++)
                {
                    int next = _links[point * Neighbours.Length + side];
                    if (next < 0) continue;
                    float cost = _costs[point] + Between(point, next);
                    if (_searchOf[next] != _search || cost < _costs[next] - 0.001f) Reach(next, point, cost, start);
                }
            }
            if (_searchOf[start] != _search) return false;

            // The search went backwards, so the way is already in order.
            for (int point = _previous[start]; point >= 0; point = _previous[point]) way.Add(_points[point]);
            way.Add(to);
            return true;
        }

        private void Spread(int point)
        {
            Vector3 from = _points[point];
            Vector2Int cell = CellOf(from);
            for (int side = 0; side < Neighbours.Length; side++)
            {
                int link = point * Neighbours.Length + side;
                if (_links[link] >= 0) continue;
                Vector2Int nextCell = cell + Neighbours[side];
                Vector3 above = CenterOf(nextCell, from.y);
                if (!TryFindGround(above, SearchMeters, out Vector3 to) || !IsSlope(from, to)) continue;
                int next = Find(nextCell, to.y);
                if (next < 0)
                {
                    if (!IsClear(to) || !IsWideEnough(to)) continue;
                    next = Add(nextCell, to);
                }
                _links[link] = next;
                // The way back: directions are in pairs, one the opposite of the other.
                int back = side < 4 ? side ^ 1 : 11 - side;
                _links[next * Neighbours.Length + back] = point;
            }
        }

        private bool IsSlope(Vector3 from, Vector3 to)
        {
            float meters = new Vector2(to.x - from.x, to.z - from.z).magnitude;
            if (Mathf.Abs(to.y - from.y) > meters * MaxRisePerMeter) return false;
            Vector3 middle = (from + to) / 2f;
            return TryFindGround(middle, SearchMeters, out Vector3 ground) && Mathf.Abs(ground.y - middle.y) <= LedgeMeters && IsClear(ground);
        }

        /// <summary>Room for the body. The legs are left out, because on a slope they would touch the ground.</summary>
        private bool IsClear(Vector3 ground)
        {
            int count = Physics.OverlapCapsuleNonAlloc(
                ground + Vector3.up * (ClearRadius + 0.4f), ground + Vector3.up * (HeadMeters - ClearRadius), ClearRadius, _overlaps,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int index = 0; index < count; index++)
                if (!IsFighter(_overlaps[index])) return false;
            return true;
        }

        /// <summary>Not on the edge of a drop.</summary>
        private bool IsWideEnough(Vector3 ground)
        {
            for (int side = 0; side < 4; side++)
            {
                Vector3 beside = ground + new Vector3(Neighbours[side].x, 0f, Neighbours[side].y) * ClearRadius;
                if (!TryFindGround(beside, SearchMeters, out Vector3 found) || found.y < ground.y - 0.5f) return false;
            }
            return true;
        }

        /// <summary>The highest ground from one search above the place to one below it. Fighters are not ground.</summary>
        private bool TryFindGround(Vector3 place, float drop, out Vector3 ground)
        {
            int count = Physics.RaycastNonAlloc(
                place + Vector3.up * SearchMeters, Vector3.down, _hits, SearchMeters + drop, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            ground = place;
            for (int index = 0; index < count; index++)
            {
                RaycastHit hit = _hits[index];
                if (hit.distance >= nearest || IsFighter(hit.collider)) continue;
                nearest = hit.distance;
                ground.y = hit.point.y;
            }
            return !float.IsInfinity(nearest);
        }

        private static bool IsFighter(Collider collider) => collider is CharacterController;

        private int Add(Vector2Int cell, Vector3 point)
        {
            int index = _points.Count;
            _points.Add(CenterOf(cell, point.y));
            for (int side = 0; side < Neighbours.Length; side++) _links.Add(-1);
            _costs.Add(0f);
            _previous.Add(-1);
            _searchOf.Add(0);
            if (!_cells.TryGetValue(cell, out List<int> points)) _cells.Add(cell, points = new List<int>(1));
            points.Add(index);
            return index;
        }

        private int Find(Vector2Int cell, float height)
        {
            if (!_cells.TryGetValue(cell, out List<int> points)) return -1;
            foreach (int point in points)
                if (Mathf.Abs(_points[point].y - height) < LedgeMeters) return point;
            return -1;
        }

        /// <summary>On the same floor, even for who is close to a wall where no point fits.</summary>
        private int NearestTo(Vector3 place)
        {
            Vector2Int cell = CellOf(place);
            int nearest = -1;
            float nearestDistance = float.PositiveInfinity;
            for (int x = -2; x <= 2; x++)
            {
                for (int z = -2; z <= 2; z++)
                {
                    if (!_cells.TryGetValue(cell + new Vector2Int(x, z), out List<int> points)) continue;
                    foreach (int point in points)
                    {
                        Vector3 offset = _points[point] - place;
                        // Another floor is never near.
                        offset.y *= 10f;
                        if (offset.sqrMagnitude >= nearestDistance) continue;
                        nearest = point;
                        nearestDistance = offset.sqrMagnitude;
                    }
                }
            }
            return nearest;
        }

        private float Between(int from, int to) => Vector3.Distance(_points[from], _points[to]);

        private void Reach(int point, int previous, float cost, int goal)
        {
            _searchOf[point] = _search;
            _costs[point] = cost;
            _previous[point] = previous;
            // A heap: the parent of each place comes before it.
            int place = _open.Count;
            var item = new KeyValuePair<float, int>(cost + Between(point, goal), point);
            _open.Add(item);
            while (place > 0 && _open[(place - 1) / 2].Key > item.Key)
            {
                _open[place] = _open[(place - 1) / 2];
                place = (place - 1) / 2;
            }
            _open[place] = item;
        }

        private KeyValuePair<float, int> TakeNearest()
        {
            KeyValuePair<float, int> nearest = _open[0], last = _open[_open.Count - 1];
            _open.RemoveAt(_open.Count - 1);
            if (_open.Count == 0) return nearest;
            int place = 0;
            while (true)
            {
                int child = place * 2 + 1;
                if (child >= _open.Count) break;
                if (child + 1 < _open.Count && _open[child + 1].Key < _open[child].Key) child++;
                if (_open[child].Key >= last.Key) break;
                _open[place] = _open[child];
                place = child;
            }
            _open[place] = last;
            return nearest;
        }

        private static Vector2Int CellOf(Vector3 place) =>
            new Vector2Int(Mathf.RoundToInt(place.x / CellMeters), Mathf.RoundToInt(place.z / CellMeters));

        private static Vector3 CenterOf(Vector2Int cell, float height) => new Vector3(cell.x * CellMeters, height, cell.y * CellMeters);
    }
}
