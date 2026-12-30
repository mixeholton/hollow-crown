using HollowCrown.Client;
using HollowCrown.Sim.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// On the player's panel, beside the pieces held: the piece to buy next (<see cref="NextPiece"/>), a bar as long as what is
    /// paid and in the purse, and the gold still wanting. All of it lights up when the purse is enough: time to go home.
    /// Part of <see cref="OwnHudView"/>.
    /// </summary>
    public sealed class NextView
    {
        public const float Width = 54f;
        private static readonly Color CandleLight = new Color(1f, 0.71f, 0.33f), Quiet = new Color(0.68f, 0.65f, 0.60f), Paid = new Color(0.62f, 0.44f, 0.18f);

        private RegaliaDefinition? _shown;
        private int _parts = -1, _gold = -1;

        internal NextView(VisualElement parent)
        {
            Root.style.position = Position.Absolute;
            Root.style.right = 0;
            Root.style.top = 0;
            Root.style.width = Width;
            Root.style.display = DisplayStyle.None;
            parent.Add(Root);
            Label head = Line("next", 13);
            head.style.color = CandleLight;
            OwnHudView.Box(Icon, OwnHudView.Slot, CandleLight);
            Icon.style.width = Icon.style.height = Width;
            Root.Add(Icon);
            Bar = OwnHudView.Box(new VisualElement(), OwnHudView.Slot, OwnHudView.Trim);
            Bar.style.height = 10;
            Bar.style.marginTop = 4;
            Fill = OwnHudView.Fill(Bar, Paid);
            Root.Add(Bar);
            Left = Line("", 14);
            Left.style.unityFontStyleAndWeight = FontStyle.Bold;
        }

        public VisualElement Root { get; } = new VisualElement { name = "next" };
        public PictureElement Icon { get; } = new PictureElement();
        public VisualElement Bar { get; }
        public VisualElement Fill { get; }
        /// <summary>The gold still wanting; "ready" when none is.</summary>
        public Label Left { get; }

        internal void Apply(in NextPiece next)
        {
            if (ReferenceEquals(next.Definition, _shown) && next.InParts == _parts && next.InGold == _gold) return;
            if (!ReferenceEquals(next.Definition, _shown))
            {
                _shown = next.Definition;
                Root.style.display = _shown == null ? DisplayStyle.None : DisplayStyle.Flex;
                Icon.Picture = _shown == null ? null : Picture.Of(_shown.Id);
            }
            (_parts, _gold) = (next.InParts, next.InGold);
            OwnHudView.Scale(Fill, next.Share);
            Fill.style.backgroundColor = next.IsReady ? OwnHudView.Gold : Paid;
            Icon.style.backgroundColor = next.IsReady ? ShopView.NextUp : OwnHudView.Slot;
            Icon.style.opacity = next.IsReady ? 1f : 0.7f;
            Left.text = _shown == null ? "" : next.IsReady ? "ready" : "-" + OwnHudView.Number(next.Left);
            Left.style.color = next.IsReady ? OwnHudView.Gold : Quiet;
        }

        private Label Line(string text, int size)
        {
            var line = new Label(text);
            line.style.fontSize = size;
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            line.style.marginLeft = line.style.marginRight = line.style.marginTop = line.style.marginBottom = 0;
            line.style.paddingLeft = line.style.paddingRight = line.style.paddingTop = line.style.paddingBottom = 0;
            Root.Add(line);
            return line;
        }
    }
}
