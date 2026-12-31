using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// A bar to search by, the same wherever there is one: a drawn glass, and what is typed or what one may type. Its edge
    /// is bright while the next letter typed goes into it.
    /// </summary>
    public sealed class SearchBar
    {
        private readonly VisualElement _glass = new VisualElement();
        private readonly string _hint;
        private string? _text;
        private bool _hears, _over;

        internal SearchBar(float width, float height, int size, string hint)
        {
            _hint = hint;
            Root = PageParts.Sized(OwnHudView.Box(new VisualElement { name = "search" }, OwnHudView.Slot, OwnHudView.Trim), width, height);
            Root.style.flexShrink = 0;
            Root.style.paddingLeft = Root.style.paddingRight = 9;
            Root.style.flexDirection = FlexDirection.Row;
            Root.style.alignItems = Align.Center;
            PageParts.Sized(_glass, height * 0.55f, height * 0.55f);
            _glass.style.flexShrink = 0;
            _glass.style.marginRight = 8;
            _glass.generateVisualContent += Draw;
            Root.Add(_glass);
            Text = PageParts.Line(hint, size, PageParts.Quiet);
            Root.Add(Text);
        }

        public VisualElement Root { get; }
        public Label Text { get; }

        internal void Apply(string text, bool hears, bool over)
        {
            if (text == _text && hears == _hears && over == _over) return;
            (_text, _hears, _over) = (text, hears, over);
            bool typed = text.Length > 0;
            Text.text = typed ? hears ? text + "_" : text : _hint;
            Text.style.color = typed ? OwnHudView.Gold : hears ? OwnHudView.Text : PageParts.Quiet;
            OwnHudView.Border(Root, hears || typed ? OwnHudView.Gold : over ? PageParts.Glow : OwnHudView.Trim);
            _glass.MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            float size = context.visualElement.contentRect.width;
            Painter2D painter = context.painter2D;
            painter.lineWidth = size * 0.14f;
            painter.strokeColor = _hears || _text?.Length > 0 ? OwnHudView.Gold : OwnHudView.Text;
            painter.lineCap = LineCap.Round;
            painter.BeginPath();
            painter.Arc(new Vector2(size * 0.42f, size * 0.42f), size * 0.32f, 0f, 360f);
            painter.ClosePath();
            painter.Stroke();
            painter.BeginPath();
            painter.MoveTo(new Vector2(size * 0.66f, size * 0.66f));
            painter.LineTo(new Vector2(size * 0.94f, size * 0.94f));
            painter.Stroke();
        }
    }
}
