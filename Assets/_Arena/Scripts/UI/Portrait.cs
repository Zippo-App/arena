using Arena.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    public static class Portrait
    {
        /// <summary>The whole figure, for the large frames.</summary>
        public static VisualElement Create(CharacterData character, string className) =>
            Create(character, character.Portrait, className);

        /// <summary>Only the face, for the small frames.</summary>
        public static VisualElement CreateCloseUp(CharacterData character, string className) =>
            Create(character, character.CloseUp, className);

        /// <summary>The picture, or the character's initial on the element colour while the picture is missing.</summary>
        private static VisualElement Create(CharacterData character, Sprite picture, string className)
        {
            var portrait = new VisualElement();
            portrait.AddToClassList("portrait");
            portrait.AddToClassList(className);
            if (picture != null)
            {
                portrait.style.backgroundImage = new StyleBackground(picture);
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
