using System;
using System.Globalization;
using HollowCrown.Client;
using HollowCrown.Sim.Jungle;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>One event in the strip under the clock: its name, when it comes, and what either team has of it.</summary>
    public sealed class EventCell
    {
        internal int ShownTime = -2, ShownOwn = -1, ShownEnemy = -1;
        internal string ShownName = "";

        public VisualElement Root { get; } = new VisualElement();
        public Label Own { get; } = new Label();
        public Label Name { get; } = new Label();
        public Label Time { get; } = new Label();
        public Label Enemy { get; } = new Label();
    }

    /// <summary>
    /// The match's events on screen, drawn from <see cref="EventsHud"/>: a strip under the clock with the King's Hound, the
    /// Gaoler and the Hollow Crown, each with the time until it appears, and under it, for a few seconds, what has just
    /// happened. Each great monster stands there by its kind, long before it comes. To the left of a name stands what the own
    /// team has of it, to the right what the enemy has: the Hounds that follow it, the seconds a Gaoler still gives. Gold is the Crown's alone; the great monsters are candlelight. A click goes
    /// through all of it, and a frame without a change allocates nothing.
    /// </summary>
    public sealed class EventsView
    {
        public const float StripTop = 40f, SaidTop = 78f;
        private const float MostWide = 620f;
        private const int Here = -1;

        private readonly EventCell[] _cells = new EventCell[3];
        private string? _title, _detail;
        private BarSide _side;

        /// <param name="screen">The HUD's screen (<see cref="OwnHudView.Screen"/>).</param>
        public EventsView(VisualElement screen)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            VisualElement strip = Line(screen, "events", StripTop);
            Strip = OwnHudView.Box(new VisualElement { pickingMode = PickingMode.Ignore }, OwnHudView.Back, OwnHudView.Trim);
            Strip.style.flexDirection = FlexDirection.Row;
            Strip.style.paddingLeft = Strip.style.paddingRight = 6;
            strip.Add(Strip);
            for (int i = 0; i < _cells.Length; i++) Strip.Add((_cells[i] = Cell()).Root);

            VisualElement said = Line(screen, "announcement", SaidTop);
            Said = HudOrnaments.Plate(new VisualElement { pickingMode = PickingMode.Ignore }, OwnHudView.Trim);
            Said.style.alignItems = Align.Center;
            Said.style.maxWidth = MostWide;
            Said.style.paddingLeft = Said.style.paddingRight = 28;
            Said.style.paddingTop = Said.style.paddingBottom = 8;
            Said.style.display = DisplayStyle.None;
            said.Add(Said);
            Title = Text(Said, 27);
            Title.style.unityFontStyleAndWeight = FontStyle.Bold;
            Detail = Text(Said, 17);
            Detail.style.color = OwnHudView.Text;
            Detail.style.whiteSpace = WhiteSpace.Normal;
            Detail.style.unityTextAlign = TextAnchor.UpperCenter;
        }

        public VisualElement Strip { get; }
        public EventCell Cell(int index) => _cells[index];
        public VisualElement Said { get; }
        public Label Title { get; }
        public Label Detail { get; }
        public bool Speaks => _title != null;

        /// <param name="quiet">The scoreboard is up where announcements stand: they wait behind it.</param>
        public void Apply(EventsHud events, bool quiet = false)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            for (int i = 0; i < _cells.Length; i++)
            {
                EventCell cell = _cells[i];
                if (i >= events.Count)
                {
                    if (cell.ShownName.Length > 0) cell.Root.style.display = DisplayStyle.None;
                    cell.ShownName = "";
                    continue;
                }
                Write(cell, in events[i], events);
            }
            Say(quiet ? default : events.Now);
        }

        /// <summary>Shows an announcement, or with none takes the last away.</summary>
        public void Say(Announcement now)
        {
            if (ReferenceEquals(_title, now.Title) && ReferenceEquals(_detail, now.Detail) && _side == now.Side) return;
            (_title, _detail, _side) = (now.Title, now.Detail, now.Side);
            Said.style.display = now.IsNone ? DisplayStyle.None : DisplayStyle.Flex;
            if (now.IsNone) return;
            Title.text = now.Title;
            Title.style.color = now.Side == BarSide.Neutral ? OwnHudView.Text : (Color)UnitBarsView.Colour(now.Side);
            Detail.text = now.Detail;
            Detail.style.display = now.Detail.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void Write(EventCell cell, in EventLine line, EventsHud events)
        {
            bool hound = line.Monster == GreatMonster.Hound, crown = line.Monster == GreatMonster.None;
            string name = line.Name;
            if (!ReferenceEquals(name, cell.ShownName))
            {
                cell.ShownName = name;
                cell.Name.text = name;
                cell.Root.style.display = DisplayStyle.Flex;
                cell.ShownTime = -2;
            }
            bool worn = line.Holder != BarSide.Neutral;
            int time = worn ? -3 - (int)line.Holder : line.IsUp ? Here : line.Seconds;
            if (time != cell.ShownTime)
            {
                cell.ShownTime = time;
                cell.Time.text = worn ? line.Holder == BarSide.Ally ? "yours" : "theirs" : line.IsUp ? "here" : HudText.Clock(line.Seconds);
                cell.Time.style.color = worn ? (Color)UnitBarsView.Colour(line.Holder) : !line.IsUp ? OwnHudView.Text : crown ? OwnHudView.Gold : PalaceProps.Candlelight;
            }
            Count(cell.Own, ref cell.ShownOwn, crown ? 0 : hound ? events.OwnHounds : events.OwnBoonSeconds, hound);
            Count(cell.Enemy, ref cell.ShownEnemy, crown ? 0 : hound ? events.EnemyHounds : events.EnemyBoonSeconds, hound);
        }

        private static void Count(Label label, ref int shown, int value, bool times)
        {
            if (value == shown) return;
            shown = value;
            label.style.display = value > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (value > 0) label.text = times ? string.Format(CultureInfo.InvariantCulture, "×{0}", value) : HudText.Clock(value);
        }

        // ---------------------------------------------------------------- building

        /// <summary>A line across the whole screen, for something in its middle.</summary>
        private static VisualElement Line(VisualElement screen, string name, float top)
        {
            var line = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.left = line.style.right = 0;
            line.style.top = top;
            line.style.alignItems = Align.Center;
            screen.Add(line);
            return line;
        }

        private static EventCell Cell()
        {
            var cell = new EventCell();
            cell.Root.pickingMode = PickingMode.Ignore;
            cell.Root.style.flexDirection = FlexDirection.Row;
            cell.Root.style.marginLeft = cell.Root.style.marginRight = 9;
            cell.Root.style.display = DisplayStyle.None;
            foreach (Label label in new[] { cell.Own, cell.Name, cell.Time, cell.Enemy })
            {
                label.pickingMode = PickingMode.Ignore;
                label.style.fontSize = 15;
                label.style.marginLeft = label.style.marginRight = 3;
                label.style.marginTop = label.style.marginBottom = 2;
                label.style.paddingLeft = label.style.paddingRight = 0;
                label.style.whiteSpace = WhiteSpace.NoWrap;
                cell.Root.Add(label);
            }
            cell.Time.style.unityFontStyleAndWeight = cell.Own.style.unityFontStyleAndWeight = cell.Enemy.style.unityFontStyleAndWeight = FontStyle.Bold;
            cell.Own.style.color = (Color)UnitBarsView.AllyColour;
            cell.Enemy.style.color = (Color)UnitBarsView.EnemyColour;
            cell.Own.style.display = cell.Enemy.style.display = DisplayStyle.None;
            return cell;
        }

        private static Label Text(VisualElement parent, float size)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingTop = label.style.paddingBottom = 1;
            parent.Add(label);
            return label;
        }
    }
}
