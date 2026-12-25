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
        /// <summary>A structure is thick, so it can not jump over anybody with steps this long.</summary>
        private const float StructureStepMeters = 0.4f;
        /// <summary>Looking at the foot of a structure throws it forward instead of into the ground.</summary>
        private const float MinThrowMeters = 8f;
        /// <summary>The same structure can be a little apart on two machines.</summary>
        private const float SameStructureMeters = 1f;
        /// <summary>Middle of the bubble that destroys projectiles, above the feet of who is inside.</summary>
        private const float BubbleHeight = 1f;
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

            /// <summary>What was thrown, for a structure in flight.</summary>
            public Attack Structure;

            public AbilityData Ability => Release.Ability;
            public bool IsBubble => HasStruck && Ability.Lingering.DestroysProjectiles;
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
        private readonly List<Attack> _thrown = new List<Attack>();
        /// <summary>The structure under the crosshair when the heavy attack of a fighter began.</summary>
        private readonly Dictionary<FighterBody, Attack> _grabbed = new Dictionary<FighterBody, Attack>();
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
            || ability.Delivery == AbilityDelivery.Structure
            || (ability.Delivery == AbilityDelivery.Dash && ability.Damage > 0f);

        public bool AimsAtStructure(FighterBody owner) => FindAimed(owner) != null;

        /// <summary>Remembers the own structure under the crosshair, if there is one.</summary>
        public void Grab(FighterBody owner) => _grabbed[owner] = FindAimed(owner);

        /// <summary>False also when the structure has ended after it was grabbed.</summary>
        public bool HasGrabbed(FighterBody owner) =>
            _grabbed.TryGetValue(owner, out Attack structure) && structure != null && _areas.Contains(structure);

        public AttackPlacement Aim(FighterBody owner, AbilityData ability)
        {
            if (ability.Delivery == AbilityDelivery.Structure)
            {
                Attack structure = _grabbed[owner];
                return new AttackPlacement(structure.Position, ThrowDirection(owner, structure));
            }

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
            if (ability.Delivery == AbilityDelivery.Structure)
            {
                Throw(owner, release, placement);
                return;
            }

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
            for (int index = _thrown.Count - 1; index >= 0; index--) Finish(_thrown, index);
            _grabbed.Clear();
        }

        public void Tick(float deltaSeconds)
        {
            FollowUsers();
            // Backwards, because finished attacks are removed while iterating.
            for (int index = _projectiles.Count - 1; index >= 0; index--)
                if (AdvanceProjectile(_projectiles[index], deltaSeconds)) Finish(_projectiles, index);

            for (int index = _areas.Count - 1; index >= 0; index--)
                if (AdvanceArea(_areas[index], deltaSeconds)) Finish(_areas, index);

            for (int index = _thrown.Count - 1; index >= 0; index--)
                if (AdvanceStructure(_thrown[index], deltaSeconds)) Finish(_thrown, index);

            for (int index = _impacts.Count - 1; index >= 0; index--)
            {
                Impact impact = _impacts[index];
                impact.SecondsLeft -= deltaSeconds;
                if (impact.SecondsLeft > 0f) continue;
                _effects.Return(impact.Prefab, impact.Visual);
                _impacts.RemoveAt(index);
            }
        }

        /// <summary>Before the projectiles, so a bubble protects who runs with it.</summary>
        private void FollowUsers()
        {
            foreach (Attack area in _areas)
            {
                if (!area.Ability.IsAroundUser || !area.Owner.Fighter.IsAlive) continue;
                area.Position = area.Owner.Transform.position + Vector3.up * SignalHeight;
                area.Visual.transform.position = area.Position;
            }
        }

        /// <summary>True when the next step of a projectile touches the bubble of an enemy.</summary>
        private bool IsDestroyed(Attack attack, Vector3 center, float radius, float step)
        {
            foreach (Attack area in _areas)
            {
                if (!area.IsBubble || !IsEnemy(area.Owner, attack.Owner)) continue;
                Vector3 toBubble = area.Position + Vector3.up * BubbleHeight - center;
                float along = Mathf.Clamp(Vector3.Dot(toBubble, attack.Direction), 0f, step);
                if ((toBubble - attack.Direction * along).magnitude <= area.Ability.RadiusMeters + radius) return true;
            }
            return false;
        }

        /// <summary>The nearest own structure on the line of the crosshair, if nothing of the arena covers it.</summary>
        private Attack FindAimed(FighterBody owner)
        {
            Vector3 toAim = owner.Controller.AimPoint - owner.Controller.AimOrigin;
            var look = new Ray(owner.Controller.AimOrigin, toAim.normalized);
            Attack aimed = null;
            // The look goes through structures, so its end is always behind them.
            float nearest = toAim.magnitude;
            foreach (Attack area in _areas)
            {
                if (area.Owner != owner || area.Barrier == null) continue;
                if (!area.Barrier.Collider.Raycast(look, out RaycastHit hit, nearest)) continue;
                nearest = hit.distance;
                aimed = area;
            }
            return aimed;
        }

        private static Vector3 ThrowDirection(FighterBody owner, Attack structure)
        {
            Vector3 center = structure.Position + Vector3.up * (structure.Ability.Lingering.BlockHeightMeters / 2f);
            Vector3 toAim = owner.Controller.AimPoint - center;
            Vector3 flat = toAim;
            flat.y = 0f;
            if (flat.magnitude >= MinThrowMeters) return toAim.normalized;

            // The aimed point is too near, or behind the center: only the direction of the look counts.
            Vector3 look = owner.Controller.AimPoint - owner.Controller.AimOrigin;
            look.y = 0f;
            return look.sqrMagnitude > 0.01f ? look.normalized : owner.Transform.forward;
        }

        /// <summary>The structure leaves the ground: it is no longer an obstacle and becomes the projectile.</summary>
        private void Throw(FighterBody owner, AbilityRelease release, AttackPlacement placement)
        {
            Attack structure = NearestStructure(owner, placement.Position);
            _grabbed.Remove(owner);
            if (structure == null)
            {
                // Only on the machine of a guest, when the structure has already ended there.
                owner.Fighter.ResolveAttack(release.ComboAttackId, false);
                return;
            }

            _areas.Remove(structure);
            structure.Barrier.Remove();
            LingeringArea shape = structure.Ability.Lingering;
            var thrown = new Attack
            {
                Owner = owner,
                Release = release,
                Structure = structure,
                Position = structure.Position,
                Direction = placement.Direction,
                MetersLeft = release.Ability.RangeMeters,
                Prefab = structure.Prefab,
                Visual = structure.Visual
            };
            _thrown.Add(thrown);
            Announce(thrown, thrown.Visual, EffectMoment.Launch,
                GroundShape.ScaleOf(structure.Ability, shape.BlockRadiusMeters, shape.BlockHeightMeters), true);
        }

        private Attack NearestStructure(FighterBody owner, Vector3 position)
        {
            Attack found = null;
            float nearest = SameStructureMeters;
            foreach (Attack area in _areas)
            {
                if (area.Owner != owner || area.Barrier == null) continue;
                float distance = Vector3.Distance(area.Position, position);
                if (distance > nearest) continue;
                nearest = distance;
                found = area;
            }
            return found;
        }

        /// <summary>Returns true when the structure is broken: on the first enemy, on an obstacle or at the end of the range.</summary>
        private bool AdvanceStructure(Attack attack, float deltaSeconds)
        {
            float left = Mathf.Min(attack.Ability.MetersPerSecond * deltaSeconds, attack.MetersLeft);
            attack.MetersLeft -= left;
            LingeringArea shape = attack.Structure.Ability.Lingering;
            bool isOver = attack.MetersLeft <= 0f;
            if (IsDestroyed(attack, attack.Position + Vector3.up * (shape.BlockHeightMeters / 2f), shape.BlockRadiusMeters, left))
            {
                isOver = true;
                left = 0f;
            }
            while (left > 0f && !attack.HasHit)
            {
                float step = Mathf.Min(left, StructureStepMeters);
                bool isBlocked = TryFindWall(attack, step, out float distance);
                attack.Position += attack.Direction * (isBlocked ? distance : step);
                attack.HasHit = StrikeWithStructure(attack);
                isOver |= isBlocked;
                left = isBlocked ? 0f : left - step;
            }
            attack.Visual.transform.position = attack.Position;
            if (!isOver && !attack.HasHit) return false;

            AbilityData structure = attack.Structure.Ability;
            Vector3 size = GroundShape.ScaleOf(structure, structure.Lingering.BlockRadiusMeters, 1f);
            ShowImpact(attack, Mathf.Max(size.x, size.z) * Vector3.one);
            return EndProjectile(attack);
        }

        /// <summary>The arena and enemy structures stop it. What it touched from the start does not.</summary>
        private bool TryFindWall(Attack attack, float distance, out float nearest)
        {
            AbilityData structure = attack.Structure.Ability;
            float radius = structure.Lingering.BlockRadiusMeters;
            Vector3 center = attack.Position + Vector3.up * (structure.Lingering.BlockHeightMeters / 2f);
            // A wall also feels obstacles halfway to its ends.
            bool isWide = structure.Shape == AreaShape.Wall;
            Vector3 side = Vector3.Cross(Vector3.up, attack.Structure.Direction) * (structure.LengthMeters / 4f);

            nearest = float.PositiveInfinity;
            for (int place = isWide ? -1 : 0; place <= (isWide ? 1 : 0); place++)
            {
                int count = Physics.SphereCastNonAlloc(
                    center + side * place, radius, attack.Direction, _castResults, distance, Physics.AllLayers);
                for (int index = 0; index < count; index++)
                {
                    RaycastHit hit = _castResults[index];
                    if (hit.distance <= 0f || hit.distance >= nearest) continue;
                    if (BodyOf(hit.collider) != null || IsOwnBarrier(attack.Owner, hit.collider)) continue;
                    nearest = hit.distance;
                }
            }
            return !float.IsPositiveInfinity(nearest);
        }

        private bool StrikeWithStructure(Attack attack)
        {
            AbilityData ability = attack.Ability;
            AbilityData structure = attack.Structure.Ability;
            var shape = new GroundShape(
                structure, attack.Position, attack.Structure.Direction, structure.Lingering.BlockRadiusMeters + ability.RadiusMeters);
            Vector3 push = attack.Direction;
            push.y = 0f;
            bool hitSomeone = false;
            foreach (FighterBody body in _bodies)
            {
                if (!body.Fighter.IsAlive || !IsEnemy(attack.Owner, body) || !shape.Touches(body)) continue;
                hitSomeone = true;
                _onHit(new AttackHit(attack.Owner, body, ability, ability.Damage, push.normalized, false));
            }
            return hitSomeone;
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

            if (IsDestroyed(attack, attack.Position, ability.RadiusMeters, step))
            {
                ShowImpact(attack, ability.RadiusMeters * 4f * Vector3.one);
                return EndProjectile(attack);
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
