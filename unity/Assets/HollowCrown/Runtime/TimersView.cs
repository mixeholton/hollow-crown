using System;
using System.Globalization;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// When what comes back comes back (<see cref="ReturnsClock"/>), by its place: the time on the minimap, and on a small
    /// plate over the empty ground itself while the camera shows it. A camp that is there is a small mark on the minimap, one of
    /// the enemy's half that nobody knows about an open one. In the last seconds the time lights up. Great ones are candlelight, the
    /// Crown gold, a knight its side's colour. Call <see cref="Apply"/> after the camera has moved. A frame allocates nothing.
    /// </summary>
    public sealed class TimersView
    {
        public const float MarkSide = 12f, MapWidth = 40f, MapHeight = 18f, PlateWidth = 62f, PlateHeight = 28f;
        public const int MapFont = 13, GreatFont = 15;
        /// <summary>The Crown's place is the middle of the middle lane: its time stands there only for the last two minutes (the strip under the clock has it always).</summary>
        public const int CrownFrom = 120;
        private const int Never = -1;
        private static readonly Color Resting = new Color(0.93f, 0.92f, 0.95f, 0.92f), Dark = new Color(0.03f, 0.03f, 0.05f, 1f);

        /// <summary>A camp on the minimap: filled while it is there, open while nobody knows.</summary>
        public sealed class CampMark : VisualElement
        {
            internal CampMark()
            {
                pickingMode = PickingMode.Ignore;
                usageHints = UsageHints.DynamicTransform;
                style.position = Position.Absolute;
                style.left = style.top = 0;
                style.width = style.height = MarkSide;
                style.display = DisplayStyle.None;
                generateVisualContent += Draw;
            }

            public bool IsOpen { get; private set; }

            internal void Be(bool open)
            {
                if (IsOpen == open) return;
                IsOpen = open;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                Painter2D painter = context.painter2D;
                float half = MarkSide * 0.5f, reach = half - 1.5f;
                painter.BeginPath();
                painter.MoveTo(new Vector2(half, half - reach));
                painter.LineTo(new Vector2(half + reach, half));
                painter.LineTo(new Vector2(half, half + reach));
                painter.LineTo(new Vector2(half - reach, half));
                painter.ClosePath();
                Color colour = SideColours.Neutral;
                painter.strokeColor = IsOpen ? new Color(colour.r, colour.g, colour.b, 0.75f) : Dark;
                painter.fillColor = colour;
                painter.lineWidth = 1.4f;
                if (!IsOpen) painter.Fill();
                painter.Stroke();
            }
        }

        private sealed class Timer
        {
            public readonly CampMark Mark = new CampMark();
            public readonly Label OnMap = Dress(new Label(), MapWidth, MapHeight), Over = Dress(new Label(), PlateWidth, PlateHeight);
            public ReturnKind Kind;
            public int Seconds = Never;
            public bool IsSoon, OnMapShown, OverShown, MarkShown;
        }

        private readonly MiniMapView _map;
        private Timer[] _timers = Array.Empty<Timer>();
        /// <summary>Each time once: they are the same few hundred all through a match.</summary>
        private readonly string?[] _times = new string?[1201];

        /// <param name="screen">The HUD's screen (<see cref="OwnHudView.Screen"/>), with the bars on it already: the plates go under them.</param>
        public TimersView(VisualElement screen, MiniMapView map)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            Layer = new VisualElement { name = "timers", pickingMode = PickingMode.Ignore };
            Layer.style.position = Position.Absolute;
            Layer.style.left = Layer.style.right = Layer.style.top = Layer.style.bottom = 0;
            screen.Insert(screen.IndexOf(screen.Q("bars")), Layer);
        }

        public VisualElement Layer { get; }
        public int Count => _timers.Length;
        /// <summary>By the clock's marks.</summary>
        public Label OnMap(int index) => _timers[index].OnMap;
        public Label Over(int index) => _timers[index].Over;
        public CampMark Mark(int index) => _timers[index].Mark;

        public void Apply(ReturnsClock clock, Camera? camera)
        {
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            if (_timers.Length != clock.Count) Make(clock);
            Rect whole = Layer.contentRect;
            bool over = camera != null && whole.width > 0f && whole.height > 0f; // not before the first layout
            Matrix4x4 toClip = over ? camera!.projectionMatrix * camera.worldToCameraMatrix : Matrix4x4.identity;
            for (int i = 0; i < _timers.Length; i++)
            {
                Timer timer = _timers[i];
                ref readonly ReturnMark mark = ref clock[i];
                bool waits = mark.State == ReturnState.Waiting && (mark.Kind != ReturnKind.Crown || mark.Seconds <= CrownFrom), stands = mark.Kind == ReturnKind.Camp && !waits;
                Vector2 at = _map.At(mark.Position);
                Turn(timer.Mark, ref timer.MarkShown, stands);
                Turn(timer.OnMap, ref timer.OnMapShown, waits);
                if (stands)
                {
                    timer.Mark.Be(mark.State == ReturnState.Unsure);
                    timer.Mark.style.translate = new Translate(at.x - MarkSide * 0.5f, at.y - MarkSide * 0.5f);
                }
                Vector2 place = default;
                Turn(timer.Over, ref timer.OverShown, waits && over && IsInPicture(mark.Position, toClip, whole, out place));
                if (!waits) continue;
                Write(timer, in mark);
                timer.OnMap.style.translate = new Translate(at.x - MapWidth * 0.5f, at.y - MapHeight * 0.5f);
                if (timer.OverShown) timer.Over.style.translate = new Translate(place.x - PlateWidth * 0.5f, place.y - PlateHeight * 0.5f);
            }
        }

        private void Make(ReturnsClock clock)
        {
            foreach (Timer old in _timers)
            {
                old.Mark.RemoveFromHierarchy();
                old.OnMap.RemoveFromHierarchy();
                old.Over.RemoveFromHierarchy();
            }
            _timers = new Timer[clock.Count];
            for (int i = 0; i < _timers.Length; i++)
            {
                Timer timer = _timers[i] = new Timer { Kind = clock[i].Kind };
                timer.OnMap.style.fontSize = timer.Kind == ReturnKind.Camp ? MapFont : GreatFont;
                timer.Over.style.fontSize = timer.Kind == ReturnKind.Camp ? 17 : 22;
                timer.Over.style.backgroundColor = new Color(Dark.r, Dark.g, Dark.b, 0.55f);
                timer.Over.style.borderTopLeftRadius = timer.Over.style.borderTopRightRadius =
                    timer.Over.style.borderBottomLeftRadius = timer.Over.style.borderBottomRightRadius = PlateHeight * 0.5f;
                _map.Under.Add(timer.Mark);
                _map.Over.Add(timer.OnMap);
                Layer.Add(timer.Over);
            }
        }

        private void Write(Timer timer, in ReturnMark mark)
        {
            if (timer.Seconds == mark.Seconds) return;
            timer.OnMap.text = timer.Over.text = Time(mark.Seconds);
            Color colour = mark.Kind switch
            {
                ReturnKind.Crown => OwnHudView.Gold,
                ReturnKind.Knight => (Color)UnitBarsView.Colour(mark.Side),
                ReturnKind.Camp when !mark.IsSoon => Resting,
                _ => (Color)PalaceProps.Candlelight,
            };
            timer.OnMap.style.color = timer.Over.style.color = colour;
            if (timer.Seconds == Never || timer.IsSoon != mark.IsSoon) timer.Over.style.opacity = mark.IsSoon ? 1f : 0.75f;
            (timer.Seconds, timer.IsSoon) = (mark.Seconds, mark.IsSoon);
        }

        /// <summary>"1:58", and under a minute "58".</summary>
        private string Time(int seconds)
        {
            if (seconds >= _times.Length) return HudText.Clock(seconds);
            return _times[seconds] ??= seconds < 60 ? seconds.ToString(CultureInfo.InvariantCulture) : HudText.Clock(seconds);
        }

        private static bool IsInPicture(Sim.Core.Vec2 ground, in Matrix4x4 toClip, Rect whole, out Vector2 place)
        {
            Vector3 world = MapSpace.ToWorld(ground);
            Vector4 clip = toClip * new Vector4(world.x, world.y, world.z, 1f);
            place = default;
            if (clip.w <= 0f) return false;
            place = new Vector2((clip.x / clip.w + 1f) * 0.5f * whole.width, (1f - clip.y / clip.w) * 0.5f * whole.height);
            return whole.Contains(place);
        }

        private static void Turn(VisualElement what, ref bool shown, bool on)
        {
            if (shown == on) return;
            shown = on;
            what.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static Label Dress(Label label, float width, float height)
        {
            label.pickingMode = PickingMode.Ignore;
            label.usageHints = UsageHints.DynamicTransform;
            label.style.position = Position.Absolute;
            label.style.left = label.style.top = 0;
            label.style.width = width;
            label.style.height = height;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.textShadow = new TextShadow { offset = new Vector2(1f, 1f), blurRadius = 2f, color = Dark };
            label.style.display = DisplayStyle.None;
            return label;
        }
    }
}
