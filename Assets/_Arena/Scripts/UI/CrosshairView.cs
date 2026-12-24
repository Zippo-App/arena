using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>
    /// Draws the crosshair chosen in the settings. Each option is a USS class,
    /// crosshair--id, so a new shape needs an entry in SET_Default and its style.
    /// </summary>
    public sealed class CrosshairView : VisualElement
    {
        private string _styleClass;

        public CrosshairView()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("crosshair");
            AddPart("crosshair-horizontal");
            AddPart("crosshair-vertical");
            AddPart("crosshair-center");
        }

        public void Show(string optionId)
        {
            if (_styleClass != null) RemoveFromClassList(_styleClass);
            _styleClass = "crosshair--" + optionId;
            AddToClassList(_styleClass);
        }

        private void AddPart(string className)
        {
            var part = new VisualElement { pickingMode = PickingMode.Ignore };
            part.AddToClassList(className);
            Add(part);
        }
    }
}
