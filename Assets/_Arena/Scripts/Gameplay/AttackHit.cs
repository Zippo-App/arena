using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>What a hit does to the body of the target.</summary>
    public enum HitMotion
    {
        None,
        /// <summary>Pushed and lifted, as told by <see cref="TargetEffect"/>.</summary>
        Push,
        /// <summary>It was already lifted: thrown down.</summary>
        Slam,
        /// <summary>Drawn to the center of the area as long as it lasts.</summary>
        Pull,
        /// <summary>Taken along by a wave, for <see cref="AttackHit.CarryMeters"/>.</summary>
        Carry
    }

    /// <summary>One contact between an ability and a fighter, before the rules are applied.</summary>
    public readonly struct AttackHit
    {
        public AttackHit(
            FighterBody attacker, FighterBody target, AbilityData ability, float damage, Vector3 direction, bool isTick,
            StatusEffectData status, int statusStacks, HitMotion motion, Vector3 center, float carryMeters = 0f, bool isHeadShot = false)
        {
            Attacker = attacker;
            Target = target;
            Ability = ability;
            Damage = damage;
            Direction = direction;
            IsTick = isTick;
            Status = status;
            StatusStacks = statusStacks;
            Motion = motion;
            Center = center;
            CarryMeters = carryMeters;
            IsHeadShot = isHeadShot;
        }

        public FighterBody Attacker { get; }
        public FighterBody Target { get; }
        public AbilityData Ability { get; }
        public float Damage { get; }
        /// <summary>Horizontal, away from the hit.</summary>
        public Vector3 Direction { get; }
        /// <summary>From something that stays on the ground.</summary>
        public bool IsTick { get; }
        /// <summary>Of who made the attack, also when somebody else sent it back. It can be null.</summary>
        public StatusEffectData Status { get; }
        /// <summary>Left on the target by this hit.</summary>
        public int StatusStacks { get; }
        public HitMotion Motion { get; }
        /// <summary>Of the attack, at the moment of the hit.</summary>
        public Vector3 Center { get; }
        public float CarryMeters { get; }
        /// <summary>Only for a projectile. The damage above does not include the bonus yet.</summary>
        public bool IsHeadShot { get; }
    }
}
