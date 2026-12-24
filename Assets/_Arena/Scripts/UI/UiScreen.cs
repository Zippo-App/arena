using System;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>A full-screen layout loaded from UXML.</summary>
    public abstract class UiScreen
    {
        protected UiScreen(VisualTreeAsset layout, VisualElement parent)
        {
            Root = layout.Instantiate();
            Root.AddToClassList("screen");
            // The container covers the screen but only its controls should catch the pointer.
            Root.pickingMode = PickingMode.Ignore;
            parent.Add(Root);
            SetVisible(false);
        }

        protected VisualElement Root { get; }

        public void SetVisible(bool visible)
        {
            Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            // The style sheet turns this change into a short fade.
            Root.style.opacity = 0f;
            if (visible) Root.schedule.Execute(() => Root.style.opacity = 1f);
        }

        protected T Get<T>(string elementName) where T : VisualElement =>
            Root.Q<T>(elementName) ?? throw new InvalidOperationException($"Elemento '{elementName}' mancante nel layout {GetType().Name}");

        protected static VisualElement CreateElement(string className, VisualElement parent)
        {
            var element = new VisualElement();
            element.AddToClassList(className);
            parent.Add(element);
            return element;
        }

        protected static Label CreateLabel(string className, VisualElement parent, string text = "")
        {
            var label = new Label(text);
            label.AddToClassList(className);
            parent.Add(label);
            return label;
        }
    }
}
