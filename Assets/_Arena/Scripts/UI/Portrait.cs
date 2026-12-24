using Arena.Data;
using UnityEngine.UIElements;

namespace Arena.UI
{
    public static class Portrait
    {
        /// <summary>The character's picture, or its initial on the element colour while the picture is missing.</summary>
        public static VisualElement Create(CharacterData character, string className)
        {
            var portrait = new VisualElement();
            portrait.AddToClassList("portrait");
            portrait.AddToClassList(className);
            if (character.Portrait != null)
            {
                portrait.style.backgroundImage = new StyleBackground(character.Portrait);
                return portrait;
            }

            portrait.style.backgroundColor = character.Element.Color;
            var initial = new Label(character.DisplayName.Substring(0, 1));
            initial.AddToClassList("portrait-initial");
            portrait.Add(initial);
            return portrait;
        }
    }
}
