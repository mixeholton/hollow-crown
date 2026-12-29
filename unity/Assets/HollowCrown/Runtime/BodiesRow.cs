using HollowCrown.Client;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// For a Claimant with several bodies: their names, those the clicks are for now lit, and the two keys that change it. There
    /// for nobody else.
    /// </summary>
    public sealed class BodiesRow
    {
        private static readonly Color Unlit = new Color(0.93f, 0.91f, 0.86f, 0.55f);

        private readonly Label[] _names = new Label[Unit.MaxBodies];
        private ClaimantDefinition? _who;
        private int _led = -1, _there = -1;

        internal BodiesRow(VisualElement parent, InputActionMap keys)
        {
            Root = new VisualElement { name = "bodies", pickingMode = PickingMode.Ignore };
            Root.style.flexDirection = FlexDirection.Row;
            Root.style.justifyContent = Justify.Center;
            Root.style.alignItems = Align.Center;
            Root.style.marginBottom = 8;
            Root.style.display = DisplayStyle.None;
            for (int b = 0; b < _names.Length; b++)
            {
                Label name = _names[b] = OwnHudView.Box(new Label { pickingMode = PickingMode.Ignore }, OwnHudView.Back, OwnHudView.Trim);
                name.style.fontSize = 16;
                name.style.marginLeft = name.style.marginRight = 4;
                name.style.paddingLeft = name.style.paddingRight = 12;
                name.style.paddingTop = name.style.paddingBottom = 2;
                Root.Add(name);
            }
            Keys = new Label($"{Name(keys, ControlBindings.LeadOther)}: the other   {Name(keys, ControlBindings.LeadAll)}: all") { pickingMode = PickingMode.Ignore };
            Keys.style.fontSize = 14;
            Keys.style.color = OwnHudView.Text;
            Keys.style.marginLeft = 10;
            Root.Add(Keys);
            parent.Add(Root);
        }

        public VisualElement Root { get; }
        public Label Keys { get; }
        /// <summary>The name of this body.</summary>
        public Label Body(int body) => _names[body];
        /// <summary>Whether it is lit: the clicks are for it.</summary>
        public bool IsLit(int body) => _led == 0 || _led == body + 1;

        internal void Apply(OwnHud hud)
        {
            if (!ReferenceEquals(hud.Claimant, _who))
            {
                _who = hud.Claimant;
                Bodies? bodies = _who?.Bodies;
                _there = -1;
                if (bodies == null) Root.style.display = DisplayStyle.None;
                for (int b = 0; bodies != null && b <= bodies.Others.Length; b++) _names[b].text = b == 0 ? bodies.First : bodies.Others[b - 1].Name;
            }
            if (_who?.Bodies != null) Show(hud, _who.Bodies);
            if (_who?.Bodies == null || hud.Led == _led) return;
            _led = hud.Led;
            for (int b = 0; b < _names.Length; b++)
            {
                _names[b].style.color = IsLit(b) ? OwnHudView.Gold : Unlit;
                OwnHudView.Border(_names[b], IsLit(b) ? OwnHudView.Gold : OwnHudView.Trim);
            }
        }

        /// <summary>Those that are there: likenesses come and go, and without one there is nothing to choose.</summary>
        private void Show(OwnHud hud, Bodies bodies)
        {
            int there = 0;
            for (int b = 0; b <= bodies.Others.Length; b++) if (bodies.Likeness == null || hud.IsThere(b)) there |= 1 << b;
            if (there == _there) return;
            _there = there;
            Root.style.display = there > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            for (int b = 0; b < _names.Length; b++) _names[b].style.display = (there & 1 << b) != 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static string Name(InputActionMap keys, string action) => KeyPress.NameOf(keys.FindAction(action, true));
    }
}
