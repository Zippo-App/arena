using System.Linq;

namespace Arena.Core
{
    /// <summary>The code players share to enter the same room.</summary>
    public static class RoomCode
    {
        public const int MinLength = 6;
        /// <summary>Unity Relay normally gives 6 characters, but it may give up to 12.</summary>
        public const int MaxLength = 12;

        /// <summary>Accepts what people type or paste: lowercase letters and surrounding spaces.</summary>
        public static string Normalize(string typed) => (typed ?? "").Trim().ToUpperInvariant();

        /// <summary>Any letter or digit is allowed, because online services use their own alphabet.</summary>
        public static bool IsWellFormed(string code) =>
            code.Length >= MinLength && code.Length <= MaxLength
            && code.All(character => char.IsLetterOrDigit(character) && character < 128);
    }
}
