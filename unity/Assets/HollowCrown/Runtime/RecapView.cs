using System;
using System.Globalization;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>One line of the recap: who hurt the player, or with what.</summary>
    public sealed class RecapRow
    {
        public readonly VisualElement Root = new VisualElement();
        /// <summary>Nothing beside who it was.</summary>
        public readonly PictureElement Picture = new PictureElement();
        public readonly Label Name = new Label(), Hits = new Label(), Amount = new Label();
    }

    /// <summary>
    /// The death recap (M10), drawn from <see cref="RecapHud"/> on the left while the player is dead: who killed them, how much
    /// damage in how long, of which types, and under it everybody who had a part in it with what they did it with. The
    /// killing blow is gold. It makes room for the shop, which is where the dead have business. Every row is made once and
    /// written only when there is news: other frames allocate nothing.
    /// </summary>
    public sealed class RecapView
    {
        public const float Width = 392f, Left = 24f, Top = 92f;
        private const float Inner = Width - 34f, RowHeight = 28f, PictureSize = 24f, BarHeight = 8f;
        public static readonly Color Physical = new Color(0.85f, 0.58f, 0.32f), Magic = new Color(0.70f, 0.52f, 0.92f), Plain = new Color(0.93f, 0.90f, 0.82f);
        private static readonly string[] Types = { "Physical", "Magic", "True" };

        private readonly RecapRow[] _rows = new RecapRow[Most()];
        private readonly VisualElement[] _shares = new VisualElement[3];
        private readonly Label[] _types = new Label[3];
        private int _version = -1;

        /// <param name="screen">The HUD's screen (<see cref="OwnHudView.Screen"/>).</param>
        public RecapView(VisualElement screen)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            Window = HudOrnaments.Plate(new VisualElement { name = "recap", pickingMode = PickingMode.Ignore }, OwnHudView.Trim);
            Window.style.position = Position.Absolute;
            Window.style.left = Left;
            Window.style.top = Top;
            Window.style.width = Width;
            Window.style.paddingLeft = Window.style.paddingRight = 16;
            Window.style.paddingTop = 12;
            Window.style.paddingBottom = 14;
            Window.style.display = DisplayStyle.None;
            screen.Add(Window);
            Window.Add(Title = PageParts.Line("", 24, OwnHudView.Gold, bold: true));
            Window.Add(Summary = PageParts.Line("", 16, OwnHudView.Text));
            Window.Add(Bar());
            var types = new VisualElement { pickingMode = PickingMode.Ignore };
            types.style.flexDirection = FlexDirection.Row;
            Window.Add(types);
            for (int i = 0; i < 3; i++)
            {
                types.Add(_types[i] = PageParts.Line("", 14, Colour(i)));
                _types[i].style.marginRight = 14;
            }
            Window.Add(Advice = PageParts.Line("", 15, PageParts.Glow));
            Advice.style.marginTop = 4;
            for (int i = 0; i < _rows.Length; i++) Window.Add((_rows[i] = Row()).Root);
        }

        public VisualElement Window { get; }
        public Label Title { get; }
        public Label Summary { get; }
        public Label Advice { get; }
        public bool Shown { get; private set; }
        /// <summary>Lines there are now.</summary>
        public int Count { get; private set; }
        public RecapRow Row(int line) => _rows[line];
        /// <summary>Physical, magic and true: how much of the bar it takes, and its number under it.</summary>
        public VisualElement Share(int type) => _shares[type];
        public Label Type(int type) => _types[type];

        private static Color Colour(int type) => type == 0 ? Physical : type == 1 ? Magic : Plain;

        /// <summary>A line for each who can be named, and for each of their parts.</summary>
        private static int Most()
        {
            int most = RecapHud.MaxSources + 1;
            for (int i = 0; i <= RecapHud.MaxSources; i++) most += RecapHud.Room(i);
            return most;
        }

        /// <param name="covered">Something else stands there: the shop.</param>
        public void Apply(RecapHud recap, bool covered)
        {
            if (recap == null) throw new ArgumentNullException(nameof(recap));
            bool shown = recap.Shown && !covered;
            if (shown != Shown)
            {
                Shown = shown;
                Window.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!shown || recap.Version == _version) return;
            _version = recap.Version;
            Title.text = recap.Title;
            Summary.text = recap.Summary;
            Advice.text = recap.Advice;
            Advice.style.display = recap.Advice.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            Tell(0, recap.Physical);
            Tell(1, recap.Magic);
            Tell(2, recap.True);
            Count = 0;
            for (int s = 0; s < recap.Count; s++)
            {
                ref readonly RecapSource source = ref recap[s];
                Write(_rows[Count++], in source);
                for (int p = 0; p < source.Count; p++) Write(_rows[Count++], recap.Part(source.First + p));
            }
            for (int i = 0; i < _rows.Length; i++) _rows[i].Root.style.display = i < Count ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void Tell(int type, int amount)
        {
            _shares[type].style.flexGrow = amount;
            _types[type].text = string.Format(CultureInfo.InvariantCulture, "{0} {1}", Types[type], amount);
            _types[type].style.display = amount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void Write(RecapRow row, in RecapSource source)
        {
            row.Root.style.marginTop = 8;
            row.Picture.style.display = DisplayStyle.None;
            Write(row, source.Name, source.Amount, 17, OwnHudView.Text, bold: true);
            row.Hits.text = string.Format(CultureInfo.InvariantCulture, "{0} %", Mathf.RoundToInt(100f * source.Share));
        }

        private static void Write(RecapRow row, RecapPart part)
        {
            row.Root.style.marginTop = 0;
            row.Picture.style.display = DisplayStyle.Flex;
            row.Picture.Picture = part.Ability.Length > 0 ? Picture.Of(part.Ability) : null;
            Write(row, part.Killed ? part.Name + ": killing blow" : part.Name, part.Amount, 15, part.Killed ? OwnHudView.Gold : PageParts.Quiet, bold: false);
            row.Hits.text = part.Hits > 1 ? string.Format(CultureInfo.InvariantCulture, "x{0}", part.Hits) : "";
        }

        private static void Write(RecapRow row, string name, int amount, int size, Color colour, bool bold)
        {
            row.Name.text = name;
            row.Amount.text = amount.ToString(CultureInfo.InvariantCulture);
            foreach (Label label in new[] { row.Name, row.Amount })
            {
                label.style.fontSize = size;
                label.style.color = colour;
                label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        // ---------------------------------------------------------------- building

        /// <summary>All the damage from edge to edge, parted by type.</summary>
        private VisualElement Bar()
        {
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.height = BarHeight;
            bar.style.width = Inner;
            bar.style.marginTop = 8;
            bar.style.marginBottom = 4;
            for (int i = 0; i < 3; i++)
            {
                VisualElement share = _shares[i] = new VisualElement { pickingMode = PickingMode.Ignore };
                share.style.flexBasis = 0;
                share.style.backgroundColor = Colour(i);
                bar.Add(share);
            }
            return bar;
        }

        private static RecapRow Row()
        {
            var row = new RecapRow();
            row.Root.pickingMode = PickingMode.Ignore;
            row.Root.style.flexDirection = FlexDirection.Row;
            row.Root.style.alignItems = Align.Center;
            row.Root.style.height = RowHeight;
            row.Root.style.width = Inner;
            row.Root.style.display = DisplayStyle.None;
            row.Picture.style.width = row.Picture.style.height = PictureSize;
            row.Picture.style.marginLeft = 6;
            row.Picture.style.marginRight = 8;
            row.Root.Add(row.Picture);
            Cell(row.Name, 0f, TextAnchor.MiddleLeft).style.flexGrow = 1;
            Cell(row.Hits, 46f, TextAnchor.MiddleRight).style.color = PageParts.Quiet;
            row.Hits.style.fontSize = 14;
            Cell(row.Amount, 60f, TextAnchor.MiddleRight);
            row.Root.Add(row.Name);
            row.Root.Add(row.Hits);
            row.Root.Add(row.Amount);
            return row;
        }

        private static Label Cell(Label label, float width, TextAnchor align)
        {
            label.pickingMode = PickingMode.Ignore;
            if (width > 0f) label.style.width = width;
            label.style.unityTextAlign = align;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.marginLeft = label.style.marginRight = label.style.paddingLeft = label.style.paddingRight = 0;
            return label;
        }
    }
}
