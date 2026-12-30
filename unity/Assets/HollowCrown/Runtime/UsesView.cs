using HollowCrown.Client;
using HollowCrown.Sim.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// The row of what Regalia is for, over the shop's shelves (the owner's wish of 2026-12-30: categories, a piece in each
    /// it belongs to). A click on one leaves only its pieces bright; another on the same brings all back.
    /// </summary>
    public sealed class UsesView
    {
        private readonly Label[] _chips = new Label[RegaliaUses.Count];

        internal UsesView(VisualElement window)
        {
            Row.style.flexDirection = FlexDirection.Row;
            Row.style.marginTop = 2;
            Row.style.marginRight = 26;
            window.Add(Row);
            for (int i = 0; i < _chips.Length; i++)
            {
                Label chip = _chips[i] = OwnHudView.Box(new Label(ShopText.Use((RegaliaUse)(1 << i))), OwnHudView.Slot, OwnHudView.Trim);
                chip.style.flexGrow = 1;
                chip.style.fontSize = 12;
                chip.style.color = OwnHudView.Text;
                chip.style.unityTextAlign = TextAnchor.MiddleCenter;
                chip.style.marginLeft = chip.style.marginTop = chip.style.marginBottom = 0;
                chip.style.marginRight = i == _chips.Length - 1 ? 0 : 3;
                chip.style.paddingLeft = chip.style.paddingRight = 3;
                chip.style.paddingTop = chip.style.paddingBottom = 1;
                Row.Add(chip);
            }
        }

        public VisualElement Row { get; } = new VisualElement();
        public Label Chip(int index) => _chips[index];
        /// <summary>The one use shown alone, or None for all.</summary>
        public RegaliaUse Only { get; private set; }

        internal bool Shows(RegaliaDefinition piece) => Only == RegaliaUse.None || (RegaliaUses.Of(piece) & Only) != 0;

        /// <summary>Turns the use at this place on, or off again; false where there is none.</summary>
        internal bool Click(Vector2 place)
        {
            for (int i = 0; i < _chips.Length; i++)
            {
                if (!_chips[i].worldBound.Contains(place)) continue;
                var use = (RegaliaUse)(1 << i);
                Set(Only == use ? RegaliaUse.None : use);
                return true;
            }
            return false;
        }

        internal void Set(RegaliaUse only)
        {
            Only = only;
            for (int i = 0; i < _chips.Length; i++)
            {
                bool on = only == (RegaliaUse)(1 << i);
                _chips[i].style.backgroundColor = on ? OwnHudView.Text : OwnHudView.Slot;
                _chips[i].style.color = on ? ShopView.Ink : OwnHudView.Text;
            }
        }
    }
}
