using HollowCrown.Client;
using HollowCrown.Sim.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>Beside the gold: the draught the player is under, and how long it still works. Without one, nothing.</summary>
    public sealed class DraughtView
    {
        private RegaliaDefinition? _shown;
        private int _seconds = -1;

        internal DraughtView(VisualElement parent)
        {
            Icon.style.position = Left.style.position = Position.Absolute;
            Icon.style.bottom = Left.style.bottom = 0;
            Icon.style.right = 8;
            Icon.style.width = Icon.style.height = 26;
            Icon.style.display = DisplayStyle.None;
            Left.style.right = 36;
            Left.style.fontSize = 16;
            parent.Add(Icon);
            parent.Add(Left);
        }

        public PictureElement Icon { get; } = new PictureElement();
        public Label Left { get; } = new Label();

        internal void Apply(OwnHud hud)
        {
            if (!ReferenceEquals(hud.Draught, _shown))
            {
                _shown = hud.Draught;
                Icon.Picture = _shown == null ? null : Picture.Of(_shown.Id);
                Icon.style.display = _shown == null ? DisplayStyle.None : DisplayStyle.Flex;
            }
            int seconds = _shown == null ? -1 : Mathf.CeilToInt(hud.DraughtSeconds);
            if (seconds != _seconds) Left.text = (_seconds = seconds) < 0 ? "" : HudText.Clock(seconds);
        }
    }
}
