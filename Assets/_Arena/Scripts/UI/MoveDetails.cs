using System.Linq;
using Arena.Core;
using Arena.Data;

namespace Arena.UI
{
    /// <summary>Explains a move from the rules in use, so the text always matches the balance.</summary>
    public static class MoveDetails
    {
        public static string Of(CombatInput input, FatigueRuleset fatigue)
        {
            if (input == CombatInput.Ultimate) return "Si carica nel tempo e con i danni inflitti.";

            float cost = fatigue.GetBaseCost(input);
            string text = cost > 0 ? $"Fatica +{cost:0}." : "Non costa Fatica.";
            if (input == CombatInput.Dodge)
                text += $" Il costo si moltiplica per {fatigue.DodgeRepeatCostMultiplier:0.#} se la ripeti entro {fatigue.DodgeRepeatWindowSeconds:0.#} secondi.";
            return text;
        }

        public static string Of(ComboDefinition combo, AbilityData cancel, ComboRuleset combos, FatigueRuleset fatigue)
        {
            string text = $"Valida solo con {combos.HitsRequired} colpi a segno su {combo.Inputs.Count}. Recupera {fatigue.ComboCompletionRecovery:0} Fatica, poi {fatigue.ConsecutiveHitRecovery:0} per ogni altro colpo consecutivo.";
            if (combo.Inputs.Last() == CombatInput.Heavy)
                text += $" Se il finale va a vuoto: Fatica +{fatigue.HeavyFinisherWhiffPenalty:0} oltre al costo del colpo.";
            text += $"\nPoi premi E entro {combos.SignatureCancelWindowSeconds:0.#} s per usare {cancel.DisplayName}.";
            return text;
        }
    }
}
