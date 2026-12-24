using System;
using System.Linq;

namespace Arena.Core
{
    /// <summary>The code players share to enter the same room.</summary>
    public static class RoomCode
    {
        public const int Length = 6;

        /// <summary>Without 0, O, 1 and I, which are easy to confuse.</summary>
        private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        public static string Create(Random random) =>
            new string(Enumerable.Range(0, Length).Select(_ => Alphabet[random.Next(Alphabet.Length)]).ToArray());

        /// <summary>Accepts what people type or paste: lowercase letters and surrounding spaces.</summary>
        public static string Normalize(string typed) => (typed ?? "").Trim().ToUpperInvariant();

        /// <summary>Any letter or digit is allowed, because online services use their own alphabet.</summary>
        public static bool IsWellFormed(string code) =>
            code.Length == Length && code.All(character => char.IsLetterOrDigit(character) && character < 128);
    }
}
