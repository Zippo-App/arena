using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>A number that is refreshed at every frame: its text is written again only when the number changes.</summary>
    public sealed class NumberLabel
    {
        private readonly Label _label;
        private readonly string _before;
        private readonly string _after;
        /// <summary>Null while the label shows something else.</summary>
        private int? _shown;

        public NumberLabel(Label label, string before = "", string after = "")
        {
            _label = label;
            _before = before;
            _after = after;
        }

        public void Show(int number)
        {
            if (_shown == number) return;
            _shown = number;
            _label.text = $"{_before}{number}{_after}";
        }

        public void Show(string text)
        {
            _shown = null;
            _label.text = text;
        }
    }
}
