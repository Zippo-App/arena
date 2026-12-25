using System;

namespace Arena.Updates
{
    /// <summary>Three numbers, as in 0.9.1. A "v" in front is accepted, because releases have it.</summary>
    public readonly struct GameVersion : IComparable<GameVersion>
    {
        private readonly Version _numbers;

        private GameVersion(Version numbers) => _numbers = numbers;

        public static bool TryParse(string text, out GameVersion version)
        {
            bool isValid = Version.TryParse((text ?? "").Trim().TrimStart('v', 'V'), out Version numbers) && numbers.Build >= 0 && numbers.Revision < 0;
            version = new GameVersion(isValid ? numbers : new Version(0, 0, 0));
            return isValid;
        }

        public int CompareTo(GameVersion other) => _numbers.CompareTo(other._numbers);

        public override string ToString() => _numbers.ToString();
    }
}
