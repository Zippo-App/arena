using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>One contact between an ability and a fighter, before the rules are applied.</summary>
    public readonly struct AttackHit
    {
        public AttackHit(FighterBody attacker, FighterBody target, AbilityData ability, float damage, Vector3 direction, bool isTick, int statusStacks)
        {
            Attacker = attacker;
            Target = target;
            Ability = ability;
            Damage = damage;
            Direction = direction;
            IsTick = isTick;
            StatusStacks = statusStacks;
        }

        public FighterBody Attacker { get; }
        public FighterBody Target { get; }
        public AbilityData Ability { get; }
        public float Damage { get; }
        /// <summary>Horizontal, away from the hit.</summary>
        public Vector3 Direction { get; }
        /// <summary>From something that stays on the ground: it does not move the target.</summary>
        public bool IsTick { get; }
        /// <summary>Left on the target by this hit.</summary>
        public int StatusStacks { get; }
    }
}
