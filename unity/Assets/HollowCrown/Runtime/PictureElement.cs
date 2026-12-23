using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// A <see cref="Client.Picture"/> of an ability or a piece of Regalia, drawn over the whole of this element in
    /// shapes: sharp at any size, no texture. Drawn anew only when it changes.
    /// </summary>
    public sealed class PictureElement : VisualElement
    {
        /// <summary>What is left free round the picture's square, in its own measure.</summary>
        private const float Margin = 6f;

        private Picture? _picture;

        public PictureElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public Picture? Picture
        {
            get => _picture;
            set
            {
                if (ReferenceEquals(value, _picture)) return;
                _picture = value;
                MarkDirtyRepaint();
            }
        }

        internal static Color Rgb(int colour, float alpha = 1f) =>
            new Color((colour >> 16 & 255) / 255f, (colour >> 8 & 255) / 255f, (colour & 255) / 255f, alpha);

        private void Draw(MeshGenerationContext context)
        {
            if (_picture == null) return;
            Rect room = contentRect;
            float side = Mathf.Min(room.width, room.height);
            if (!(side > 1f)) return;
            Painter2D painter = context.painter2D;
            painter.fillColor = Rgb(_picture.Ground);
            painter.BeginPath();
            painter.MoveTo(new Vector2(room.xMin, room.yMin));
            painter.LineTo(new Vector2(room.xMax, room.yMin));
            painter.LineTo(new Vector2(room.xMax, room.yMax));
            painter.LineTo(new Vector2(room.xMin, room.yMax));
            painter.ClosePath();
            painter.Fill();

            float scale = side / (Client.Picture.Size + 2f * Margin);
            Vector2 corner = room.center - new Vector2(side, side) * 0.5f + new Vector2(Margin, Margin) * scale;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;
            IReadOnlyList<PictureLayer> layers = _picture.Layers;
            for (int i = 0; i < layers.Count; i++)
            {
                Trace(painter, layers[i].Steps, corner, scale);
                Color colour = Rgb(_picture.Tint(layers[i].Tone));
                if (layers[i].Width > 0f)
                {
                    painter.strokeColor = colour;
                    painter.lineWidth = layers[i].Width * scale;
                    painter.Stroke();
                }
                else
                {
                    painter.fillColor = colour;
                    painter.Fill(FillRule.NonZero);
                }
            }
        }

        private static void Trace(Painter2D painter, IReadOnlyList<PictureStep> steps, Vector2 corner, float scale)
        {
            painter.BeginPath();
            Vec2 start = default, end = default;
            for (int i = 0; i < steps.Count; i++)
            {
                PictureStep s = steps[i];
                switch (s.Op)
                {
                    case 'M':
                        painter.MoveTo(At(s.A));
                        start = end = s.A;
                        break;
                    case 'L':
                        painter.LineTo(At(s.A));
                        end = s.A;
                        break;
                    case 'Q':
                        painter.QuadraticCurveTo(At(s.A), At(s.B));
                        end = s.B;
                        break;
                    case 'C':
                        painter.BezierCurveTo(At(s.A), At(s.B), At(s.D));
                        end = s.D;
                        break;
                    case 'Z':
                        // An outline that starts with a curve and is left open for ClosePath gets a spike to the element's corner.
                        if (end != start) painter.LineTo(At(start));
                        painter.ClosePath();
                        break;
                    case 'O':
                        painter.MoveTo(At(s.A) + new Vector2(s.Radius * scale, 0f));
                        painter.Arc(At(s.A), s.Radius * scale, 0f, 360f);
                        painter.ClosePath();
                        break;
                }
            }

            Vector2 At(Vec2 p) => corner + new Vector2(p.X, p.Y) * scale;
        }
    }
}
