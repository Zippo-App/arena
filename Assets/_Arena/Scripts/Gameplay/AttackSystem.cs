using System;
using System.Collections.Generic;
using System.Linq;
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
        /// <summary>Of the light that it throws around.</summary>
        public Color Color { get; }
        /// <summary>False when it takes the place of an effect that was already there.</summary>
        public bool IsAnnounced { get; }
    }

    /// <summary>
    /// Flies projectiles, times area strikes, follows dives and keeps what stays on the ground. It reports every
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
        /// <summary>Only flat enough ground keeps a mark: walls do not.</summary>
        private const float MinFloorNormal = 0.6f;
        /// <summary>A dive ends this near to the ground.</summary>
        private const float LandingMeters = 0.4f;
        /// <summary>Who dives against a wall falls: the strike comes when they land, or after this time.</summary>
        private const float MaxDiveSeconds = 3f;
        /// <summary>Width of the flames around who dives.</summary>
        private const float DiveEffectMeters = 2f;
        /// <summary>An area that pursues stops this far from a wall.</summary>
        private const float PursuitClearance = 0.6f;

        /// <summary>A shot is seen to leave the palm, and joins its real path within this distance.</summary>
        private const float PalmMeters = 3f;
        /// <summary>A hand further than this from where shots start is in the middle of something else.</summary>
        private const float MaxPalmMeters = 1.2f;
        /// <summary>Height at which the cone effects are drawn, and how far up they can move to reach the hand.</summary>
        private const float ConeMeters = 1.1f;
        private const float MaxConeRiseMeters = 0.5f;

        private sealed class Attack
        {
            public FighterBody Owner;
            /// <summary>Whose status it leaves. It stays the same when the attack is sent back.</summary>
            public StatusEffectData Status;
            public AbilityRelease Release;
            public Vector3 Position;
            public Vector3 Direction;
            public GameObject Prefab;
            public GameObject Visual;

            // Projectile.
            public float MetersLeft;
            public bool IsReturning;
            public bool HasHit;
            public int BouncesLeft;
            /// <summary>From the real position to where it is seen, when it starts.</summary>
            public Vector3 FromPalm;
            public float MetersFlown;
            public readonly HashSet<FighterBody> AlreadyHit = new HashSet<FighterBody>();

            // Area.
            public bool HasStruck;
            /// <summary>It has slammed somebody who was in the air.</summary>
            public bool HasSlammed;
            public float SecondsLeft;
            public float SecondsToTick;
            /// <summary>The last strike, when the area is over.</summary>
            public bool IsEnding;
            public Barrier Barrier;
            /// <summary>For <see cref="AreaShape.ClosingWalls"/>, which replace the single visual.</summary>
            public ClosingWalls Walls;

            /// <summary>What was thrown, for a structure in flight.</summary>
            public Attack Structure;

            /// <summary>For <see cref="AbilityDelivery.Wave"/>.</summary>
            public WaveFront Wave;
            public readonly HashSet<FighterBody> AlreadyCarried = new HashSet<FighterBody>();

            public AbilityData Ability => Release.Ability;
            public Vector3 VisiblePosition => Position + FromPalm * Mathf.Pow(1f - Mathf.Clamp01(MetersFlown / PalmMeters), 2f);
            public bool Destroys => HasStruck && Ability.Lingering.DestroysProjectiles;
            public bool Reflects => HasStruck && Ability.Lingering.ReflectsProjectiles;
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
        private readonly HitRuleset _hits;
        private readonly Transform _parent;
        private readonly Func<FighterBody, CharacterData> _characterOf;
        private readonly Action<AttackHit> _onHit;
        private readonly Action<EffectView> _onShown;
        private readonly List<Attack> _projectiles = new List<Attack>();
        private readonly List<Attack> _areas = new List<Attack>();
        private readonly List<Attack> _thrown = new List<Attack>();
        private readonly List<Attack> _waves = new List<Attack>();
        private readonly AttachedEffects _attached;
        /// <summary>The structure under the crosshair when the heavy attack of a fighter began.</summary>
        private readonly Dictionary<FighterBody, Attack> _grabbed = new Dictionary<FighterBody, Attack>();
        private readonly List<Impact> _impacts = new List<Impact>();
        private readonly GroundMarks _marks;
        private readonly RaycastHit[] _castResults = new RaycastHit[32];

        public AttackSystem(
            IReadOnlyList<FighterBody> bodies, GameplayAssets assets, HitRuleset hits, EffectPool effects, Transform parent,
            Func<FighterBody, CharacterData> characterOf, Action<AttackHit> onHit, Action<GroundContact> onStepped, Action<EffectView> onShown)
        {
            _bodies = bodies;
            _assets = assets;
            _hits = hits;
            _effects = effects;
            _parent = parent;
            _characterOf = characterOf;
            _onHit = onHit;
            _onShown = onShown;
            _attached = new AttachedEffects(effects, onHit, onShown, StatusOf, owner => _characterOf(owner).Element.LightColor);
            _marks = new GroundMarks(
                bodies, effects, StatusOf, position => OnGround(position, position.y), onStepped);
        }

        /// <summary>A dash that deals damage also strikes the place it starts from, and it can leave a trail.</summary>
        public static bool Handles(AbilityData ability) =>
            ability.Delivery == AbilityDelivery.Projectile
            || ability.Delivery == AbilityDelivery.Area
            || ability.Delivery == AbilityDelivery.Structure
            || ability.Delivery == AbilityDelivery.Dive
            || ability.Delivery == AbilityDelivery.Wave
            || (ability.Delivery == AbilityDelivery.Dash && (ability.Damage > 0f || ability.Trail.Exists));

        /// <summary>What is seen of the own structure under the crosshair, or null.</summary>
        public GameObject AimedStructure(FighterBody owner) => FindAimed(owner)?.Visual;

        /// <summary>Remembers the own structure under the crosshair, if there is one.</summary>
        public void Grab(FighterBody owner) => _grabbed[owner] = FindAimed(owner);

        /// <summary>False also when the structure has ended after it was grabbed.</summary>
        public bool HasGrabbed(FighterBody owner) =>
            _grabbed.TryGetValue(owner, out Attack structure) && structure != null && _areas.Contains(structure);

        /// <param name="shot">For abilities that shoot several projectiles: the number of this one, from 0.</param>
        public AttackPlacement Aim(FighterBody owner, AbilityData ability, int shot = 0)
        {
            if (ability.Delivery == AbilityDelivery.Structure)
            {
                Attack structure = _grabbed[owner];
                return new AttackPlacement(structure.Position, ThrowDirection(owner, structure));
            }

            if (ability.Delivery == AbilityDelivery.Projectile)
            {
                Vector3 origin = owner.Muzzle;
                Quaternion turn = Quaternion.Euler(0f, ability.Salvo.DegreesOf(shot), 0f);
                return new AttackPlacement(origin, turn * (owner.Controller.AimPoint - origin).normalized);
            }

            if (ability.Delivery == AbilityDelivery.Dive)
                return new AttackPlacement(owner.Transform.position, DiveDirection(owner, ability));

            Vector3 feet = owner.Transform.position;
            Vector3 toAim = owner.Controller.AimPoint - feet;
            toAim.y = 0f;
            Vector3 direction = toAim.sqrMagnitude > 0.01f ? toAim.normalized : owner.Transform.forward;

            Vector3 offset = ability.Delivery == AbilityDelivery.Dash || ability.Delivery == AbilityDelivery.Wave || ability.Shape == AreaShape.Cone ? Vector3.zero
                : ability.Shape == AreaShape.Line ? direction * (ability.RangeMeters / 2f)
                : Vector3.ClampMagnitude(toAim, ability.RangeMeters);
            // Within range it lands on the floor that was aimed at, which can be higher than the owner.
            bool reachesAim = ability.Delivery == AbilityDelivery.Area && ability.Shape != AreaShape.Cone && toAim.sqrMagnitude <= ability.RangeMeters * ability.RangeMeters;
            Vector3 target = feet + offset;
            if (reachesAim) target.y = Mathf.Max(feet.y, owner.Controller.AimPoint.y + AimLift - GroundSearchHeight);
            // A line starts at the feet of the owner, so its middle must not follow the height of what it crosses.
            // Who throws a cone can be in the air: it starts from them, not from the ground.
            Vector3 center = ability.Shape == AreaShape.Cone ? feet
                : ability.Shape == AreaShape.Line ? OnGround(feet, feet.y) + offset : OnGround(target, feet.y);
            return new AttackPlacement(center, direction);
        }

        /// <summary>Always down, so on flat ground it lands within the range.</summary>
        private static Vector3 DiveDirection(FighterBody owner, AbilityData ability)
        {
            // From the feet, which are what lands on the crosshair.
            Vector3 direction = owner.Controller.AimPoint - owner.Transform.position;
            var flat = new Vector3(direction.x, 0f, direction.z);
            if (flat.sqrMagnitude < 0.01f && direction.y >= 0f) flat = direction = owner.Transform.forward;
            direction.y = Mathf.Min(direction.y, -flat.magnitude * ability.LeapMeters / ability.RangeMeters);
            return direction.normalized;
        }

        public void Launch(FighterBody owner, AbilityRelease release, AttackPlacement placement)
        {
            AbilityData ability = release.Ability;
            if (ability.Delivery == AbilityDelivery.Dash)
            {
                if (ability.Trail.Exists) _marks.BeginTrail(owner, ability);
                if (ability.Damage <= 0f) return;
            }
            if (ability.Delivery == AbilityDelivery.Structure)
            {
                Throw(owner, release, placement);
                return;
            }

            var attack = new Attack
            {
                Owner = owner,
                Status = StatusOf(owner),
                BouncesLeft = ability.Bounces,
                Release = release,
                Position = placement.Position,
                Direction = placement.Direction,
                MetersLeft = ability.RangeMeters,
                SecondsLeft = ability.ImpactDelaySeconds
            };
            if (ability.Shape == AreaShape.ClosingWalls)
            {
                BeginWalls(attack, placement);
                return;
            }
            if (ability.Delivery == AbilityDelivery.Dive)
            {
                attack.SecondsLeft = MaxDiveSeconds;
                attack.Position = owner.Chest;
                Show(attack, _assets.EffectOf(ability), DiveEffectMeters * Vector3.one, true);
                _areas.Add(attack);
                return;
            }
            bool isProjectile = ability.Delivery == AbilityDelivery.Projectile;
            if (ability.Delivery == AbilityDelivery.Wave)
                attack.Wave = new WaveFront(ability, attack.Position, attack.Direction, OnGround, (from, direction, meters) => IsBlocked(owner, from, direction, meters));
            if (isProjectile) attack.FromPalm = PalmOffset(owner, placement.Position);
            Show(attack, _assets.EffectOf(ability),
                isProjectile ? ability.RadiusMeters * 2f * Vector3.one : GroundShape.ScaleOf(ability, ability.RadiusMeters, 1f), true);
            (isProjectile ? _projectiles : attack.Wave != null ? _waves : _areas).Add(attack);
        }

        private static Vector3 PalmOffset(FighterBody owner, Vector3 start)
        {
            Vector3 offset = owner.VisibleMuzzle - start;
            return offset.magnitude > MaxPalmMeters ? Vector3.zero : offset;
        }

        /// <summary>What a projectile leaves on who it has hit. The hits it deals are reported like the others.</summary>
        public void Attach(FighterBody owner, AbilityData ability, FighterBody target) => _attached.Add(owner, ability, target);

        /// <summary>How much of the damage dealt by a fighter comes back as Health now.</summary>
        public float HealPercentOf(FighterBody owner)
        {
            float percent = 0f;
            foreach (Attack area in _areas)
                if (area.Owner == owner && area.HasStruck) percent = Mathf.Max(percent, area.Ability.Lingering.HealPercent);
            return percent;
        }

        /// <summary>Takes away everything that is flying or lasting, without results.</summary>
        public void Clear()
        {
            for (int index = _projectiles.Count - 1; index >= 0; index--) Finish(_projectiles, index);
            for (int index = _areas.Count - 1; index >= 0; index--) Finish(_areas, index);
            for (int index = _thrown.Count - 1; index >= 0; index--) Finish(_thrown, index);
            for (int index = _waves.Count - 1; index >= 0; index--) Finish(_waves, index);
            _attached.Clear();
            _grabbed.Clear();
            _marks.Clear();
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

            for (int index = _waves.Count - 1; index >= 0; index--)
                if (AdvanceWave(_waves[index], deltaSeconds)) Finish(_waves, index);

            _attached.Tick(deltaSeconds);
            _marks.Tick(deltaSeconds);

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

        /// <summary>True when the next step of a projectile touches a bubble that destroys it.</summary>
        private bool IsDestroyed(Attack attack, Vector3 center, float radius, float step) =>
            FindBubble(attack, center, radius, step, area => area.Destroys) != null;

        /// <summary>The bubble of an enemy, of the given kind, on the next step of a projectile. Or null.</summary>
        private Attack FindBubble(Attack attack, Vector3 center, float radius, float step, Func<Attack, bool> isKind)
        {
            foreach (Attack area in _areas)
            {
                if (!isKind(area) || !IsEnemy(area.Owner, attack.Owner)) continue;
                Vector3 toBubble = area.Position + Vector3.up * BubbleHeight - center;
                float along = Mathf.Clamp(Vector3.Dot(toBubble, attack.Direction), 0f, step);
                if ((toBubble - attack.Direction * along).magnitude <= area.Ability.RadiusMeters + radius) return area;
            }
            return null;
        }

        /// <summary>Only the shots of the basic commands: special abilities and structures go through.</summary>
        private static bool CanBeReflected(AbilityData ability) =>
            ability.Delivery == AbilityDelivery.Projectile && ComboTracker.Follows(ability.Input);

        /// <summary>From now on it belongs to who sent it back. For who shot it, it is a miss.</summary>
        private void Reflect(Attack attack, FighterBody reflector)
        {
            attack.Owner.Fighter.ResolveAttack(attack.Release.ComboAttackId, false);
            attack.Owner = reflector;
            attack.Release = new AbilityRelease(attack.Ability, Fighter.NoComboAttack);
            attack.Direction = -attack.Direction;
            attack.MetersLeft = attack.Ability.RangeMeters;
            attack.HasHit = false;
            attack.AlreadyHit.Clear();
            Announce(attack, attack.Visual, EffectMoment.Launch, attack.Ability.RadiusMeters * 2f * Vector3.one, true);
        }

        /// <summary>Turns towards the nearest enemy around the one just hit. False when there is nobody, or no bounce is left.</summary>
        private bool TryBounce(Attack attack, FighterBody from)
        {
            if (attack.BouncesLeft <= 0) return false;
            FighterBody next = null;
            float nearest = attack.Ability.BounceMeters;
            foreach (FighterBody body in _bodies)
            {
                float distance = Vector3.Distance(body.Chest, from.Chest);
                if (body == from || !body.CanBeHitBy(attack.Owner) || distance > nearest || IsCovered(attack.Owner, from.Chest, body)) continue;
                nearest = distance;
                next = body;
            }
            if (next == null) return false;

            attack.BouncesLeft--;
            attack.AlreadyHit.Clear();
            attack.AlreadyHit.Add(from);
            attack.Direction = (next.Chest - attack.Position).normalized;
            attack.MetersLeft = attack.Ability.BounceMeters * 1.5f;
            return true;
        }

        /// <summary>True when the arena or an enemy structure is between a point and a fighter.</summary>
        private bool IsCovered(FighterBody owner, Vector3 from, FighterBody target)
        {
            Vector3 toTarget = target.Chest - from;
            return IsBlocked(owner, from, toTarget.normalized, toTarget.magnitude);
        }

        private bool IsBlocked(FighterBody owner, Vector3 from, Vector3 direction, float meters)
        {
            int count = Physics.RaycastNonAlloc(from, direction, _castResults, meters, Physics.AllLayers);
            for (int index = 0; index < count; index++)
            {
                Collider obstacle = _castResults[index].collider;
                if (BodyOf(obstacle) == null && !IsOwnBarrier(owner, obstacle)) return true;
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
                Status = StatusOf(owner),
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
            if (attack.HasHit) LeaveMark(attack, attack.Position);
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
                if (!body.CanBeHitBy(attack.Owner) || !shape.Touches(body)) continue;
                hitSomeone = true;
                Hit(attack, body, ability.Damage, push.normalized, false, ability.Target.StatusStacks);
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

            if (ability.HomingDegreesPerSecond > 0f) TurnToNearest(attack, deltaSeconds);

            Attack mirror = CanBeReflected(ability)
                ? FindBubble(attack, attack.Position, ability.RadiusMeters, step, area => area.Reflects) : null;
            if (mirror != null)
            {
                Reflect(attack, mirror.Owner);
                return false;
            }

            if (IsDestroyed(attack, attack.Position, ability.RadiusMeters, step))
            {
                ShowImpact(attack, ability.RadiusMeters * 4f * Vector3.one);
                return EndProjectile(attack);
            }

            bool isBlocked = TryFindObstacle(attack, step, out FighterBody target, out float distance, out bool isFloor);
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
            attack.MetersFlown += step;
            attack.Visual.transform.SetPositionAndRotation(attack.VisiblePosition, Quaternion.LookRotation(attack.Direction));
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

            if (isBlocked && target != null) LeaveMark(attack, target.Transform.position);
            else if (isBlocked && isFloor) LeaveMark(attack, attack.Position);

            if (isBlocked || ability.ExplosionRadiusMeters > 0f)
            {
                float size = Mathf.Max(ability.ExplosionRadiusMeters, ability.RadiusMeters * 2f) * 2f;
                ShowImpact(attack, size * Vector3.one);
            }
            if (isBlocked && target != null && TryBounce(attack, target)) return false;
            return EndProjectile(attack);
        }

        /// <summary>
        /// Returns true when the wave is over: at the end of the way, or when obstacles have stopped all of it.
        /// Each enemy is hit once, and carried once: forward, or back to the user by a wave that returns.
        /// </summary>
        private bool AdvanceWave(Attack attack, float deltaSeconds)
        {
            AbilityData ability = attack.Ability;
            WaveFront wave = attack.Wave;
            float left = ability.MetersPerSecond * deltaSeconds;
            bool isOver = false;
            while (left > 0f && !isOver)
            {
                float step = Mathf.Min(left, StructureStepMeters);
                left -= step;
                isOver = !wave.Advance(attack.IsReturning ? -step : step);
                foreach (FighterBody body in _bodies)
                    if (body.CanBeHitBy(attack.Owner) && wave.Touches(body)) HitWithWave(attack, body);
                if (!isOver || attack.IsReturning || !ability.Returns) continue;
                attack.IsReturning = true;
                isOver = false;
                attack.Visual.transform.rotation = Quaternion.LookRotation(-attack.Direction);
            }
            attack.Position = wave.Center;
            attack.Visual.transform.position = attack.Position;
            if (!isOver) return false;
            ShowImpact(attack, GroundShape.ScaleOf(ability, ability.RadiusMeters, 1f));
            return EndProjectile(attack);
        }

        private void HitWithWave(Attack attack, FighterBody target)
        {
            TargetEffect effect = attack.Ability.Target;
            float carry = attack.IsReturning == attack.Ability.Returns ? Mathf.Min(effect.PushMeters, attack.Wave.MetersToCarry(target, attack.IsReturning)) : 0f;
            bool isFirst = attack.AlreadyHit.Add(target);
            bool carries = carry > 0f && attack.AlreadyCarried.Add(target);
            if (!isFirst && !carries) return;
            attack.HasHit = true;
            _onHit(new AttackHit(
                attack.Owner, target, attack.Ability, isFirst ? attack.Ability.Damage : 0f, attack.Direction * (attack.IsReturning ? -1f : 1f), !isFirst,
                attack.Status, isFirst ? effect.StatusStacks : 0, carries ? HitMotion.Carry : HitMotion.None, attack.Position, carry));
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
            Hit(attack, target, attack.Ability.Damage, direction.normalized, false, attack.Ability.Target.StatusStacks, IsOnHead(attack, target));
        }

        /// <summary>
        /// The height at which the line of the shot enters the body. It is the point under the crosshair,
        /// so the size of the projectile does not count.
        /// </summary>
        private bool IsOnHead(Attack attack, FighterBody target)
        {
            Vector3 toTarget = target.Transform.position - attack.Position;
            var flat = new Vector2(attack.Direction.x, attack.Direction.z);
            float height = -toTarget.y;
            if (flat.sqrMagnitude > 0.0001f)
            {
                float toAxis = Vector2.Dot(new Vector2(toTarget.x, toTarget.z), flat) / flat.sqrMagnitude;
                height += attack.Direction.y * Mathf.Max(0f, toAxis - target.BodyRadius / flat.magnitude);
            }
            return height >= _hits.HeadHeightMeters;
        }

        private void Hit(Attack attack, FighterBody target, float damage, Vector3 direction, bool isTick, int statusStacks, bool isHeadShot = false)
        {
            // A status that stays on the ground is not given by the hit itself.
            if (attack.Status != null && attack.Status.IsOnGround) statusStacks = 0;
            HitMotion motion = MotionOf(attack, target, isTick);
            // Only what lifts leaves the status of who flies: not the pull before the explosion, not the slam.
            if (attack.Status != null && attack.Status.MarksAirborne && motion != HitMotion.Push) statusStacks = 0;
            if (motion == HitMotion.Slam)
            {
                damage = attack.Ability.Target.AirborneDamage;
                attack.HasSlammed = true;
            }
            _onHit(new AttackHit(
                attack.Owner, target, attack.Ability, damage, direction, isTick, attack.Status, statusStacks, motion, attack.Position,
                isHeadShot: isHeadShot));
        }

        private static HitMotion MotionOf(Attack attack, FighterBody target, bool isTick)
        {
            TargetEffect effect = attack.Ability.Target;
            LingeringArea lingering = attack.Ability.Lingering;
            if (isTick) return lingering.TicksMoveTargets && effect.Moves ? HitMotion.Push : HitMotion.None;
            if (lingering.PullMetersPerSecond > 0f && !attack.IsEnding) return HitMotion.Pull;
            if (effect.AirborneDamage > 0f && IsInAir(target, attack.Status)) return HitMotion.Slam;
            return effect.Moves ? HitMotion.Push : HitMotion.None;
        }

        /// <summary>Lifted, thrown, jumping or falling: for the master of the air it is all the same.</summary>
        private static bool IsInAir(FighterBody target, StatusEffectData status) => status != null && status.MarksAirborne && target.IsAirborne;

        private StatusEffectData StatusOf(FighterBody owner) => _characterOf(owner).StatusEffect;

        /// <summary>For characters whose status stays on the ground, where the hit lands.</summary>
        private void LeaveMark(Attack attack, Vector3 position)
        {
            int stacks = attack.Ability.Target.StatusStacks;
            StatusEffectData status = attack.Status;
            if (stacks > 0 && status != null && status.IsOnGround) _marks.Leave(attack.Owner, status, stacks, OnGround(position, position.y));
        }

        private void TurnToNearest(Attack attack, float deltaSeconds)
        {
            Vector3 toNearest = Vector3.zero;
            float nearest = float.PositiveInfinity;
            foreach (FighterBody body in _bodies)
            {
                Vector3 offset = body.Chest - attack.Position;
                if (!body.CanBeHitBy(attack.Owner) || offset.sqrMagnitude >= nearest) continue;
                nearest = offset.sqrMagnitude;
                toNearest = offset;
            }
            if (toNearest.sqrMagnitude < 0.0001f) return;
            float turn = attack.Ability.HomingDegreesPerSecond * Mathf.Deg2Rad * deltaSeconds;
            attack.Direction = Vector3.RotateTowards(attack.Direction, toNearest.normalized, turn, 0f).normalized;
        }

        private bool Explode(Attack attack)
        {
            bool hitSomeone = false;
            foreach (FighterBody body in _bodies)
            {
                if (!body.CanBeHitBy(attack.Owner)) continue;
                Vector3 offset = body.Chest - attack.Position;
                if (offset.magnitude > attack.Ability.ExplosionRadiusMeters + body.BodyRadius) continue;

                hitSomeone = true;
                Hit(attack, body, attack.Ability.Damage, Away(offset, attack.Direction), false, attack.Ability.Target.StatusStacks);
            }
            return hitSomeone;
        }

        /// <summary>The target is null when the obstacle is part of the arena or a barrier. The floor is only the one of the arena.</summary>
        private bool TryFindObstacle(Attack attack, float distance, out FighterBody target, out float nearest, out bool isFloor)
        {
            target = null;
            isFloor = false;
            nearest = float.PositiveInfinity;
            int count = Physics.SphereCastNonAlloc(
                attack.Position, attack.Ability.RadiusMeters, attack.Direction, _castResults, distance, Physics.AllLayers);

            for (int index = 0; index < count; index++)
            {
                RaycastHit hit = _castResults[index];
                FighterBody body = BodyOf(hit.collider);
                bool passesThrough = body != null
                    ? !body.CanBeHitBy(attack.Owner) || attack.AlreadyHit.Contains(body)
                    : attack.IsReturning || IsOwnBarrier(attack.Owner, hit.collider);
                if (passesThrough || hit.distance >= nearest) continue;

                nearest = hit.distance;
                target = body;
                isFloor = body == null && hit.normal.y >= MinFloorNormal && !IsBarrier(hit.collider);
            }
            return !float.IsPositiveInfinity(nearest);
        }

        /// <summary>Returns true when the area is finished.</summary>
        private bool AdvanceArea(Attack attack, float deltaSeconds)
        {
            AbilityData ability = attack.Ability;
            LingeringArea lingering = ability.Lingering;
            if (attack.Walls != null) return AdvanceWalls(attack, deltaSeconds);
            attack.SecondsLeft -= deltaSeconds;

            if (!attack.HasStruck)
            {
                if (ability.Delivery == AbilityDelivery.Dive)
                {
                    if (!attack.Owner.Fighter.IsAlive) return true;
                    if (!HasLanded(attack)) return false;
                    attack.SecondsLeft = 0f;
                    attack.Owner.EndDive();
                    // The dive goes down, but what it leaves lies flat on the ground.
                    Vector3 flat = Vector3.ProjectOnPlane(attack.Direction, Vector3.up);
                    attack.Direction = flat.sqrMagnitude > 0.0001f ? flat.normalized : attack.Owner.Transform.forward;
                }
                if (attack.SecondsLeft > 0f) return false;
                attack.HasStruck = true;
                // Without damage it only lasts, like a bubble.
                bool hitSomeone = ability.Damage > 0f && Strike(attack, ability.Damage, false);
                attack.Owner.Fighter.ResolveAttack(attack.Release.ComboAttackId, hitSomeone);
                LeaveMark(attack, attack.Position);
                ShowImpact(attack, GroundShape.ScaleOf(ability, ability.RadiusMeters, 1f));
                if (lingering.Seconds <= 0f) return true;

                attack.SecondsLeft += lingering.Seconds;
                attack.SecondsToTick = lingering.TickSeconds;
                BeginLingering(attack);
                return false;
            }

            if (lingering.PursuitMetersPerSecond > 0f) Pursue(attack, deltaSeconds);
            attack.SecondsToTick -= deltaSeconds;
            if (lingering.TickSeconds > 0f && attack.SecondsToTick <= 0f)
            {
                attack.SecondsToTick += lingering.TickSeconds;
                Strike(attack, lingering.TickDamage, true);
            }
            if (attack.SecondsLeft > 0f) return false;

            if (lingering.FinalDamage > 0f)
            {
                attack.IsEnding = true;
                Strike(attack, lingering.FinalDamage, false);
                ShowImpact(attack, GroundShape.ScaleOf(ability, ability.RadiusMeters, 1f));
            }
            return true;
        }

        /// <summary>Along the ground towards the nearest enemy, until something is in the way.</summary>
        private void Pursue(Attack attack, float deltaSeconds)
        {
            Vector3 toNearest = Vector3.zero;
            float nearest = float.PositiveInfinity;
            foreach (FighterBody body in _bodies)
            {
                Vector3 offset = body.Transform.position - attack.Position;
                if (!body.CanBeHitBy(attack.Owner) || offset.sqrMagnitude >= nearest) continue;
                nearest = offset.sqrMagnitude;
                toNearest = offset;
            }
            toNearest.y = 0f;
            float step = Mathf.Min(attack.Ability.Lingering.PursuitMetersPerSecond * deltaSeconds, toNearest.magnitude);
            if (step < 0.0001f) return;
            Vector3 direction = toNearest.normalized;
            if (IsBlocked(attack.Owner, attack.Position + Vector3.up * BubbleHeight, direction, step + PursuitClearance)) return;
            attack.Position = OnGround(attack.Position + direction * step, attack.Position.y);
            attack.Visual.transform.position = attack.Position;
        }

        /// <summary>
        /// Follows who dives and tells when the dive is over: on an enemy or on the ground. It looks only at
        /// where the bodies are, because the dive itself runs on the machine of the player.
        /// </summary>
        private bool HasLanded(Attack attack)
        {
            FighterBody owner = attack.Owner;
            attack.Visual.transform.position = owner.Chest;
            Vector3 feet = owner.Transform.position;
            foreach (FighterBody body in _bodies)
            {
                if (!body.CanBeHitBy(owner)) continue;
                float reach = attack.Ability.ContactMeters + body.BodyRadius;
                // The feet count too: they are what touches the head of an enemy.
                if (body.MetersFrom(owner.Chest) > reach && body.MetersFrom(feet) > reach) continue;
                attack.Position = OnGround(body.Transform.position, body.Transform.position.y);
                return true;
            }
            attack.Position = OnGround(feet, feet.y);
            return feet.y - attack.Position.y <= LandingMeters || attack.SecondsLeft <= 0f;
        }

        private void BeginWalls(Attack attack, AttackPlacement placement)
        {
            AbilityData ability = attack.Ability;
            attack.Walls = new ClosingWalls(attack.Owner, ability, _assets.EffectOf(ability), placement, _bodies, _effects, _parent);
            _areas.Add(attack);
            foreach (GameObject visual in attack.Walls.Visuals)
                // One sound for the two.
                Announce(attack, visual, EffectMoment.Launch, Vector3.one * ability.ClosingWalls.HeightMeters, visual == attack.Walls.Visuals[0]);
        }

        private bool AdvanceWalls(Attack attack, float deltaSeconds)
        {
            AbilityData ability = attack.Ability;
            bool haveMet = attack.Walls.Tick(deltaSeconds, (body, direction) =>
            {
                attack.HasHit = true;
                Hit(attack, body, ability.Damage, direction, false, ability.Target.StatusStacks);
            });
            if (!haveMet) return false;
            attack.Owner.Fighter.ResolveAttack(attack.Release.ComboAttackId, attack.HasHit);
            ShowImpact(attack, new Vector3(ability.ClosingWalls.ThicknessMeters * 2f, 1f, ability.LengthMeters));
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
            // What explodes at the end is not as low as what was on the ground.
            float height = attack.IsEnding ? Mathf.Max(ability.HeightMeters, GroundShape.CommonHeightMeters) : 0f;
            var shape = new GroundShape(ability, attack.Position, attack.Direction, ability.RadiusMeters, height);
            bool hitSomeone = false;
            foreach (FighterBody body in _bodies)
            {
                if (!body.CanBeHitBy(attack.Owner) || !shape.Touches(body)) continue;
                if (ability.Shape == AreaShape.Cone && IsCovered(attack.Owner, attack.Owner.Chest, body)) continue;

                hitSomeone = true;
                bool isFirst = attack.AlreadyHit.Add(body);
                int stacks = ability.Target.StatusStacks;
                if (isTick) stacks = ability.Lingering.LeavesStatusOnce && !isFirst ? 0 : Mathf.Min(1, stacks);
                Vector3 direction = Away(body.Transform.position - attack.Position, attack.Direction);
                Hit(attack, body, damage, direction, isTick, stacks);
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
            attack.Visual = Create(attack, prefab, attack.VisiblePosition, scale);
            Announce(attack, attack.Visual, EffectMoment.Launch, scale, isNew);
            if (attack.Ability.EffectPrefab != null) return;

            // The placeholder is the same for everybody, so it takes the color of the element.
            foreach (Renderer renderer in attack.Visual.GetComponentsInChildren<Renderer>())
                renderer.material.color = ColorOf(attack.Owner);
        }

        private void ShowImpact(Attack attack, Vector3 scale)
        {
            GameObject prefab = attack.HasSlammed ? attack.Ability.SlamPrefab : attack.Ability.ImpactPrefab;
            if (prefab == null) return;
            var impact = new Impact { Prefab = prefab, Visual = Create(attack, prefab, attack.Position, scale), SecondsLeft = ImpactSeconds };
            if (attack.Ability.Shape == AreaShape.Cone) StartFromHand(attack, impact.Visual.transform);
            _impacts.Add(impact);
            Announce(attack, impact.Visual, EffectMoment.Impact, scale, true);
        }

        /// <summary>A cone is seen to leave the hand and to end where it really ends. What it hits does not change.</summary>
        private static void StartFromHand(Attack attack, Transform visual)
        {
            Vector3 hand = PalmOffset(attack.Owner, attack.Position + Vector3.up * ConeMeters);
            Vector3 start = attack.Position + hand;
            start.y = attack.Position.y + Mathf.Clamp(hand.y, 0f, MaxConeRiseMeters);
            Vector3 along = attack.Position + attack.Direction * attack.Ability.RangeMeters - start;
            along.y = 0f;
            Vector3 scale = visual.localScale;
            scale.z *= along.magnitude / attack.Ability.RangeMeters;
            visual.SetPositionAndRotation(start, Quaternion.LookRotation(along));
            visual.localScale = scale;
        }

        private void Announce(Attack attack, GameObject visual, EffectMoment moment, Vector3 scale, bool isNew) =>
            _onShown(new EffectView(
                visual, attack.Owner, attack.Ability, moment, Mathf.Max(scale.x, scale.z), _characterOf(attack.Owner).Element.LightColor, isNew));

        private Color ColorOf(FighterBody owner) => _characterOf(owner).Element.Color;

        private GameObject Create(Attack attack, GameObject prefab, Vector3 position, Vector3 scale)
        {
            GameObject visual = _effects.Take(prefab, position, Quaternion.LookRotation(attack.Direction));
            visual.transform.localScale = scale;
            return visual;
        }

        private void Finish(List<Attack> attacks, int index)
        {
            Attack attack = attacks[index];
            attack.Barrier?.Remove();
            attack.Walls?.Remove();
            if (attack.Visual != null) _effects.Return(attack.Prefab, attack.Visual);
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
            Attack area = AreaOf(collider);
            return area != null && !IsEnemy(area.Owner, owner);
        }

        private bool IsBarrier(Collider collider) => AreaOf(collider) != null;

        /// <summary>The attack that raised this obstacle, or null.</summary>
        private Attack AreaOf(Collider collider)
        {
            foreach (Attack area in _areas)
                if ((area.Barrier != null && area.Barrier.Collider == collider) || (area.Walls != null && area.Walls.Contains(collider)))
                    return area;
            return null;
        }

        private static bool IsEnemy(FighterBody owner, FighterBody other) => owner.Fighter.Team != other.Fighter.Team;
    }
}
