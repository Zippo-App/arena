using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>Shows on each fighter the status effects it carries. Marks on the ground are drawn by <see cref="GroundMarks"/>.</summary>
    public sealed class StatusVisuals
    {
        private readonly struct Shown
        {
            public Shown(GameObject visual)
            {
                Visual = visual;
                Stacks = visual.GetComponent<StackedEffect>();
            }

            public GameObject Visual { get; }
            /// <summary>Null when the effect has no stacks to count.</summary>
            public StackedEffect Stacks { get; }
        }

        private readonly IReadOnlyList<FighterBody> _bodies;
        private readonly IReadOnlyList<StatusEffectData> _statuses;
        private readonly EffectPool _effects;
        private readonly Dictionary<(FighterBody, StatusEffectData), Shown> _shown =
            new Dictionary<(FighterBody, StatusEffectData), Shown>();

        public StatusVisuals(IReadOnlyList<FighterBody> bodies, IReadOnlyList<StatusEffectData> statuses, EffectPool effects)
        {
            _bodies = bodies;
            _statuses = statuses.Where(status => status.VfxPrefab != null && !status.IsOnGround).ToList();
            _effects = effects;
        }

        public void Tick()
        {
            foreach (FighterBody body in _bodies)
                foreach (StatusEffectData status in _statuses)
                    Refresh(body, status);
        }

        private void Refresh(FighterBody body, StatusEffectData status)
        {
            int stacks = body.Fighter.IsAlive ? StacksOf(body.Fighter.Statuses, status.Id) : 0;
            bool isActive = stacks > 0;
            bool isShown = _shown.TryGetValue((body, status), out Shown shown);

            if (isActive && !isShown)
                _shown.Add((body, status), shown = new Shown(_effects.Take(status.VfxPrefab, body.Transform.position, Quaternion.identity)));
            else if (!isActive && isShown)
            {
                _effects.Return(status.VfxPrefab, shown.Visual);
                _shown.Remove((body, status));
            }
            if (!isActive) return;
            shown.Visual.transform.position = body.Transform.position;
            if (shown.Stacks != null) shown.Stacks.Show(stacks);
        }

        private static int StacksOf(IReadOnlyList<StatusStacks> active, string statusId)
        {
            foreach (StatusStacks status in active)
                if (status.StatusId == statusId) return status.Stacks;
            return 0;
        }
    }
}
