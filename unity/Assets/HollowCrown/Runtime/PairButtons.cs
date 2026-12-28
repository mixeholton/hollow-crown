using HollowCrown.Client;
using HollowCrown.Sim.Units;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// Under the abilities of a Claimant who makes more of two keys in turn: what each two make, with both keys on it, so
    /// that its wait and its rank are seen before either is pressed. There for nobody else.
    /// </summary>
    internal static class PairButtons
    {
        public const float Size = 46f;

        /// <summary>Puts them under <paramref name="parent"/> and into their slots of <paramref name="buttons"/>.</summary>
        public static VisualElement Add(VisualElement parent, AbilityButton[] buttons, InputActionMap keys)
        {
            var row = new VisualElement { name = "pairs", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.FlexStart; // each under one of the three keys it is made with
            row.style.marginBottom = 14;
            row.style.display = DisplayStyle.None;
            for (int slot = AbilitySlots.FirstPair; slot < AbilitySlots.Count; slot++)
            {
                AbilityButton button = buttons[slot] = new AbilityButton(Keys(keys, slot), Size);
                button.Key.style.fontSize = 11;
                button.Cost.style.fontSize = 10;
                button.Cost.style.paddingLeft = button.Cost.style.paddingRight = 2;
                button.Root.style.marginTop = 0;
                button.Root.style.marginLeft = button.Root.style.marginRight = 15;
                row.Add(button.Root);
            }
            parent.Add(row);
            return row;
        }

        /// <summary>The two keys of what two make: "Q W"; of a basic ability of whoever has such, the same twice: "Q Q".</summary>
        public static string Keys(InputActionMap keys, int slot)
        {
            (int one, int other) = AbilitySlots.IsPair(slot) ? AbilitySlots.PartsOf(slot) : (slot, slot);
            return Name(keys, one) + " " + Name(keys, other);
        }

        private static string Name(InputActionMap keys, int slot) => KeyPress.NameOf(keys.FindAction(ControlBindings.Ability(slot), true));
    }
}
