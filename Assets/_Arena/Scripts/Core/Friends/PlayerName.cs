using System.Linq;

namespace Arena.Core
{
    /// <summary>
    /// The player chooses the first part of the name. The online service adds # and a number,
    /// so two players can choose the same one.
    /// </summary>
    public static class PlayerName
    {
        public const int MinLength = 3;
        public const int MaxLength = 16;
        private const char Mark = '#';

        public static bool IsWellFormed(string name) =>
            name != null && name.Length >= MinLength && name.Length <= MaxLength
            && name.All(character => (char.IsLetterOrDigit(character) && character < 128) || character == '_' || character == '-');

        /// <summary>True for a name with its number, such as Zippo#12345.</summary>
        public static bool IsWhole(string name)
        {
            int mark = name.LastIndexOf(Mark);
            return mark > 0 && mark < name.Length - 1 && name.Skip(mark + 1).All(char.IsDigit);
        }

        /// <summary>The part to show during a match.</summary>
        public static string ShortOf(string wholeName) =>
            wholeName != null && IsWhole(wholeName) ? wholeName.Substring(0, wholeName.LastIndexOf(Mark)) : wholeName ?? "";
    }
}
