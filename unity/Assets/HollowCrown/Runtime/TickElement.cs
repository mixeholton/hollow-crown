using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>A drawn tick: this is held already. Quiet on purpose; what is next is what is to be seen.</summary>
    public sealed class TickElement : VisualElement
    {
        public static readonly Color Ink = new Color(0.82f, 0.79f, 0.72f);

        public TickElement(float size)
        {
            style.position = Position.Absolute;
            style.width = style.height = size;
            style.display = DisplayStyle.None;
            generateVisualContent += Draw;
        }

        public bool Shown
        {
            get => style.display.value == DisplayStyle.Flex;
            set => style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void Draw(MeshGenerationContext context)
        {
            Rect r = context.visualElement.contentRect;
            Painter2D painter = context.painter2D;
            painter.lineWidth = r.width * 0.17f;
            painter.strokeColor = Ink;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            painter.MoveTo(new Vector2(r.width * 0.14f, r.height * 0.54f));
            painter.LineTo(new Vector2(r.width * 0.40f, r.height * 0.80f));
            painter.LineTo(new Vector2(r.width * 0.86f, r.height * 0.22f));
            painter.Stroke();
        }
    }
}
