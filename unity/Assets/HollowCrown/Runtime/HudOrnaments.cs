using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// The HUD's own frames (docs/THEME.md §1: everything is hollow): plates with cut corners and a double line, broken
    /// at the top round a small open ring, as the crown is.
    /// </summary>
    public static class HudOrnaments
    {
        private const float Cut = 12f, Inner = 6f, Ring = 7f;

        /// <summary>
        /// Gives a window its plate. Its place and room stay as they were: the line lies where its border would. Not for
        /// a label, whose letters would lie under it.
        /// </summary>
        /// <param name="open">Without a foot: it stands on the screen's lower edge.</param>
        internal static T Plate<T>(T element, Color line, bool open = false) where T : VisualElement
        {
            OwnHudView.Border(element, Color.clear);
            element.style.borderLeftWidth = element.style.borderRightWidth = element.style.borderTopWidth = element.style.borderBottomWidth = 2;
            element.generateVisualContent += context => DrawPlate(context, element, line, open);
            return element;
        }

        private static void DrawPlate(MeshGenerationContext context, VisualElement element, Color line, bool open)
        {
            float width = element.layout.width, height = element.layout.height + (open ? Cut : 0f);
            if (!(width > 4f * Cut) || !(height > 2f * Cut)) return;
            Painter2D painter = context.painter2D;
            painter.lineJoin = LineJoin.Miter;
            painter.lineCap = LineCap.Butt;
            painter.fillColor = OwnHudView.Back;
            Outline(painter, 0f, width, height, 0f);
            painter.Fill();
            // Stone catches the light along its upper edge.
            painter.fillColor = new Color(1f, 0.95f, 0.85f, 0.05f);
            painter.BeginPath();
            painter.MoveTo(new Vector2(Cut, 0f));
            painter.LineTo(new Vector2(width - Cut, 0f));
            painter.LineTo(new Vector2(width, Cut));
            painter.LineTo(new Vector2(width, Cut * 2f));
            painter.LineTo(new Vector2(0f, Cut * 2f));
            painter.LineTo(new Vector2(0f, Cut));
            painter.ClosePath();
            painter.Fill();

            bool ring = width > 300f;
            painter.strokeColor = line;
            painter.lineWidth = 2f;
            Outline(painter, 1f, width, height, ring ? Ring * 2f : 0f);
            painter.Stroke();
            painter.strokeColor = new Color(line.r, line.g, line.b, 0.4f);
            painter.lineWidth = 1f;
            Outline(painter, Inner, width, height, ring ? Ring * 3f : 0f);
            painter.Stroke();
            if (!ring) return;
            painter.strokeColor = OwnHudView.Gold;
            painter.lineWidth = 2.5f;
            painter.BeginPath();
            painter.Arc(new Vector2(width / 2f, Ring * 0.5f), Ring, -60f, 240f); // open at the top
            painter.Stroke();
        }

        /// <summary>A rectangle with cut corners, this far inside; with a gap in the middle of its upper side, not closed.</summary>
        private static void Outline(Painter2D painter, float inside, float width, float height, float gap)
        {
            float l = inside, t = inside, r = width - inside, b = height - inside, c = Cut - inside * 0.4f, middle = width / 2f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(middle + gap, t));
            painter.LineTo(new Vector2(r - c, t));
            painter.LineTo(new Vector2(r, t + c));
            painter.LineTo(new Vector2(r, b - c));
            painter.LineTo(new Vector2(r - c, b));
            painter.LineTo(new Vector2(l + c, b));
            painter.LineTo(new Vector2(l, b - c));
            painter.LineTo(new Vector2(l, t + c));
            painter.LineTo(new Vector2(l + c, t));
            painter.LineTo(new Vector2(middle - gap, t));
            if (gap <= 0f) painter.ClosePath();
        }
    }

    /// <summary>The way to the next level: a ring open at its foot that fills with gold, clockwise.</summary>
    public sealed class RingElement : VisualElement
    {
        private const float From = 120f, Whole = 300f, Thick = 7f;
        private float _share;

        public RingElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public float Share
        {
            get => _share;
            set
            {
                if (value == _share) return;
                _share = value;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect room = contentRect;
            float radius = Mathf.Min(room.width, room.height) / 2f - Thick / 2f - 1f;
            if (!(radius > Thick)) return;
            Painter2D painter = context.painter2D;
            painter.fillColor = OwnHudView.Slot;
            painter.BeginPath();
            painter.Arc(room.center, radius, 0f, 360f);
            painter.Fill();
            painter.lineCap = LineCap.Butt;
            painter.lineWidth = Thick;
            Stroke(painter, room.center, radius, 1f, OwnHudView.Trim);
            painter.lineWidth = Thick - 2f;
            Stroke(painter, room.center, radius, 1f, OwnHudView.NoRank);
            if (_share > 0f) Stroke(painter, room.center, radius, Mathf.Min(1f, _share), OwnHudView.Gold);
        }

        private static void Stroke(Painter2D painter, Vector2 centre, float radius, float share, Color colour)
        {
            painter.strokeColor = colour;
            painter.BeginPath();
            painter.Arc(centre, radius, From, From + Whole * share);
            painter.Stroke();
        }
    }
}
