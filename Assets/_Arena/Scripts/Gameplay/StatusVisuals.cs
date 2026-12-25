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
        private readonly IReadOnlyList<FighterBody> _bodies;
        private readonly IReadOnlyList<StatusEffectData> _statuses;
        private readonly EffectPool _effects;
        private readonly Dictionary<(FighterBody, StatusEffectData), GameObject> _shown =
            new Dictionary<(FighterBody, StatusEffectData), GameObject>();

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
            bool isActive = body.Fighter.IsAlive && Has(body.Fighter.Statuses, status.Id);
            bool isShown = _shown.TryGetValue((body, status), out GameObject visual);

            if (isActive && !isShown)
                _shown.Add((body, status), visual = _effects.Take(status.VfxPrefab, body.Transform.position, Quaternion.identity));
            else if (!isActive && isShown)
            {
                _effects.Return(status.VfxPrefab, visual);
                _shown.Remove((body, status));
            }
            if (isActive) visual.transform.position = body.Transform.position;
        }

        private static bool Has(IReadOnlyList<StatusStacks> active, string statusId)
        {
            foreach (StatusStacks status in active)
                if (status.StatusId == statusId) return true;
            return false;
        }
    }
}
