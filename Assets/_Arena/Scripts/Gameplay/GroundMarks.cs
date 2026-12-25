using System;
using System.Collections.Generic;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// What stays on the ground and acts on the enemies who step on it: the cracks left by hits and
    /// the trails left by dashes. It only reports who steps where: the host applies the effects.
    /// </summary>
    public sealed class GroundMarks
    {
        /// <summary>Who is higher than this above the mark is jumping over it.</summary>
        private const float StepHeight = 0.6f;
        /// <summary>Marks in the same place must not flicker.</summary>
        private const float LayerHeight = 0.004f;
        private const int Layers = 5;
        /// <summary>A guest arrives a little later than its command.</summary>
        private const float TrailExtraSeconds = 0.15f;

        private sealed class Mark
        {
            public FighterBody Owner;
            public StatusEffectData Status;
            public int Stacks;
            public Vector3 Position;
            public float RadiusMeters;
            public float SecondsLeft;
            /// <summary>Null for a mark that has no front.</summary>
            public Quaternion? Rotation;
            public GameObject Prefab;
            public GameObject Visual;
            /// <summary>Shared by the marks of a trail, which acts once. Null for a mark that acts as long as somebody is on it.</summary>
            public HashSet<FighterBody> AlreadyStepped;
        }

        private sealed class Trail
        {
            public FighterBody Owner;
            public AbilityData Ability;
            public Vector3 LastPosition;
            public float MetersLeft;
            public float SecondsLeft;
            public readonly HashSet<FighterBody> AlreadyStepped = new HashSet<FighterBody>();
        }

        private readonly IReadOnlyList<FighterBody> _bodies;
        private readonly EffectPool _effects;
        private readonly Func<FighterBody, StatusEffectData> _statusOf;
        private readonly Func<Vector3, Vector3> _onGround;
        private readonly Action<GroundContact> _onStepped;
        private readonly List<Mark> _marks = new List<Mark>();
        private readonly List<Trail> _trails = new List<Trail>();
        private int _layer;

        public GroundMarks(
            IReadOnlyList<FighterBody> bodies, EffectPool effects, Func<FighterBody, StatusEffectData> statusOf,
            Func<Vector3, Vector3> onGround, Action<GroundContact> onStepped)
        {
            _bodies = bodies;
            _effects = effects;
            _statusOf = statusOf;
            _onGround = onGround;
            _onStepped = onStepped;
        }

        /// <summary>The status stays in this place and acts on the enemies of the owner. The position is already on the ground.</summary>
        public void Leave(FighterBody owner, StatusEffectData status, int stacks, Vector3 position)
        {
            Add(new Mark
            {
                Owner = owner,
                Status = status,
                Stacks = stacks,
                Position = position,
                RadiusMeters = status.GroundRadiusMeters,
                SecondsLeft = status.GroundSeconds,
                Prefab = status.VfxPrefab
            });
        }

        /// <summary>Follows the owner until the dash is over.</summary>
        public void BeginTrail(FighterBody owner, AbilityData ability)
        {
            var trail = new Trail
            {
                Owner = owner,
                Ability = ability,
                LastPosition = owner.Transform.position,
                MetersLeft = ability.RangeMeters,
                SecondsLeft = ability.RangeMeters / ability.MetersPerSecond + TrailExtraSeconds
            };
            _trails.Add(trail);
            // Where the dash goes is known only after the first step.
            if (!ability.Trail.FollowsDash) Drop(trail, trail.LastPosition, Vector3.zero);
        }

        public void Tick(float deltaSeconds)
        {
            for (int index = _trails.Count - 1; index >= 0; index--)
                if (Extend(_trails[index], deltaSeconds)) _trails.RemoveAt(index);

            for (int index = _marks.Count - 1; index >= 0; index--)
            {
                Mark mark = _marks[index];
                mark.SecondsLeft -= deltaSeconds;
                if (mark.SecondsLeft <= 0f) Remove(index);
                else if (mark.Stacks > 0) Touch(mark);
            }
        }

        public void Clear()
        {
            _trails.Clear();
            for (int index = _marks.Count - 1; index >= 0; index--) Remove(index);
        }

        /// <summary>Returns true when the trail is complete.</summary>
        private bool Extend(Trail trail, float deltaSeconds)
        {
            trail.SecondsLeft -= deltaSeconds;
            float spacing = trail.Ability.Trail.RadiusMeters;
            Vector3 toOwner = trail.Owner.Transform.position - trail.LastPosition;
            toOwner.y = 0f;
            // Several in a frame, when the dash is fast.
            while (toOwner.magnitude >= spacing && trail.MetersLeft >= spacing)
            {
                Vector3 step = toOwner.normalized * spacing;
                trail.LastPosition += step;
                trail.LastPosition.y = trail.Owner.Transform.position.y;
                trail.MetersLeft -= spacing;
                toOwner -= step;
                Drop(trail, trail.LastPosition, step);
            }
            return trail.SecondsLeft <= 0f || trail.MetersLeft < spacing || !trail.Owner.Fighter.IsAlive;
        }

        private void Drop(Trail trail, Vector3 position, Vector3 step)
        {
            DashTrail data = trail.Ability.Trail;
            Add(new Mark
            {
                Owner = trail.Owner,
                Status = _statusOf(trail.Owner),
                Stacks = trail.Ability.Target.StatusStacks,
                Position = data.FollowsDash ? position : _onGround(position),
                Rotation = data.FollowsDash ? Quaternion.LookRotation(step) : (Quaternion?)null,
                RadiusMeters = data.RadiusMeters,
                SecondsLeft = data.Seconds,
                Prefab = data.Prefab,
                AlreadyStepped = trail.AlreadyStepped
            });
        }

        private void Add(Mark mark)
        {
            _marks.Add(mark);
            if (mark.Prefab == null) return;
            _layer = (_layer + 1) % Layers;
            // Turned at random, so marks in a row do not look like copies.
            Quaternion turn = mark.Rotation ?? Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f);
            mark.Visual = _effects.Take(mark.Prefab, mark.Position + Vector3.up * (_layer * LayerHeight), turn);
            mark.Visual.transform.localScale = new Vector3(mark.RadiusMeters * 2f, 1f, mark.RadiusMeters * 2f);
        }

        private void Remove(int index)
        {
            Mark mark = _marks[index];
            if (mark.Visual != null) _effects.Return(mark.Prefab, mark.Visual);
            _marks.RemoveAt(index);
        }

        private void Touch(Mark mark)
        {
            foreach (FighterBody body in _bodies)
            {
                if (!body.CanBeHitBy(mark.Owner) || !IsOn(mark, body)) continue;
                if (mark.AlreadyStepped != null && !mark.AlreadyStepped.Add(body)) continue;
                _onStepped(new GroundContact(mark.Owner, body, mark.Status, mark.Stacks));
            }
        }

        private static bool IsOn(Mark mark, FighterBody body)
        {
            Vector3 offset = body.Transform.position - mark.Position;
            bool isAtItsHeight = Mathf.Abs(offset.y) <= StepHeight;
            offset.y = 0f;
            return isAtItsHeight && offset.magnitude <= mark.RadiusMeters + body.BodyRadius;
        }
    }
}
