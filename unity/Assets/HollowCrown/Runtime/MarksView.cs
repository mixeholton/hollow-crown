using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// What has been left on a unit (<see cref="MarksScene"/>), over its bar: the ability's picture, and under it a pip for
    /// each that is counted or a line as long as what is left or filled. A white rim says that it is about to matter.
    /// The badges are used again from frame to frame; one is painted anew only when what it says has changed.
    /// </summary>
    public sealed class MarksView
    {
        public const float Side = 22f, Foot = 5f, Gap = 3f, Rim = 2f;
        /// <summary>No more over one head; the rest are left out.</summary>
        public const int MostOverOne = 5;
        private static readonly Color Ground = new Color32(10, 9, 14, 225), Dim = new Color32(70, 66, 76, 255), RimColour = new Color32(250, 250, 255, 255);

        /// <summary>One badge.</summary>
        public sealed class Badge : VisualElement
        {
            /// <summary>A line is drawn in so many steps: it need not be painted anew for less.</summary>
            private const int Steps = 40;
            private readonly PictureElement _picture = new PictureElement();
            private Color _colour;

            internal Badge()
            {
                pickingMode = PickingMode.Ignore;
                usageHints = UsageHints.DynamicTransform;
                style.position = Position.Absolute;
                style.left = style.top = 0;
                style.width = Side;
                style.height = Side + Foot;
                style.display = DisplayStyle.None;
                _picture.style.position = Position.Absolute;
                _picture.style.left = _picture.style.top = 1;
                _picture.style.width = _picture.style.height = Side - 2;
                Add(_picture);
                generateVisualContent += Draw;
            }

            public UnitId Unit { get; internal set; }
            public MarkKind Kind { get; private set; }
            public bool Ripe { get; private set; }
            public int Lit { get; private set; }
            public int Pips { get; private set; }
            /// <summary>In <see cref="Steps"/>; −1 without a line.</summary>
            public int Line { get; private set; } = -1;
            public bool HasPicture => _picture.Picture != null;

            internal void Say(in SceneMark m)
            {
                Unit = m.Unit;
                int line = m.Share < 0f ? -1 : Mathf.CeilToInt(m.Share * Steps);
                if (HasPicture && Kind == m.Kind && Ripe == m.Ripe && Lit == m.Lit && Pips == m.Pips && Line == line) return;
                (Kind, Ripe, Lit, Pips, Line) = (m.Kind, m.Ripe, m.Lit, m.Pips, line);
                _picture.Picture = Picture.Of(m.Picture);
                _colour = Color.Lerp(PictureElement.Rgb(m.Colour), Color.white, 0.35f); // it has to be read over anything
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                Painter2D painter = context.painter2D;
                if (Ripe) Box(painter, new Rect(-Rim, -Rim, Side + 2f * Rim, Side + Foot + 2f * Rim), RimColour);
                Box(painter, new Rect(0f, 0f, Side, Side + Foot), Ground);
                float width = Side - 2f, top = Side, height = Foot - 1f;
                if (Line >= 0) Box(painter, new Rect(1f, top, width * Line / Steps, height), _colour);
                for (int i = 0; i < Pips; i++)
                {
                    float left = Mathf.Round(1f + width * i / Pips), right = Mathf.Round(1f + width * (i + 1) / Pips);
                    Box(painter, new Rect(left, top, Mathf.Max(1f, right - left - 1f), height), i < Lit ? _colour : Dim);
                }
            }

            private static void Box(Painter2D painter, Rect r, Color colour)
            {
                if (!(r.width > 0f)) return;
                painter.fillColor = colour;
                painter.BeginPath();
                painter.MoveTo(new Vector2(r.xMin, r.yMin));
                painter.LineTo(new Vector2(r.xMax, r.yMin));
                painter.LineTo(new Vector2(r.xMax, r.yMax));
                painter.LineTo(new Vector2(r.xMin, r.yMax));
                painter.ClosePath();
                painter.Fill();
            }
        }

        private readonly List<Badge> _badges = new List<Badge>();

        /// <param name="bars">Whose bars they stand over: placed in the same layer.</param>
        public MarksView(UnitBarsView bars)
        {
            Bars = bars ?? throw new ArgumentNullException(nameof(bars));
        }

        public UnitBarsView Bars { get; }
        public int Count { get; private set; }
        public Badge At(int index) => _badges[index];

        /// <summary>After <see cref="UnitBarsView.Apply"/>, for the same frame: a unit without a bar on screen shows none.</summary>
        public void Apply(MarksScene marks)
        {
            if (marks == null) throw new ArgumentNullException(nameof(marks));
            int shown = Count;
            Count = 0;
            for (int i = 0; i < marks.Count; i++)
            {
                ref readonly SceneMark m = ref marks[i];
                if (!FrameOf(m.Unit, out Rect frame, out float top)) continue;
                int before = 0, all = 0;
                for (int j = 0; j < marks.Count; j++)
                {
                    if (marks[j].Unit != m.Unit) continue;
                    if (j < i) before++;
                    all++;
                }
                if (before >= MostOverOne) continue;
                if (Count == _badges.Count)
                {
                    var made = new Badge();
                    _badges.Add(made);
                    Bars.Layer.Add(made);
                }
                Badge badge = _badges[Count++];
                badge.Say(in m);
                float row = Mathf.Min(all, MostOverOne) * (Side + Gap) - Gap;
                badge.style.translate = new Translate(Mathf.Round(frame.center.x - row * 0.5f) + before * (Side + Gap), Mathf.Round(top - Side - Foot - 2f * Rim));
            }
            for (int i = shown; i < Count; i++) _badges[i].style.display = DisplayStyle.Flex;
            for (int i = Count; i < shown; i++) _badges[i].style.display = DisplayStyle.None;
        }

        private bool FrameOf(UnitId unit, out Rect frame, out float top)
        {
            for (int i = 0; i < Bars.Count; i++)
                if (Bars.UnitAt(i) == unit)
                {
                    (frame, top) = (Bars.FrameAt(i), Bars.TopAt(i));
                    return true;
                }
            (frame, top) = (default, 0f);
            return false;
        }
    }
}
