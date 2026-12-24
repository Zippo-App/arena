using System;
using System.Collections.Generic;
using Arena.Combat;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Flies projectiles and times area strikes. It reports every hit through a callback and
    /// tells the attacker whether each combo attack landed or missed.
    /// </summary>
    public sealed class AttackSystem
    {
        private const float MaxAreaHeightDifference = 3f;
        /// <summary>Lifts the area signal above the floor so they do not flicker.</summary>
        private const float SignalHeight = 0.03f;
        /// <summary>Starts a little above the feet, to find steps without climbing on walls.</summary>
        private const float GroundSearchHeight = 0.5f;
        private const float GroundSearchDistance = 20f;

        private sealed class Attack
        {
            public FighterBody Owner;
            public AbilityRelease Release;
            public GameObject Prefab;
            public GameObject Visual;
            public Vector3 Position;
            public Vector3 Direction;
            public float MetersLeft;
            public float SecondsLeft;
        }

        private readonly IReadOnlyList<FighterBody> _bodies;
        private readonly GameplayAssets _assets;
        private readonly EffectPool _effects;
        private readonly Func<FighterBody, Color> _colorOf;
        private readonly Action<FighterBody, FighterBody, float> _onHit;
        private readonly List<Attack> _projectiles = new List<Attack>();
        private readonly List<Attack> _strikes = new List<Attack>();
        private readonly RaycastHit[] _castResults = new RaycastHit[16];

        public AttackSystem(
            IReadOnlyList<FighterBody> bodies, GameplayAssets assets, EffectPool effects,
            Func<FighterBody, Color> colorOf, Action<FighterBody, FighterBody, float> onHit)
        {
            _bodies = bodies;
            _assets = assets;
            _effects = effects;
            _colorOf = colorOf;
            _onHit = onHit;
        }

        public void LaunchProjectile(FighterBody owner, AbilityRelease release)
        {
            Vector3 origin = owner.Muzzle;
            Vector3 direction = (owner.Controller.AimPoint - origin).normalized;
            Attack attack = Create(owner, release, origin, direction, release.Ability.RadiusMeters * 2f * Vector3.one);
            attack.MetersLeft = release.Ability.RangeMeters;
            _projectiles.Add(attack);
        }

        public void PlaceStrike(FighterBody owner, AbilityRelease release)
        {
            float diameter = release.Ability.RadiusMeters * 2f;
            Attack attack = Create(
                owner, release, GroundPoint(owner, release.Ability.RangeMeters), Vector3.forward, new Vector3(diameter, 1f, diameter));
            attack.SecondsLeft = release.Ability.ImpactDelaySeconds;
            _strikes.Add(attack);
        }

        public void Tick(float deltaSeconds)
        {
            // Backwards, because finished attacks are removed while iterating.
            for (int index = _projectiles.Count - 1; index >= 0; index--)
                if (AdvanceProjectile(_projectiles[index], deltaSeconds)) Finish(_projectiles, index);

            for (int index = _strikes.Count - 1; index >= 0; index--)
            {
                _strikes[index].SecondsLeft -= deltaSeconds;
                if (_strikes[index].SecondsLeft > 0f) continue;
                Strike(_strikes[index]);
                Finish(_strikes, index);
            }
        }

        private Attack Create(FighterBody owner, AbilityRelease release, Vector3 position, Vector3 direction, Vector3 placeholderScale)
        {
            GameObject prefab = _assets.EffectOf(release.Ability);
            GameObject visual = _effects.Take(prefab, position, Quaternion.LookRotation(direction));
            if (release.Ability.EffectPrefab == null)
            {
                visual.transform.localScale = placeholderScale;
                foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>())
                    renderer.material.color = _colorOf(owner);
            }

            return new Attack
            {
                Owner = owner,
                Release = release,
                Prefab = prefab,
                Visual = visual,
                Position = position,
                Direction = direction
            };
        }

        /// <summary>Returns true when the projectile has hit something or reached its range.</summary>
        private bool AdvanceProjectile(Attack attack, float deltaSeconds)
        {
            AbilityData ability = attack.Release.Ability;
            float step = Mathf.Min(ability.MetersPerSecond * deltaSeconds, attack.MetersLeft);

            if (TryFindObstacle(attack, step, out FighterBody target))
            {
                if (target != null) _onHit(attack.Owner, target, ability.Damage);
                attack.Owner.Fighter.ResolveAttack(attack.Release.ComboAttackId, target != null);
                return true;
            }

            attack.Position += attack.Direction * step;
            attack.Visual.transform.position = attack.Position;
            attack.MetersLeft -= step;
            if (attack.MetersLeft > 0f) return false;

            attack.Owner.Fighter.ResolveAttack(attack.Release.ComboAttackId, false);
            return true;
        }

        /// <summary>The target is null when the obstacle is part of the arena.</summary>
        private bool TryFindObstacle(Attack attack, float distance, out FighterBody target)
        {
            target = null;
            int count = Physics.SphereCastNonAlloc(
                attack.Position, attack.Release.Ability.RadiusMeters, attack.Direction, _castResults, distance);

            float nearest = float.PositiveInfinity;
            for (int index = 0; index < count; index++)
            {
                RaycastHit hit = _castResults[index];
                FighterBody body = BodyOf(hit.collider);
                bool passesThrough = body != null && !IsEnemy(attack.Owner, body);
                if (passesThrough || hit.distance >= nearest) continue;

                nearest = hit.distance;
                target = body;
            }
            return !float.IsPositiveInfinity(nearest);
        }

        private void Strike(Attack attack)
        {
            AbilityData ability = attack.Release.Ability;
            bool hitSomeone = false;
            foreach (FighterBody body in _bodies)
            {
                if (!body.Fighter.IsAlive || !IsEnemy(attack.Owner, body)) continue;

                Vector3 offset = body.Transform.position - attack.Position;
                float horizontal = new Vector2(offset.x, offset.z).magnitude;
                if (horizontal > ability.RadiusMeters + body.BodyRadius || Mathf.Abs(offset.y) > MaxAreaHeightDifference) continue;

                hitSomeone = true;
                _onHit(attack.Owner, body, ability.Damage);
            }
            attack.Owner.Fighter.ResolveAttack(attack.Release.ComboAttackId, hitSomeone);
        }

        /// <summary>The ground under the crosshair, no farther than the range. The owner may be in the air.</summary>
        private Vector3 GroundPoint(FighterBody owner, float range)
        {
            Vector3 feet = owner.Transform.position;
            Vector3 offset = owner.Controller.AimPoint - feet;
            offset.y = 0f;
            Vector3 point = feet + Vector3.ClampMagnitude(offset, range);
            Vector3 start = point + Vector3.up * GroundSearchHeight;
            int count = Physics.RaycastNonAlloc(start, Vector3.down, _castResults, GroundSearchDistance);

            float nearest = float.PositiveInfinity;
            for (int index = 0; index < count; index++)
                if (BodyOf(_castResults[index].collider) == null) nearest = Mathf.Min(nearest, _castResults[index].distance);

            float ground = float.IsPositiveInfinity(nearest) ? feet.y : start.y - nearest;
            return new Vector3(point.x, ground + SignalHeight, point.z);
        }

        private void Finish(List<Attack> attacks, int index)
        {
            _effects.Return(attacks[index].Prefab, attacks[index].Visual);
            attacks.RemoveAt(index);
        }

        private FighterBody BodyOf(Collider collider)
        {
            foreach (FighterBody body in _bodies)
                if (body.Collider == collider) return body;
            return null;
        }

        private static bool IsEnemy(FighterBody owner, FighterBody other) => owner.Fighter.Team != other.Fighter.Team;
    }
}
