using System;
using HollowCrown.Client;
using HollowCrown.Sim.Items;
using UnityEngine;
using UnityEngine.UIElements;
using static HollowCrown.View.PageParts;

namespace HollowCrown.View
{
    /// <summary>What a click on the page about a match asks for.</summary>
    public enum ReportWay { Stay, Leave, Watch }

    /// <summary>One Claimant's line on the page.</summary>
    public sealed class ReportLineView
    {
        public readonly VisualElement Root = new VisualElement();
        public readonly Label Level = new Label(), Name = new Label(), Player = new Label(), Score = new Label();
        public readonly Label[] Numbers = new Label[ReportRow.Columns];
        public readonly PictureElement[] Pieces = new PictureElement[Inventory.Slots];
    }

    /// <summary>
    /// The page about a match that is over (M10), drawn from <see cref="ReportHud"/> over the field the match was played on: how it
    /// went, both teams with what everybody did and carried, and the ways on. The highest number of a column is gold and
    /// bold, and the player's own line has a gold edge.
    /// </summary>
    public sealed class ReportView
    {
        public const float Width = 1480f, RowHeight = 46f;
        private const float Left = (1920f - Width) / 2f, Top = 236f, HeadHeight = 40f, Gap = 26f, PieceSize = 34f, PieceStep = 40f, Edge = 2f;
        private const float LevelAt = 14f, NameAt = 62f, NameWidth = 250f, ScoreAt = 312f, ScoreWidth = 150f, PiecesAt = Width - 14f - PieceStep * Inventory.Slots;
        private static readonly float[] Ends = { 588f, 734f, 860f, 976f, 1088f, 1204f };
        private const float NumberWidth = 112f;
        private static readonly Color Dark = new Color(0.045f, 0.038f, 0.058f, 0.93f), Row = new Color(0.14f, 0.12f, 0.17f, 0.75f);

        /// <summary>The most Claimants a team has.</summary>
        public const int Lines = 5;

        private readonly ReportLineView[] _lines = new ReportLineView[2 * Lines];
        private readonly VisualElement[] _pressed;
        private readonly Label _ownWords, _enemyWords;
        private VisualElement? _over;

        /// <param name="root">The root of a document over the match's.</param>
        /// <param name="leave">What the button out of the match says.</param>
        public ReportView(VisualElement root, ReportHud report, string leave)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (report == null) throw new ArgumentNullException(nameof(report));
            Screen = Page(root, "report");
            Screen.style.backgroundColor = Dark;
            Screen.Add(Title = Middle(report.Title, 76, report.Title == "Victory" ? OwnHudView.Gold : report.Title == "Defeat" ? SideColours.Foe : OwnHudView.Text, 58));
            Title.style.unityFontStyleAndWeight = FontStyle.Bold;
            Screen.Add(Detail = Middle(report.Detail, 24, OwnHudView.Text, 158));
            float top = Heads(_ownWords = Line(report.Own, 19, SideColours.Ally, bold: true), Top);
            for (int i = 0; i < report.OwnCount; i++, top += RowHeight) Screen.Add(At((_lines[i] = Written(report[i])).Root, Left, top));
            top = Heads(_enemyWords = Line(report.Enemy, 19, SideColours.Enemy, bold: true), top + Gap);
            for (int i = report.OwnCount; i < report.Count; i++, top += RowHeight) Screen.Add(At((_lines[i] = Written(report[i])).Root, Left, top));
            Screen.Add(At(Line("Gold: the most in the match. Damage is what enemy Claimants lost; a last hit is a creature brought down.", 17, Quiet), Left, top + 12));
            Count = report.Count;
            Screen.Add(Watch = At(PageParts.Button(300, 62), 960 - 320, 936));
            Watch.Add(Line("Watch it again", 23, OwnHudView.Gold, bold: true));
            Watch.style.display = DisplayStyle.None;
            Screen.Add(Leave = At(PageParts.Button(300, 62), 960 - 150, 936));
            Leave.Add(Line(leave, 23, OwnHudView.Gold, bold: true));
            Screen.Add(Regret = Middle("This match could not be saved, so you cannot watch it again. Is the disk full?", 20, Glow, 1016));
            Regret.style.display = DisplayStyle.None;
            _pressed = new[] { Leave, Watch };
        }

        public VisualElement Screen { get; }
        public Label Title { get; }
        public Label Detail { get; }
        public Label Own => _ownWords;
        public Label Enemy => _enemyWords;
        public VisualElement Watch { get; }
        public VisualElement Leave { get; }
        /// <summary>That the match could not be kept; hidden unless it is so.</summary>
        public Label Regret { get; }
        public int Count { get; }
        public ReportLineView Of(int line) => _lines[line];
        public bool MayWatch { get; private set; }

