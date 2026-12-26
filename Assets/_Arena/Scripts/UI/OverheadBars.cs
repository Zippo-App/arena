using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>The Fatigue of each enemy, over the head: it says when Burnout is near.</summary>
    public sealed class OverheadBars
    {
        /// <summary>Up to this distance the bar keeps its whole size.</summary>
        private const float NearMeters = 9f;
        private const float MinSize = 0.5f;
        private const float FadePerSecond = 9f;

        private sealed class Bar
        {
            public IFighterView Fighter;
            public VisualElement Root;
            public VisualElement Fill;
            public float Opacity;
        }

        private readonly VisualElement _parent;
        private readonly Camera _camera;
        private readonly List<Bar> _bars = new List<Bar>();
        private IFighterPlaces _places;

        public OverheadBars(VisualElement parent, Camera camera)
        {
            _parent = parent;
            _camera = camera;
        }

        public void Begin(IEnumerable<IFighterView> enemies, IFighterPlaces places)
        {
            _places = places;
            _parent.Clear();
            _bars.Clear();
            _bars.AddRange(enemies.Select(Create));
        }

        public void Refresh(float deltaSeconds)
        {
            foreach (Bar bar in _bars)
            {
                bool isSeen = _places.TryGetOverhead(bar.Fighter, out WorldPoint point);
                var position = new Vector3(point.X, point.Y, point.Z);
                bool isInFront = isSeen && _camera.WorldToViewportPoint(position).z > 0f;
                // It leaves softly behind a corner, and never stays where there is nobody.
                bar.Opacity = Mathf.MoveTowards(bar.Opacity, isInFront ? 1f : 0f, FadePerSecond * deltaSeconds);
                bar.Root.style.opacity = bar.Opacity;
                bar.Root.visible = bar.Opacity > 0f;
                if (!isInFront || bar.Root.panel == null) continue;

                Vector2 place = RuntimePanelUtils.CameraTransformWorldToPanel(bar.Root.panel, position, _camera);
                bar.Root.style.left = place.x;
                bar.Root.style.top = place.y;
                float size = Mathf.Clamp(NearMeters / Vector3.Distance(position, _camera.transform.position), MinSize, 1f);
                bar.Root.style.scale = new Scale(new Vector3(size, size, 1f));
                bar.Root.EnableInClassList("burnout", bar.Fighter.IsInBurnout);
                MatchScreen.SetFillFromCenter(bar.Fill, bar.Fighter.Fatigue / bar.Fighter.MaxFatigue);
            }
        }

        private Bar Create(IFighterView fighter)
        {
            var root = new VisualElement { pickingMode = PickingMode.Ignore, visible = false };
            root.AddToClassList("overhead");
            _parent.Add(root);
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("fatigue-fill");
            root.Add(fill);
            return new Bar { Fighter = fighter, Root = root, Fill = fill };
        }
    }
}
