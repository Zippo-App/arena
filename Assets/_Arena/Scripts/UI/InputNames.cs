using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;

namespace Arena.UI
{
    public static class InputNames
    {
        public static string Of(CombatInput input)
        {
            switch (input)
            {
                case CombatInput.Dodge: return "Shift";
                case CombatInput.Light: return "MS";
                case CombatInput.Heavy: return "MD";
                case CombatInput.Signature: return "E";
                case CombatInput.Utility: return "F";
                case CombatInput.Ultimate: return "Q";
                default: throw new ArgumentOutOfRangeException(nameof(input), input, null);
            }
        }

        public static string Of(IEnumerable<CombatInput> sequence) => string.Join("-", sequence.Select(Of));
    }
}