        /// <summary>The match is on the shelf, and can be looked at: the button for it comes beside the other.</summary>
        public void Offer()
        {
            if (MayWatch) return;
            MayWatch = true;
            Watch.style.display = DisplayStyle.Flex;
            Leave.style.left = 960 + 20;
        }

        public void Point(Vector2? at)
        {
            VisualElement? over = at is Vector2 place ? Under(place) : null;
            if (over == _over) return;
            _over = over;
            foreach (VisualElement box in _pressed) OwnHudView.Border(box, box == over ? Glow : OwnHudView.Trim);
        }

        public ReportWay Click(Vector2 at)
        {
            VisualElement? on = Under(at);
            return on == null ? ReportWay.Stay : on == Leave ? ReportWay.Leave : ReportWay.Watch;
        }

        private VisualElement? Under(Vector2 place)
        {
            foreach (VisualElement box in _pressed) if ((box != Watch || MayWatch) && box.worldBound.Contains(place)) return box;
            return null;
        }

        // ---------------------------------------------------------------- building

        private static Label Middle(string text, int size, Color colour, float top)
        {
            Label label = At(Line(text, size, colour), 0, top);
            label.style.right = 0;
            label.style.unityTextAlign = TextAnchor.UpperCenter;
            return label;
        }

        /// <summary>A team's words and what the columns are; the top of its first line.</summary>
        private float Heads(Label words, float top)
        {
            const float left = Left + Edge; // a line's own parts count from inside its edge
            Screen.Add(At(words, left + LevelAt, top + 8));
            Screen.Add(At(Cell(Line("K / D / A", 16, Quiet), 80, TextAnchor.MiddleCenter), left + ScoreAt + (ScoreWidth - 80) / 2, top + 12));
            for (int c = 0; c < ReportRow.Columns; c++)
                Screen.Add(At(Cell(Line(ReportHud.Heading((ReportColumn)c), 16, Quiet), NumberWidth, TextAnchor.MiddleRight), left + Ends[c] - NumberWidth, top + 12));
            return top + HeadHeight;
        }

        private static ReportLineView Written(ReportRow row)
        {
            var line = new ReportLineView();
            Sized(OwnHudView.Box(line.Root, Row, row.Side == BarSide.Own ? OwnHudView.Gold : Color.clear), Width, RowHeight - 4f);
            Put(line.Root, line.Level, row.Level, LevelAt, 36f, TextAnchor.MiddleCenter, Quiet);
            Put(line.Root, line.Name, row.Name, NameAt, NameWidth, TextAnchor.MiddleLeft, (Color)UnitBarsView.Colour(row.Side)).style.unityFontStyleAndWeight = FontStyle.Bold;
            if (row.Player.Length > 0)
            {
                line.Name.style.height = 22;
                Put(line.Root, line.Player, row.Player, NameAt, NameWidth, TextAnchor.UpperLeft, OwnHudView.Text).style.fontSize = 14;
                (line.Player.style.top, line.Player.style.height) = (22, 16);
            }
            Put(line.Root, line.Score, row.Score, ScoreAt, ScoreWidth, TextAnchor.MiddleCenter, OwnHudView.Text);
            for (int c = 0; c < ReportRow.Columns; c++)
            {
                bool best = row.IsBest((ReportColumn)c);
                Label number = Put(line.Root, line.Numbers[c] = new Label(), row[(ReportColumn)c], Ends[c] - NumberWidth, NumberWidth, TextAnchor.MiddleRight, best ? OwnHudView.Gold : OwnHudView.Text);
                if (best) number.style.unityFontStyleAndWeight = FontStyle.Bold;
            }
            for (int s = 0; s < Inventory.Slots; s++)
            {
                PictureElement piece = line.Pieces[s] = At(Sized(new PictureElement(), PieceSize, PieceSize), PiecesAt + s * PieceStep, (RowHeight - 4f - PieceSize) / 2f - Edge);
                if (row.Regalia(s).Length > 0) piece.Picture = Picture.Of(row.Regalia(s));
                else piece.style.backgroundColor = Back;
                line.Root.Add(piece);
            }
            return line;
        }

        private static Label Put(VisualElement row, Label label, string text, float left, float width, TextAnchor align, Color colour)
        {
            label.text = text;
            label.pickingMode = PickingMode.Ignore;
            label.style.fontSize = 20;
            label.style.color = colour;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
            row.Add(At(Cell(label, width, align), left, 0));
            label.style.height = Length.Percent(100);
            return label;
        }

        private static Label Cell(Label label, float width, TextAnchor align)
        {
            label.style.width = width;
            label.style.unityTextAlign = align;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            return label;
        }
    }
}
