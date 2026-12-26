using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Tells the interface where to write over the heads, without giving away who is hidden.</summary>
    public sealed class FighterPlaces : IFighterPlaces
    {
        /// <summary>Over the tallest helmet.</summary>
        private const float OverheadMeters = 2.02f;

        private readonly IReadOnlyList<FighterBody> _bodies;
        private readonly Transform _camera;
        private readonly RaycastHit[] _results = new RaycastHit[16];

        public FighterPlaces(IReadOnlyList<FighterBody> bodies, Transform camera)
        {
            _bodies = bodies;
            _camera = camera;
        }

        public bool TryGetOverhead(IFighterView fighter, out WorldPoint point)
        {
            point = default;
            FighterBody body = Find(fighter);
            if (body == null || !fighter.IsAlive || body.IsUnderground || IsCovered(body)) return false;
            Vector3 place = body.Transform.position + Vector3.up * OverheadMeters;
            point = new WorldPoint(place.x, place.y, place.z);
            return true;
        }

        /// <summary>The arena or a structure hides both the head and the chest.</summary>
        private bool IsCovered(FighterBody body) =>
            IsBlocked(body.Transform.position + Vector3.up * FighterBody.EyesMeters) && IsBlocked(body.Chest);

        private bool IsBlocked(Vector3 point)
        {
            Vector3 toPoint = point - _camera.position;
            int count = Physics.RaycastNonAlloc(_camera.position, toPoint.normalized, _results, toPoint.magnitude, Physics.AllLayers);
            for (int index = 0; index < count; index++)
                if (!IsFighter(_results[index].collider)) return true;
            return false;
        }

        private bool IsFighter(Collider collider)
        {
            foreach (FighterBody body in _bodies)
                if (body.Collider == collider) return true;
            return false;
        }

        private FighterBody Find(IFighterView fighter)
        {
            foreach (FighterBody body in _bodies)
                if (body.Fighter == fighter) return body;
            return null;
        }
    }
}
