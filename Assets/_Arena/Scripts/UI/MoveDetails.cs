using Arena.Core;
using Arena.Data;

namespace Arena.UI
{
    /// <summary>Explains the cost of a move from the rules in use, so the text always matches the balance.</summary>
    public static class MoveDetails
    {
        public static string CostOf(CombatInput input, FatigueRuleset fatigue) => Cost(fatigue.GetBaseCost(input));

        /// <summary>For E at the end of a valid combo.</summary>
        public static string CancelCost(FatigueRuleset fatigue) => Cost(fatigue.SignatureCancelCost);

        /// <summary>What to add to the description of a move, or nothing.</summary>
        public static string RulesOf(CombatInput input, FatigueRuleset fatigue)
        {
            switch (input)
            {
                case CombatInput.Dodge:
                    return $" Se la ripeti entro {fatigue.DodgeRepeatWindowSeconds:0.#} s costa {fatigue.GetBaseCost(input) * fatigue.DodgeRepeatCostMultiplier:0} Fatica.";
                case CombatInput.Ultimate:
                    return " Si carica nel tempo e con i danni inflitti.";
                default:
                    return "";
            }
        }

        public static string RulesOf(ComboRuleset combos, FatigueRuleset fatigue) =>
            $" Servono {combos.HitsRequired} colpi a segno, che recuperano {fatigue.ComboCompletionRecovery:0} Fatica: poi premi E entro {combos.SignatureCancelWindowSeconds:0.#} s.";

        private static string Cost(float cost) => cost > 0f ? $"Fatica +{cost:0}" : "Zero Fatica";
    }
}
