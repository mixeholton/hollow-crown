using HollowCrown.Client;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// Beside the player's own bar, where the eye is in a fight: the picture of what was taken in hand by the first of two keys,
    /// in a gold frame with a + for what is still to come. Gone with the second key.
    /// </summary>
    public sealed class HeldBadge
    {
        public const float Side = 54f, Gap = 6f;

        private int _begun = -1;

        internal HeldBadge(VisualElement layer)
        {
            Root = OwnHudView.Box(new PictureElement { name = "held", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform }, OwnHudView.Back, OwnHudView.Gold);
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.top = 0;
            Root.style.width = Root.style.height = Side;
            Root.style.borderLeftWidth = Root.style.borderRightWidth = Root.style.borderTopWidth = Root.style.borderBottomWidth = 4;
            Root.style.display = DisplayStyle.None;
            More = new Label("+") { pickingMode = PickingMode.Ignore };
            More.style.position = Position.Absolute;
            More.style.right = -15;
            More.style.bottom = -17;
            More.style.fontSize = 34;
            More.style.color = OwnHudView.Gold;
            More.style.unityFontStyleAndWeight = FontStyle.Bold;
            OwnHudView.Shadowed(More);
            Root.Add(More);
            layer.Add(Root);
        }

        public PictureElement Root { get; }
        public Label More { get; }
        public bool Shown => _begun >= 0;

        /// <param name="bar">The player's own bar on the layer; null while it is not drawn.</param>
        internal void Apply(OwnHud? hud, Rect? bar)
        {
            int begun = hud != null && bar != null && hud.Claimant is { HasPairs: true } && hud.Ability(Mathf.Max(0, hud.Begun)).Definition != null ? hud.Begun : -1;
            if (begun != _begun)
            {
                Root.style.display = begun < 0 ? DisplayStyle.None : DisplayStyle.Flex;
                if (begun >= 0) Root.Picture = Picture.Of(hud!.Ability(begun).Definition!.Id);
                _begun = begun;
            }
            if (begun < 0) return;
            Rect at = bar!.Value;
            Root.style.translate = new Translate(Mathf.Round(at.x - Side - Gap), Mathf.Round(at.center.y - Side / 2f));
        }
    }
}
