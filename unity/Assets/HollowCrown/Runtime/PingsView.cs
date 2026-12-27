using System;
using HollowCrown.Client;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// What the team points out (<see cref="PingsHud"/>): over the place itself a sign with who and what under it, at the
    /// screen's edge on the way there while the camera does not show it; and the same sign on the minimap. "Come here" is a
    /// ring with an arrow down into it, a warning a triangle: told apart without the colour. It beats three times and
    /// fades at the end. Call <see cref="Apply"/> after the camera has moved. Nothing is allocated but a new ping's words.
    /// </summary>
    public sealed class PingsView
    {
        public const float Side = 52f, MapSide = 30f, WordsWidth = 260f, WordsHeight = 26f;
        /// <summary>How far from the screen's edges a sign stays: under the clock and over the panel.</summary>
        public const float EdgeSide = 70f, EdgeTop = 110f, EdgeBottom = 240f;
        public const float BeatSeconds = 0.45f, FadeSeconds = 0.6f;
        public const int Beats = 3;
        public static readonly Color32 HereColour = new Color32(237, 199, 92, 255), DangerColour = new Color32(255, 140, 60, 255);
        private static readonly Color32 Dark = new Color32(10, 9, 14, 235);

        /// <summary>One sign, drawn anew only when it is of another kind.</summary>
        public sealed class Sign : VisualElement
        {
            internal Sign(float side)
            {
                pickingMode = PickingMode.Ignore;
                usageHints = UsageHints.DynamicTransform;
                style.position = Position.Absolute;
                style.left = style.top = 0;
                style.width = style.height = side;
                style.display = DisplayStyle.None;
                generateVisualContent += Draw;
            }

            public PingKind Kind { get; private set; }

            internal void Be(PingKind kind)
            {
                if (Kind == kind) return;
                Kind = kind;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                float unit = contentRect.width / 52f;
                Painter2D painter = context.painter2D;
                painter.lineCap = LineCap.Round;
                painter.lineJoin = LineJoin.Round;
                for (int pass = 0; pass < 2; pass++) // the dark rim, then the colour
                {
                    painter.strokeColor = painter.fillColor = pass == 0 ? Dark : Kind == PingKind.Danger ? DangerColour : HereColour;
                    painter.lineWidth = (pass == 0 ? 9f : 4.5f) * unit;
                    if (Kind == PingKind.Danger)
                    {
                        Path(painter, unit, true, 26f, 5f, 48f, 45f, 4f, 45f);
                        if (pass == 0) painter.Fill();
                        painter.Stroke();
                        Path(painter, unit, false, 26f, 19f, 26f, 31f);
                        painter.Stroke();
                        Path(painter, unit, false, 26f, 38f, 26f, 38.5f);
                        painter.Stroke();
                        continue;
                    }
                    painter.BeginPath();
                    painter.Arc(new Vector2(26f, 26f) * unit, 21f * unit, 0f, 360f);
                    painter.Stroke();
                    Path(painter, unit, false, 26f, 10f, 26f, 34f);
                    painter.Stroke();
                    Path(painter, unit, false, 18f, 27f, 26f, 35f, 34f, 27f);
                    painter.Stroke();
                }
            }

            private static void Path(Painter2D painter, float unit, bool closed, params float[] at)
            {
                painter.BeginPath();
                painter.MoveTo(new Vector2(at[0], at[1]) * unit);
                for (int i = 2; i < at.Length; i += 2) painter.LineTo(new Vector2(at[i], at[i + 1]) * unit);
                if (closed) painter.ClosePath();
            }
        }

        private sealed class Mark
        {
            public readonly Sign Over = new Sign(Side), OnMap = new Sign(MapSide);
            public readonly Label Words = new Label { usageHints = UsageHints.DynamicTransform, pickingMode = PickingMode.Ignore };
            public UnitId Unit = UnitId.None;
            public string? Name;
            public PingKind Kind;
            public bool On, Seen;
        }

        private readonly MiniMapView _map;
        private readonly Mark[] _marks = new Mark[Net.Snapshot.MaxPings];

        /// <param name="screen">The HUD's screen (<see cref="OwnHudView.Screen"/>), with the bars on it already.</param>
        public PingsView(VisualElement screen, MiniMapView map)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            Layer = new VisualElement { name = "pings", pickingMode = PickingMode.Ignore };
            Layer.style.position = Position.Absolute;
            Layer.style.left = Layer.style.right = Layer.style.top = Layer.style.bottom = 0;
            screen.Insert(screen.IndexOf(screen.Q("bars")) + 1, Layer);
            for (int i = 0; i < _marks.Length; i++)
            {
                Mark mark = _marks[i] = new Mark();
                Dress(mark.Words);
                Layer.Add(mark.Over);
                Layer.Add(mark.Words);
                _map.Map.Add(mark.OnMap);
            }
        }

        public VisualElement Layer { get; }
        /// <summary>How many are shown.</summary>
        public int Count { get; private set; }
        public Sign Over(int index) => _marks[index].Over;
        public Sign OnMap(int index) => _marks[index].OnMap;
        public Label Words(int index) => _marks[index].Words;
        /// <summary>Whether the camera shows the place: then the sign is there, and else at the edge.</summary>
        public bool IsInSight(int index) => _marks[index].Seen;

        public void Apply(PingsHud pings, Camera camera)
        {
            if (pings == null) throw new ArgumentNullException(nameof(pings));
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            Rect whole = Layer.contentRect;
            Count = whole.width > 0f && whole.height > 0f ? pings.Count : 0; // not before the first layout
            Matrix4x4 toClip = camera.projectionMatrix * camera.worldToCameraMatrix;
            for (int i = 0; i < _marks.Length; i++)
            {
                if (i < Count) Show(_marks[i], in pings[i], toClip, whole);
                Turn(_marks[i], i < Count);
            }
        }

        private void Show(Mark mark, in PingMark ping, in Matrix4x4 toClip, Rect whole)
        {
            if (mark.Unit != ping.Unit || mark.Kind != ping.Kind || !ReferenceEquals(mark.Name, ping.Name))
            {
                (mark.Unit, mark.Kind, mark.Name) = (ping.Unit, ping.Kind, ping.Name);
                mark.Words.text = PingsHud.Words(in ping);
                mark.Words.style.color = (Color)(ping.Kind == PingKind.Danger ? DangerColour : HereColour);
                mark.Over.Be(ping.Kind);
                mark.OnMap.Be(ping.Kind);
            }
            Vector2 at = Place(ping.At, toClip, whole, out mark.Seen);
            float beat = ping.Seconds / BeatSeconds, size = beat < Beats ? 1f + 0.5f * (1f - beat % 1f) : 1f;
            float opacity = Mathf.Clamp01((PingsHud.Lasts - ping.Seconds) / FadeSeconds);
            Put(mark.Over, at, Side, size, opacity);
            Put(mark.OnMap, _map.At(ping.At), MapSide, size, opacity);
            mark.Words.style.translate = new Translate(at.x - WordsWidth * 0.5f, at.y + Side * 0.5f + 2f);
            mark.Words.style.opacity = opacity;
        }

        private static void Put(Sign sign, Vector2 middle, float side, float size, float opacity)
        {
            sign.style.translate = new Translate(middle.x - side * 0.5f, middle.y - side * 0.5f);
            sign.style.scale = new Scale(new Vector3(size, size, 1f));
            sign.style.opacity = opacity;
        }

        /// <summary>Where on the screen: the place itself, or where the way there from the middle leaves the free part of it.</summary>
        private static Vector2 Place(Sim.Core.Vec2 ground, in Matrix4x4 toClip, Rect whole, out bool seen)
        {
            Vector3 world = MapSpace.ToWorld(ground);
            Vector4 clip = toClip * new Vector4(world.x, world.y, world.z, 1f);
            var room = Rect.MinMaxRect(EdgeSide, EdgeTop, whole.width - EdgeSide, whole.height - EdgeBottom);
            Vector2 middle = room.center, at = new Vector2(clip.x * 0.5f * whole.width, -clip.y * 0.5f * whole.height); // as seen from the screen's middle
            seen = false;
            if (clip.w > 0f)
            {
                at = at / clip.w + new Vector2(whole.width, whole.height) * 0.5f;
                seen = room.Contains(at);
                if (seen) return at;
                at -= middle;
            }
            float over = Mathf.Max(Mathf.Abs(at.x) / (room.width * 0.5f), Mathf.Abs(at.y) / (room.height * 0.5f));
            return over > 0f ? middle + at / over : middle;
        }

        private static void Turn(Mark mark, bool on)
        {
            if (mark.On == on) return;
            mark.On = on;
            mark.Over.style.display = mark.OnMap.style.display = mark.Words.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void Dress(Label words)
        {
            words.style.position = Position.Absolute;
            words.style.left = words.style.top = 0;
            words.style.width = WordsWidth;
            words.style.height = WordsHeight;
            words.style.marginLeft = words.style.marginRight = words.style.marginTop = words.style.marginBottom = 0;
            words.style.paddingLeft = words.style.paddingRight = words.style.paddingTop = words.style.paddingBottom = 0;
            words.style.fontSize = 19;
            words.style.unityTextAlign = TextAnchor.MiddleCenter;
            words.style.unityFontStyleAndWeight = FontStyle.Bold;
            words.style.textShadow = new TextShadow { offset = new Vector2(1.5f, 2f), blurRadius = 2f, color = new Color(0.04f, 0.035f, 0.055f, 1f) };
            words.style.display = DisplayStyle.None;
        }
    }
}
