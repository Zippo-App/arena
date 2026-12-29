using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// What some projectiles leave on who they hit: a stream that ties them to the attacker, or a bubble around them.
    /// It ends early only when one of the two is out of the match.
    /// </summary>
    public sealed class AttachedEffects
    {
        private const float BubbleMeters = 2.4f;
        private const float EndSeconds = 1.5f;
        /// <summary>Against the errors of adding many short frames.</summary>
        private const float Tolerance = 0.001f;

        private sealed class Attached
        {
            public FighterBody Owner;
            public FighterBody Target;
            public AbilityData Ability;
            public float Seconds;
            public int TicksDone;
            public GameObject Visual;

            public AttachedEffect Data => Ability.Attached;
        }

        private readonly EffectPool _effects;
        private readonly Action<AttackHit> _onHit;
        private readonly Action<EffectView> _onShown;
        private readonly Func<FighterBody, StatusEffectData> _statusOf;
        private readonly Func<FighterBody, Color> _colorOf;
        private readonly List<Attached> _attached = new List<Attached>();
        private readonly List<(GameObject prefab, GameObject visual, float secondsLeft)> _ends = new List<(GameObject, GameObject, float)>();

        public AttachedEffects(
            EffectPool effects, Action<AttackHit> onHit, Action<EffectView> onShown,
            Func<FighterBody, StatusEffectData> statusOf, Func<FighterBody, Color> colorOf)
        {
            _effects = effects;
            _onHit = onHit;
            _onShown = onShown;
            _statusOf = statusOf;
            _colorOf = colorOf;
        }

        public void Add(FighterBody owner, AbilityData ability, FighterBody target)
        {
            var added = new Attached { Owner = owner, Target = target, Ability = ability };
            added.Visual = _effects.Take(added.Data.Prefab, target.Chest, Quaternion.identity);
            _attached.Add(added);
            Place(added);
            Announce(added, added.Visual, EffectMoment.Launch);
        }

        public void Tick(float deltaSeconds)
        {
            for (int index = _attached.Count - 1; index >= 0; index--)
            {
                Attached item = _attached[index];
                if (Advance(item, deltaSeconds)) Remove(index);
            }

            for (int index = _ends.Count - 1; index >= 0; index--)
            {
                (GameObject prefab, GameObject visual, float secondsLeft) = _ends[index];
                if (secondsLeft > deltaSeconds)
                {
                    _ends[index] = (prefab, visual, secondsLeft - deltaSeconds);
                    continue;
                }
                _effects.Return(prefab, visual);
                _ends.RemoveAt(index);
            }
        }

        public void Clear()
        {
            for (int index = _attached.Count - 1; index >= 0; index--) Remove(index);
            foreach ((GameObject prefab, GameObject visual, float _) in _ends) _effects.Return(prefab, visual);
            _ends.Clear();
        }

        /// <summary>Returns true when it is over.</summary>
        private bool Advance(Attached item, float deltaSeconds)
        {
            if (!item.Owner.Fighter.IsAlive || !item.Target.Fighter.IsAlive) return true;
            AttachedEffect data = item.Data;
            item.Seconds += deltaSeconds;
            Place(item);

            float elapsed = Mathf.Min(item.Seconds, data.Seconds) + Tolerance;
            while (data.TickSeconds > 0f && (item.TicksDone + 1) * data.TickSeconds <= elapsed)
            {
                item.TicksDone++;
                Hit(item, data.TickDamage);
            }
            if (item.Seconds + Tolerance < data.Seconds) return false;

            if (data.FinalDamage > 0f) Hit(item, data.FinalDamage);
            if (data.EndPrefab != null)
            {
                GameObject visual = _effects.Take(data.EndPrefab, item.Target.Chest, Quaternion.identity);
                visual.transform.localScale = BubbleMeters * Vector3.one;
                _ends.Add((data.EndPrefab, visual, EndSeconds));
                Announce(item, visual, EffectMoment.Impact);
            }
            return true;
        }

        private void Hit(Attached item, float damage)
        {
            Vector3 direction = item.Target.Transform.position - item.Owner.Transform.position;
            direction.y = 0f;
            _onHit(new AttackHit(
                item.Owner, item.Target, item.Ability, damage, direction.normalized, true, _statusOf(item.Owner), 0, HitMotion.None, item.Target.Chest));
        }

        private static void Place(Attached item)
        {
            Transform visual = item.Visual.transform;
            if (!item.Data.LinksToUser)
            {
                visual.position = item.Target.Chest;
                visual.localScale = BubbleMeters * Vector3.one;
                return;
            }
            Vector3 from = item.Owner.VisibleMuzzle;
            Vector3 toTarget = item.Target.Chest - from;
            float meters = Mathf.Max(0.1f, toTarget.magnitude);
            visual.SetPositionAndRotation(from, Quaternion.LookRotation(toTarget / meters));
            visual.localScale = new Vector3(1f, 1f, meters);
        }

        private void Remove(int index)
        {
            Attached item = _attached[index];
            _effects.Return(item.Data.Prefab, item.Visual);
            _attached.RemoveAt(index);
        }

        private void Announce(Attached item, GameObject visual, EffectMoment moment) =>
            _onShown(new EffectView(visual, item.Owner, item.Ability, moment, BubbleMeters, _colorOf(item.Owner), true));
    }
}
