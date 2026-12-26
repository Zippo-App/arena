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

        /// <summary>For a character that nobody knows yet.</summary>
        public static VisualElement CreateUnknown(string className)
        {
            VisualElement portrait = CreateFrame(className);
            portrait.AddToClassList("portrait-unknown");
            AddLetter(portrait, "?");
            return portrait;
        }

        /// <summary>The picture, or the character's initial on the element colour while the picture is missing.</summary>
        private static VisualElement Create(CharacterData character, Sprite picture, string className)
        {
            VisualElement portrait = CreateFrame(className);
            if (picture != null)
            {
                portrait.style.backgroundImage = new StyleBackground(picture);
                return portrait;
            }

            portrait.style.backgroundColor = character.Element.Color;
            AddLetter(portrait, character.DisplayName.Substring(0, 1));
            return portrait;
        }

        private static VisualElement CreateFrame(string className)
        {
            var portrait = new VisualElement();
            portrait.AddToClassList("portrait");
            portrait.AddToClassList(className);
            return portrait;
        }

        private static void AddLetter(VisualElement portrait, string letter)
        {
            var label = new Label(letter);
            label.AddToClassList("portrait-initial");
            portrait.Add(label);
        }
    }
}
