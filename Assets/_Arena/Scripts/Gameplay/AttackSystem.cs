using System;
using System.Collections.Generic;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Where an attack starts: the muzzle for a projectile, the center for an area.</summary>
    public readonly struct AttackPlacement
    {
        public AttackPlacement(Vector3 position, Vector3 direction)
        {
            Position = position;
            Direction = direction;
        }

        public Vector3 Position { get; }
        public Vector3 Direction { get; }
    }

    /// <summary>An effect that has just appeared, for who lights it and gives it a sound.</summary>
    public readonly struct EffectView
    {
        public EffectView(GameObject visual, FighterBody owner, AbilityData ability, EffectMoment moment, float sizeMeters, Color color, bool isAnnounced)
        {
            Visual = visual;
            Owner = owner;
            Ability = ability;
            Moment = moment;
            SizeMeters = sizeMeters;
            Color = color;
            IsAnnounced = isAnnounced;
        }

        public GameObject Visual { get; }
        public FighterBody Owner { get; }
        public AbilityData Ability { get; }
        public EffectMoment Moment { get; }
        public float SizeMeters { get; }
        public Color Color { get; }
        /// <summary>False when it takes the place of an effect that was already there.</summary>
        public bool IsAnnounced { get; }
    }

    /// <summary>
    /// Flies projectiles, times area strikes and keeps what stays on the ground. It reports every
    /// hit through a callback and tells the attacker whether each combo attack landed or missed.
    /// </summary>
    public sealed class AttackSystem
    {
        /// <summary>Lifts the area signal above the floor so they do not flicker.</summary>
        private const float SignalHeight = 0.03f;
        /// <summary>Starts a little above the feet, to find steps without climbing on walls.</summary>
        private const float GroundSearchHeight = 0.5f;
        /// <summary>The search starts just above the aimed point, or it could find the floor over a ceiling.</summary>
        private const float AimLift = 0.05f;
        private const float GroundSearchDistance = 20f;
        private const float ImpactSeconds = 1.5f;
        /// <summary>A projectile that comes back gives up after this distance.</summary>
        private const float MaxReturnMeters = 60f;

        private sealed class Attack
        {
            public FighterBody Owner;
            public AbilityRelease Release;
            public Vector3 Position;
            public Vector3 Direction;
            public GameObject Prefab;
            public GameObject Visual;

            // Projectile.
            public float MetersLeft;
            public bool IsReturning;
            public bool HasHit;
            public readonly HashSet<FighterBody> AlreadyHit = new HashSet<FighterBody>();

            // Area.
            public bool HasStruck;
            public float SecondsLeft;
            public float SecondsToTick;
            public Barrier Barrier;

            public AbilityData Ability => Release.Ability;
        }

        private sealed class Impact
        {
            public GameObject Prefab;
            public GameObject Visual;
            public float SecondsLeft;
        }

        private readonly IReadOnlyList<FighterBody> _bodies;
        private readonly GameplayAssets _assets;
        private readonly EffectPool _effects;
        private readonly Transform _parent;
        private readonly Func<FighterBody, Color> _colorOf;
        private readonly Action<AttackHit> _onHit;
        private readonly Action<EffectView> _onShown;
        private readonly List<Attack> _projectiles = new List<Attack>();
        private readonly List<Attack> _areas = new List<Attack>();
        private readonly List<Impact> _impacts = new List<Impact>();
        private readonly RaycastHit[] _castResults = new RaycastHit[32];

        public AttackSystem(
            IReadOnlyList<FighterBody> bodies, GameplayAssets assets, EffectPool effects, Transform parent,
            Func<FighterBody, Color> colorOf, Action<AttackHit> onHit, Action<EffectView> onShown)
        {
            _bodies = bodies;
            _assets = assets;
            _effects = effects;
            _parent = parent;
            _colorOf = colorOf;
            _onHit = onHit;
            _onShown = onShown;
        }

        /// <summary>A dash that deals damage also strikes the place it starts from.</summary>
        public static bool Handles(AbilityData ability) =>
            ability.Delivery == AbilityDelivery.Projectile
            || ability.Delivery == AbilityDelivery.Area
            || (ability.Delivery == AbilityDelivery.Dash && ability.Damage > 0f);

        public AttackPlacement Aim(FighterBody owner, AbilityData ability)
        {
            if (ability.Delivery == AbilityDelivery.Projectile)
            {
                Vector3 origin = owner.Muzzle;
                return new AttackPlacement(origin, (owner.Controller.AimPoint - origin).normalized);
            }

            Vector3 feet = owner.Transform.position;
            Vector3 toAim = owner.Controller.AimPoint - feet;
            toAim.y = 0f;
            Vector3 direction = toAim.sqrMagnitude > 0.01f ? toAim.normalized : owner.Transform.forward;

            Vector3 offset = ability.Delivery == AbilityDelivery.Dash ? Vector3.zero
                : ability.Shape == AreaShape.Line ? direction * (ability.RangeMeters / 2f)
                : Vector3.ClampMagnitude(toAim, ability.RangeMeters);
            // Within range it lands on the floor that was aimed at, which can be higher than the owner.
            bool reachesAim = ability.Delivery == AbilityDelivery.Area && toAim.sqrMagnitude <= ability.RangeMeters * ability.RangeMeters;
            Vector3 target = feet + offset;
            if (reachesAim) target.y = Mathf.Max(feet.y, owner.Controller.AimPoint.y + AimLift - GroundSearchHeight);
            // A line starts at the feet of the owner, so its middle must not follow the height of what it crosses.
            Vector3 center = ability.Shape == AreaShape.Line ? OnGround(feet, feet.y) + offset : OnGround(target, feet.y);
            return new AttackPlacement(center, direction);
        }

        public void Launch(FighterBody owner, AbilityRelease release, AttackPlacement placement)
        {
            AbilityData ability = release.Ability;
            var attack = new Attack
            {
                Owner = owner,
                Release = release,
                Position = placement.Position,
                Direction = placement.Direction,
                MetersLeft = ability.RangeMeters,
                SecondsLeft = ability.ImpactDelaySeconds
            };
            bool isProjectile = ability.Delivery == AbilityDelivery.Projectile;
            Show(attack, _assets.EffectOf(ability),
                isProjectile ? ability.RadiusMeters * 2f * Vector3.one : GroundShape.ScaleOf(ability, ability.RadiusMeters, 1f), true);
            (isProjectile ? _projectiles : _areas).Add(attack);
        }

        /// <summary>Takes away everything that is flying or lasting, without results.</summary>
        public void Clear()
        {
            for (int index = _projectiles.Count - 1; index >= 0; index--) Finish(_projectiles, index);
            for (int index = _areas.Count - 1; index >= 0; index--) Finish(_areas, index);
        }

        public void Tick(float deltaSeconds)
        {
            // Backwards, because finished attacks are removed while iterating.
            for (int index = _projectiles.Count - 1; index >= 0; index--)
                if (AdvanceProjectile(_projectiles[index], deltaSeconds)) Finish(_projectiles, index);

            for (int index = _areas.Count - 1; index >= 0; index--)
                if (AdvanceArea(_areas[index], deltaSeconds)) Finish(_areas, index);

            for (int index = _impacts.Count - 1; index >= 0; index--)
            {
                Impact impact = _impacts[index];
                impact.SecondsLeft -= deltaSeconds;
                if (impact.SecondsLeft > 0f) continue;
                _effects.Return(impact.Prefab, impact.Visual);
                _impacts.RemoveAt(index);
            }
        }

        /// <summary>Returns true when the projectile is finished.</summary>
        private bool AdvanceProjectile(Attack attack, float deltaSeconds)
        {
            AbilityData ability = attack.Ability;
            float step = Mathf.Min(ability.MetersPerSecond * deltaSeconds, attack.MetersLeft);
            if (attack.IsReturning)
            {
                Vector3 toOwner = attack.Owner.Muzzle - attack.Position;
                if (!attack.Owner.Fighter.IsAlive || toOwner.magnitude <= step) return EndProjectile(attack);
                attack.Direction = toOwner.normalized;
            }

            bool isBlocked = TryFindObstacle(attack, step, out FighterBody target, out float distance);
            if (isBlocked && target != null && ability.Returns)
            {
                // It goes through, and the rest of the step continues in the next frame.
                attack.AlreadyHit.Add(target);
                attack.HasHit = true;
                HitDirectly(attack, target);
                step = distance;
                isBlocked = false;
            }

            attack.Position += attack.Direction * (isBlocked ? distance : step);
            attack.Visual.transform.SetPositionAndRotation(attack.Position, Quaternion.LookRotation(attack.Direction));
            attack.MetersLeft -= step;
            if (!isBlocked && attack.MetersLeft > 0f) return false;

            if (ability.Returns && !attack.IsReturning)
            {
                attack.IsReturning = true;
                attack.AlreadyHit.Clear();
                attack.MetersLeft = MaxReturnMeters;
                return false;
            }

            if (ability.ExplosionRadiusMeters > 0f) attack.HasHit |= Explode(attack);
            else if (target != null)
            {
                attack.HasHit = true;
                HitDirectly(attack, target);
            }

            if (isBlocked || ability.ExplosionRadiusMeters > 0f)
            {
                float size = Mathf.Max(ability.ExplosionRadiusMeters, ability.RadiusMeters * 2f) * 2f;
                ShowImpact(attack, size * Vector3.one);
            }
            return EndProjectile(attack);
        }

        private static bool EndProjectile(Attack attack)
        {
            attack.Owner.Fighter.ResolveAttack(attack.Release.ComboAttackId, attack.HasHit);
            return true;
        }

        private void HitDirectly(Attack attack, FighterBody target)
        {
            Vector3 direction = attack.Direction;
            direction.y = 0f;
            _onHit(new AttackHit(attack.Owner, target, attack.Ability, attack.Ability.Damage, direction.normalized, false));
        }

        private bool Explode(Attack attack)
        {
            bool hitSomeone = false;
            foreach (FighterBody body in _bodies)
            {
                if (!body.Fighter.IsAlive || !IsEnemy(attack.Owner, body)) continue;
                Vector3 offset = body.Chest - attack.Position;
                if (offset.magnitude > attack.Ability.ExplosionRadiusMeters + body.BodyRadius) continue;

                hitSomeone = true;
                _onHit(new AttackHit(attack.Owner, body, attack.Ability, attack.Ability.Damage, Away(offset, attack.Direction), false));
            }
            return hitSomeone;
        }

        /// <summary>The target is null when the obstacle is part of the arena or a barrier.</summary>
        private bool TryFindObstacle(Attack attack, float distance, out FighterBody target, out float nearest)
        {
            target = null;
            nearest = float.PositiveInfinity;
            int count = Physics.SphereCastNonAlloc(
                attack.Position, attack.Ability.RadiusMeters, attack.Direction, _castResults, distance, Physics.AllLayers);

            for (int index = 0; index < count; index++)
            {
                RaycastHit hit = _castResults[index];
                FighterBody body = BodyOf(hit.collider);
                bool passesThrough = body != null
                    ? !IsEnemy(attack.Owner, body) || attack.AlreadyHit.Contains(body)
                    : attack.IsReturning || IsOwnBarrier(attack.Owner, hit.collider);
                if (passesThrough || hit.distance >= nearest) continue;

                nearest = hit.distance;
                target = body;
            }
            return !float.IsPositiveInfinity(nearest);
        }

        /// <summary>Returns true when the area is finished.</summary>
        private bool AdvanceArea(Attack attack, float deltaSeconds)
        {
            AbilityData ability = attack.Ability;
            LingeringArea lingering = ability.Lingering;
            attack.SecondsLeft -= deltaSeconds;

            if (!attack.HasStruck)
            {
                if (attack.SecondsLeft > 0f) return false;
                attack.HasStruck = true;
                bool hitSomeone = Strike(attack, ability.Damage, false);
                attack.Owner.Fighter.ResolveAttack(attack.Release.ComboAttackId, hitSomeone);
                ShowImpact(attack, GroundShape.ScaleOf(ability, ability.RadiusMeters, 1f));
                if (lingering.Seconds <= 0f) return true;

                attack.SecondsLeft += lingering.Seconds;
                attack.SecondsToTick = lingering.TickSeconds;
                BeginLingering(attack);
                return false;
            }

            attack.SecondsToTick -= deltaSeconds;
            if (lingering.TickSeconds > 0f && attack.SecondsToTick <= 0f)
            {
                attack.SecondsToTick += lingering.TickSeconds;
                Strike(attack, lingering.TickDamage, true);
            }
            if (attack.SecondsLeft > 0f) return false;

            if (lingering.FinalDamage > 0f)
            {
                Strike(attack, lingering.FinalDamage, false);
                ShowImpact(attack, GroundShape.ScaleOf(ability, ability.RadiusMeters, 1f));
            }
            return true;
        }

        private void BeginLingering(Attack attack)
        {
            AbilityData ability = attack.Ability;
            LingeringArea lingering = ability.Lingering;
            float radius = lingering.Blocks ? lingering.BlockRadiusMeters : ability.RadiusMeters;
            Vector3 scale = GroundShape.ScaleOf(ability, radius, lingering.Blocks ? lingering.BlockHeightMeters : 1f);

            if (ability.LingeringPrefab != null)
            {
                _effects.Return(attack.Prefab, attack.Visual);
                Show(attack, ability.LingeringPrefab, scale, false);
            }
            if (!lingering.Blocks) return;

            var shape = new GroundShape(ability, attack.Position, attack.Direction, radius);
            foreach (FighterBody body in _bodies)
                if (body.Fighter.IsAlive && shape.Touches(body)) body.Teleport(shape.Outside(body));
            attack.Barrier = new Barrier(_parent, attack.Position, attack.Direction, scale);
        }

        private bool Strike(Attack attack, float damage, bool isTick)
        {
            AbilityData ability = attack.Ability;
            var shape = new GroundShape(ability, attack.Position, attack.Direction, ability.RadiusMeters);
            bool hitSomeone = false;
            foreach (FighterBody body in _bodies)
            {
                if (!body.Fighter.IsAlive || !IsEnemy(attack.Owner, body) || !shape.Touches(body)) continue;

                hitSomeone = true;
                Vector3 direction = Away(body.Transform.position - attack.Position, attack.Direction);
                _onHit(new AttackHit(attack.Owner, body, ability, damage, direction, isTick));
            }
            return hitSomeone;
        }

        private static Vector3 Away(Vector3 offset, Vector3 fallback)
        {
            offset.y = 0f;
            fallback.y = 0f;
            return offset.sqrMagnitude > 0.01f ? offset.normalized : fallback.normalized;
        }

        /// <summary>The ground below a point. Fighters may be in the air.</summary>
        private Vector3 OnGround(Vector3 point, float fallbackHeight)
        {
            Vector3 start = point + Vector3.up * GroundSearchHeight;
            int count = Physics.RaycastNonAlloc(start, Vector3.down, _castResults, GroundSearchDistance);

            float nearest = float.PositiveInfinity;
            for (int index = 0; index < count; index++)
                if (BodyOf(_castResults[index].collider) == null) nearest = Mathf.Min(nearest, _castResults[index].distance);

            float ground = float.IsPositiveInfinity(nearest) ? fallbackHeight : start.y - nearest;
            return new Vector3(point.x, ground + SignalHeight, point.z);
        }

        private void Show(Attack attack, GameObject prefab, Vector3 scale, bool isNew)
        {
            attack.Prefab = prefab;
            attack.Visual = Create(attack, prefab, scale);
            Announce(attack, attack.Visual, EffectMoment.Launch, scale, isNew);
            if (attack.Ability.EffectPrefab != null) return;

            // The placeholder is the same for everybody, so it takes the color of the element.
            foreach (Renderer renderer in attack.Visual.GetComponentsInChildren<Renderer>())
                renderer.material.color = _colorOf(attack.Owner);
        }

        private void ShowImpact(Attack attack, Vector3 scale)
        {
            GameObject prefab = attack.Ability.ImpactPrefab;
            if (prefab == null) return;
            var impact = new Impact { Prefab = prefab, Visual = Create(attack, prefab, scale), SecondsLeft = ImpactSeconds };
            _impacts.Add(impact);
            Announce(attack, impact.Visual, EffectMoment.Impact, scale, true);
        }

        private void Announce(Attack attack, GameObject visual, EffectMoment moment, Vector3 scale, bool isNew) =>
            _onShown(new EffectView(
                visual, attack.Owner, attack.Ability, moment, Mathf.Max(scale.x, scale.z), _colorOf(attack.Owner), isNew));

        private GameObject Create(Attack attack, GameObject prefab, Vector3 scale)
        {
            GameObject visual = _effects.Take(prefab, attack.Position, Quaternion.LookRotation(attack.Direction));
            visual.transform.localScale = scale;
            return visual;
        }

        private void Finish(List<Attack> attacks, int index)
        {
            Attack attack = attacks[index];
            attack.Barrier?.Remove();
            _effects.Return(attack.Prefab, attack.Visual);
            attacks.RemoveAt(index);
        }

        private FighterBody BodyOf(Collider collider)
        {
            foreach (FighterBody body in _bodies)
                if (body.Collider == collider) return body;
            return null;
        }

        private bool IsOwnBarrier(FighterBody owner, Collider collider)
        {
            foreach (Attack area in _areas)
                if (area.Barrier != null && area.Barrier.Collider == collider) return !IsEnemy(area.Owner, owner);
            return false;
        }

        private static bool IsEnemy(FighterBody owner, FighterBody other) => owner.Fighter.Team != other.Fighter.Team;
    }
}
