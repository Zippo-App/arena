using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Arena.UI
{
    /// <summary>The six commands of the local fighter: icon, key, and whether they can be used now.</summary>
    public sealed class AbilityBar
    {
        private const float PressedSeconds = 0.16f;
        /// <summary>The part of the slot that is inside its frame.</summary>
        private const float FullChargePercent = 87f;

        /// <summary>From the left hand to the most important on the right.</summary>
        private static readonly CombatInput[] Order =
        {
            CombatInput.Light, CombatInput.Heavy, CombatInput.Dodge, CombatInput.Signature, CombatInput.Utility, CombatInput.Ultimate
        };

        private sealed class Slot
        {
            public CombatInput Input;
            public VisualElement Root;
            public VisualElement Icon;
            public VisualElement Charge;
            public Label Name;
            /// <summary>How much of the Ultimate is ready.</summary>
            public NumberLabel Percent;
            public AbilityData Shown;
            public float PressedSecondsLeft;
        }

        private readonly GameCatalog _catalog;
        private readonly List<Slot> _slots;
        private CharacterData _character;
        private bool _structureIsAimed;

        public AbilityBar(VisualElement parent, GameCatalog catalog)
        {
            _catalog = catalog;
            _slots = Order.Select(input => Create(input, parent)).ToList();
        }

        public void Follow(IFighterView fighter)
        {
            _catalog.TryGetCharacter(fighter.CharacterId, out _character);
            _structureIsAimed = false;
        }

        /// <summary>The heavy attack is about to throw a structure instead.</summary>
        public void OnStructureAimed(bool isAimed) => _structureIsAimed = isAimed;

        /// <summary>The slot of an ability answers when its gesture begins.</summary>
        public void OnGesture(string abilityId)
        {
            AbilityData ability = _character.AllAbilities.FirstOrDefault(candidate => candidate.Id == abilityId);
            if (ability != null) _slots.Find(slot => slot.Input == ability.Input).PressedSecondsLeft = PressedSeconds;
        }

        public void Refresh(IFighterView fighter, float deltaSeconds)
        {
            foreach (Slot slot in _slots)
            {
                bool isCancel = slot.Input == CombatInput.Signature && fighter.CancellableComboId != null;
                bool isUltimate = slot.Input == CombatInput.Ultimate;
                bool isCharged = !isUltimate || fighter.UltimatePercent >= 100f;
                bool isBlocked = fighter.IsInBurnout && !_catalog.Fatigue.InputsAllowedInBurnout.Contains(slot.Input);

                bool isThrow = slot.Input == CombatInput.Heavy && _structureIsAimed && _character.StructureThrow != null;

                Show(slot, isCancel ? _character.GetSignatureCancel(fighter.CancellableComboId)
                    : isThrow ? _character.StructureThrow
                    : _character.GetAbility(slot.Input));
                slot.PressedSecondsLeft -= deltaSeconds;
                slot.Root.EnableInClassList("ability-pressed", slot.PressedSecondsLeft > 0f);
                slot.Root.EnableInClassList("ability-ready", !isBlocked && (isCancel || isThrow || (isUltimate && isCharged)));
                slot.Root.EnableInClassList("ability-blocked", isBlocked || !isCharged);
                slot.Name.text = isCancel || isThrow ? slot.Shown.DisplayName : "";
                if (slot.Input == CombatInput.Dodge) SetCharge(slot, fighter.DodgeSurchargeLeft);
                if (!isUltimate) continue;
                SetCharge(slot, fighter.UltimatePercent / 100f);
                if (isCharged) slot.Percent.Show("");
                else slot.Percent.Show(Mathf.FloorToInt(fighter.UltimatePercent));
            }
        }

        private static void SetCharge(Slot slot, float amount) =>
            slot.Charge.style.height = Length.Percent(Mathf.Clamp01(amount) * FullChargePercent);

        private static void Show(Slot slot, AbilityData ability)
        {
            if (slot.Shown == ability) return;
            slot.Shown = ability;
            slot.Icon.style.backgroundImage = ability.Icon != null ? new StyleBackground(ability.Icon) : new StyleBackground(StyleKeyword.None);
        }

        private static Slot Create(CombatInput input, VisualElement parent)
        {
            VisualElement root = Add(new VisualElement(), "ability", parent);
            var slot = new Slot
            {
                Input = input,
                Root = root,
                Charge = Add(new VisualElement(), "ability-charge", root),
                Icon = Add(new VisualElement(), "ability-icon", root),
                Percent = new NumberLabel(Add(new Label(), "ability-percent", root), "", "%"),
                Name = Add(new Label(), "ability-name", root)
            };
            if (input == CombatInput.Dodge) slot.Charge.AddToClassList("ability-charge-dodge");
            Add(new Label(InputNames.Of(input)), "ability-key", root);
            return slot;
        }

        private static T Add<T>(T element, string className, VisualElement parent) where T : VisualElement
        {
            element.AddToClassList(className);
            element.pickingMode = PickingMode.Ignore;
            parent.Add(element);
            return element;
        }
    }
}
