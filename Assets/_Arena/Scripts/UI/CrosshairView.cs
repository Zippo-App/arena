using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>
    /// Draws the crosshair chosen in the settings. Each option is a USS class, crosshair--id for
    /// shapes and crosshair-color--id for colours, so a new one needs an entry in SET_Default and its style.
    /// </summary>
    public sealed class CrosshairView : VisualElement
    {
        private string _shapeClass;
        private string _colorClass;

        public CrosshairView()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("crosshair");
            AddPart("crosshair-horizontal");
            AddPart("crosshair-vertical");
            AddPart("crosshair-center");
        }

        public void Show(string shapeId, string colorId)
        {
            ReplaceClass(ref _shapeClass, "crosshair--" + shapeId);
            ReplaceClass(ref _colorClass, "crosshair-color--" + colorId);
        }

        private void ReplaceClass(ref string current, string next)
        {
            if (current != null) RemoveFromClassList(current);
            current = next;
            AddToClassList(next);
        }

        private void AddPart(string className)
        {
            var part = new VisualElement { pickingMode = PickingMode.Ignore };
            part.AddToClassList(className);
            Add(part);
        }
    }
}
