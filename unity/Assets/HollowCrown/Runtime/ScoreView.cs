using System;
using System.Globalization;
using HollowCrown.Client;
using HollowCrown.Sim.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>One Claimant on the scoreboard: level, name and who plays them, kills / deaths / assists, what it carries, seconds until it is back.</summary>
    public sealed class ScoreRow
    {
        public readonly VisualElement Root = new VisualElement();
        public readonly Label Level = new Label(), Name = new Label(), Player = new Label(), Score = new Label(), Back = new Label();
        public readonly PictureElement[] Pieces = new PictureElement[Inventory.Slots];
        internal readonly RegaliaDefinition?[] ShownPieces = new RegaliaDefinition?[Inventory.Slots];
        internal string ShownName = "", ShownPlayer = "";
        internal int ShownLevel = -1, ShownKills = -1, ShownDeaths = -1, ShownAssists = -1, ShownBack = -1;
        internal BarSide ShownSide = BarSide.Neutral;
    }

    /// <summary>One line of the kill feed: "Kesh +2 killed Brakka", or "Brakka fell".</summary>
    public sealed class FeedRow
    {
        public readonly VisualElement Root = new VisualElement();
        public readonly Label Killer = new Label(), Assists = new Label(), Verb = new Label(), Victim = new Label();
        internal int ShownNumber = -1;
    }

    /// <summary>
    /// The score on screen (M6 HUD f), drawn from <see cref="ScoreHud"/>: both teams' kills on either side of the clock,
    /// the kill feed at the top right, and the scoreboard while its key is held (<see cref="HudInput"/>), the own team
    /// on the left, with the Regalia each Claimant carries; the pointer on a piece has it said under the board. Colours are the bars' (<see cref="UnitBarsView"/>); a line the player had a part in has a gold edge.
    /// Every row is made once; <see cref="Apply"/> writes only what changed and the board only while it is up, so a
    /// frame without news allocates nothing.
    /// </summary>
    public sealed class ScoreView
    {
        private const float LevelWidth = 30f, RowHeight = 42f, NameWidth = 170f, ScoreWidth = 104f, BackWidth = 48f, Gap = 24f, PieceSize = 26f, PieceStep = 28f;
        /// <summary>Under the kill feed at its longest, which it would reach on a narrow screen.</summary>
        private const float BoardTop = 206f;
        /// <summary>A tally, and how far from the middle of the screen it begins.</summary>
        public const float TallyWidth = 52f, FromClock = 62f;

        private static readonly string[] Helpers = { "", "+1", "+2", "+3", "+4", "+5", "+6", "+7", "+8", "+9" };

        private readonly ScoreRow[][] _rows = { new ScoreRow[Lines], new ScoreRow[Lines] };
        private readonly Label[] _totals = { new Label(), new Label() };
        private readonly FeedRow[] _feed = new FeedRow[ScoreHud.MaxFeed];
        private int _ownKills = -1, _enemyKills = -1;
        private readonly int[] _shownLines = { -1, -1 };

        /// <summary>The most Claimants a team has.</summary>
        public const int Lines = 5;

        /// <param name="screen">The HUD's screen (<see cref="OwnHudView.Screen"/>).</param>
        public ScoreView(VisualElement screen)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            OwnTally = Tally(screen, own: true);
            EnemyTally = Tally(screen, own: false);

            FeedList = new VisualElement { name = "feed", pickingMode = PickingMode.Ignore };
            FeedList.style.position = Position.Absolute;
            FeedList.style.top = FeedList.style.right = 12;
            FeedList.style.alignItems = Align.FlexEnd;
            screen.Add(FeedList);
            for (int i = 0; i < _feed.Length; i++) FeedList.Add((_feed[i] = Line()).Root);

            var middle = new VisualElement { pickingMode = PickingMode.Ignore };
            middle.style.position = Position.Absolute;
            middle.style.left = middle.style.right = 0;
            middle.style.top = BoardTop;
            middle.style.alignItems = Align.Center;
            screen.Add(middle);
            Board = HudOrnaments.Plate(new VisualElement { name = "scoreboard" }, OwnHudView.Trim);
            Board.style.flexDirection = FlexDirection.Row;
            Board.style.paddingLeft = Board.style.paddingRight = 16;
            Board.style.paddingTop = Board.style.paddingBottom = 12;
            Board.style.display = DisplayStyle.None;
            middle.Add(Board);
            for (int team = 0; team < 2; team++)
            {
                var column = new VisualElement();
                if (team == 1) column.style.marginLeft = Gap;
                Board.Add(column);
                Label total = _totals[team];
                total.style.fontSize = 18;
                total.style.color = (Color)(team == 0 ? SideColours.Ally : SideColours.Enemy);
                total.style.unityFontStyleAndWeight = FontStyle.Bold;
                total.style.marginBottom = 6;
                column.Add(total);
                for (int i = 0; i < Lines; i++) column.Add((_rows[team][i] = Row()).Root);
            }
            Hint = new HintView(Board, under: true);
        }

        public Label OwnTally { get; }
        public Label EnemyTally { get; }
        public VisualElement FeedList { get; }
        public FeedRow Feed(int line) => _feed[line];
        public VisualElement Board { get; }
        /// <summary>A line of the board: 0 the own team, 1 the other.</summary>
        public ScoreRow Row(int team, int line) => _rows[team][line];
        public Label Total(int team) => _totals[team];
        /// <summary>What the piece under the pointer is.</summary>
        public HintView Hint { get; }
        /// <summary>The board is up.</summary>
        public bool Shown { get; private set; }

        public void Show(bool shown)
        {
            if (shown == Shown) return;
            Shown = shown;
            Board.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown) Hint.Hide();
        }

        /// <summary>Where the pointer is on the board; null for elsewhere.</summary>
        public void Point(Vector2? pointer)
        {
            if (Shown && pointer is Vector2 at)
                foreach (ScoreRow[] team in _rows)
                    foreach (ScoreRow row in team)
                    {
                        if (!row.Root.worldBound.Contains(at)) continue;
                        for (int s = 0; s < row.Pieces.Length; s++)
                        {
                            if (!(row.ShownPieces[s] is RegaliaDefinition piece) || !row.Pieces[s].worldBound.Contains(at)) continue;
                            if (!Hint.Says(row.Pieces[s], piece.Index)) Hint.Say(row.Pieces[s], piece.Index, HudText.Name(piece.Id), ScoreHud.Words(piece, row.ShownSide), row.Pieces[s]);
                            return;
                        }
                    }
            Hint.Hide();
        }

        public void Apply(ScoreHud score)
        {
            if (score == null) throw new ArgumentNullException(nameof(score));
            if (score.OwnKills != _ownKills)
            {
                OwnTally.text = Number(_ownKills = score.OwnKills);
                _totals[0].text = string.Format(CultureInfo.InvariantCulture, "Your team: {0}", _ownKills);
            }
            if (score.EnemyKills != _enemyKills)
            {
                EnemyTally.text = Number(_enemyKills = score.EnemyKills);
                _totals[1].text = string.Format(CultureInfo.InvariantCulture, "Enemies: {0}", _enemyKills);
            }
            for (int i = 0; i < _feed.Length; i++)
            {
                if (i < score.FeedCount) Write(_feed[i], in score.Feed(i));
                else if (_feed[i].ShownNumber >= 0)
                {
                    _feed[i].ShownNumber = -1;
                    _feed[i].Root.style.display = DisplayStyle.None;
                }
            }
            if (!Shown) return; // whatever changes meanwhile is written when it comes up
            for (int team = 0; team < 2; team++)
            {
                int first = team == 0 ? 0 : score.OwnCount, count = team == 0 ? score.OwnCount : score.Count - score.OwnCount;
                count = Math.Min(count, Lines);
                for (int i = 0; i < count; i++)
                {
                    Write(_rows[team][i], in score[first + i]);
                    for (int s = 0; s < Inventory.Slots; s++) Write(_rows[team][i], s, score.Regalia(first + i, s));
                }
                if (count == _shownLines[team]) continue;
                _shownLines[team] = count;
                for (int i = 0; i < Lines; i++) _rows[team][i].Root.style.display = i < count ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private static void Write(ScoreRow row, in ScoreLine line)
        {
            if (!ReferenceEquals(line.Name, row.ShownName)) row.Name.text = row.ShownName = line.Name;
            if (line.Player != row.ShownPlayer)
            {
                row.Player.text = row.ShownPlayer = line.Player;
                row.Player.style.display = line.Player.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (line.Level != row.ShownLevel) row.Level.text = Number(row.ShownLevel = line.Level);
            if (line.Side != row.ShownSide)
            {
                row.ShownSide = line.Side;
                row.Name.style.color = (Color)UnitBarsView.Colour(line.Side);
            }
            if (line.Kills != row.ShownKills || line.Deaths != row.ShownDeaths || line.Assists != row.ShownAssists)
                row.Score.text = string.Format(CultureInfo.InvariantCulture, "{0} / {1} / {2}",
                    row.ShownKills = line.Kills, row.ShownDeaths = line.Deaths, row.ShownAssists = line.Assists);
            if (line.RespawnSeconds == row.ShownBack) return;
            row.ShownBack = line.RespawnSeconds;
            row.Back.text = line.RespawnSeconds == 0 ? "" : string.Format(CultureInfo.InvariantCulture, "{0} s", line.RespawnSeconds);
            row.Name.style.opacity = row.Player.style.opacity = line.RespawnSeconds == 0 ? 1f : 0.5f;
        }

        private static void Write(ScoreRow row, int slot, RegaliaDefinition? piece)
        {
            if (ReferenceEquals(piece, row.ShownPieces[slot])) return;
            row.ShownPieces[slot] = piece;
            row.Pieces[slot].Picture = piece == null ? null : Picture.Of(piece.Id);
        }

        private static void Write(FeedRow row, in FeedLine line)
        {
            if (line.Number == row.ShownNumber) return; // a death does not change
            if (row.ShownNumber < 0) row.Root.style.display = DisplayStyle.Flex;
            row.ShownNumber = line.Number;
            bool killed = line.Killer.Length > 0;
            row.Killer.text = line.Killer;
            row.Killer.style.display = killed ? DisplayStyle.Flex : DisplayStyle.None;
            row.Killer.style.color = (Color)UnitBarsView.Colour(line.KillerSide);
            row.Assists.text = Helpers[Math.Min(line.Assists, Helpers.Length - 1)];
            row.Assists.style.display = line.Assists > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            row.Verb.text = killed ? "killed" : "fell";
            row.Victim.text = line.Victim;
            row.Victim.style.color = (Color)UnitBarsView.Colour(line.VictimSide);
            // "Kesh killed Brakka", but "Brakka fell".
            if (killed) row.Verb.PlaceBehind(row.Victim);
            else row.Verb.PlaceInFront(row.Victim);
            OwnHudView.Border(row.Root, line.Mine ? OwnHudView.Gold : OwnHudView.Trim);
        }

        // ---------------------------------------------------------------- building

        /// <summary>One team's kills, beside the clock.</summary>
        private static Label Tally(VisualElement screen, bool own)
        {
            Label tally = OwnHudView.Box(new Label("0"), OwnHudView.Back, OwnHudView.Trim);
            tally.style.position = Position.Absolute;
            tally.style.top = 0;
            tally.style.left = Length.Percent(50);
            tally.style.marginLeft = own ? -FromClock - TallyWidth : FromClock;
            tally.style.marginRight = tally.style.marginTop = tally.style.marginBottom = 0;
            tally.style.width = TallyWidth;
            tally.style.paddingTop = tally.style.paddingBottom = 3;
            tally.style.paddingLeft = tally.style.paddingRight = 0;
            tally.style.fontSize = 22;
            tally.style.unityFontStyleAndWeight = FontStyle.Bold;
            tally.style.unityTextAlign = TextAnchor.MiddleCenter;
            tally.style.color = (Color)(own ? SideColours.Ally : SideColours.Enemy);
            screen.Add(tally);
            return tally;
        }

        private static ScoreRow Row()
        {
            var row = new ScoreRow();
            row.Root.style.flexDirection = FlexDirection.Row;
            row.Root.style.height = RowHeight;
            row.Root.style.alignItems = Align.Center;
            Cell(row.Name, NameWidth, TextAnchor.MiddleLeft);
            row.Name.style.unityFontStyleAndWeight = FontStyle.Bold;
            Cell(row.Score, ScoreWidth, TextAnchor.MiddleCenter);
            Cell(row.Back, BackWidth, TextAnchor.MiddleRight);
            Cell(row.Level, LevelWidth, TextAnchor.MiddleLeft);
            row.Level.style.color = PageParts.Quiet;
            row.Root.Add(row.Level);
            Cell(row.Player, NameWidth, TextAnchor.MiddleLeft);
            row.Player.style.fontSize = 14;
            row.Player.style.display = DisplayStyle.None;
            foreach (Label label in new[] { row.Name, row.Player }) label.style.paddingTop = label.style.paddingBottom = label.style.marginTop = label.style.marginBottom = 0;
            var who = new VisualElement();
            who.Add(row.Name);
            who.Add(row.Player);
            row.Root.Add(who);
            row.Root.Add(row.Score);
            for (int s = 0; s < row.Pieces.Length; s++)
            {
                PictureElement piece = row.Pieces[s] = new PictureElement();
                piece.style.width = piece.style.height = PieceSize;
                piece.style.marginLeft = PieceStep - PieceSize;
                piece.style.backgroundColor = OwnHudView.Slot;
                row.Root.Add(piece);
            }
            row.Root.Add(row.Back);
            return row;
        }

        private static void Cell(Label label, float width, TextAnchor align)
        {
            label.style.width = width;
            label.style.fontSize = 17;
            label.style.unityTextAlign = align;
        }

        private static FeedRow Line()
        {
            var row = new FeedRow();
            OwnHudView.Box(row.Root, OwnHudView.Back, OwnHudView.Trim);
            row.Root.style.flexDirection = FlexDirection.Row;
            row.Root.style.alignItems = Align.Center;
            row.Root.style.height = 34;
            row.Root.style.marginBottom = 4;
            row.Root.style.paddingLeft = row.Root.style.paddingRight = 8;
            row.Root.style.display = DisplayStyle.None;
            foreach (Label label in new[] { row.Killer, row.Assists, row.Verb, row.Victim })
            {
                label.style.fontSize = 16;
                row.Root.Add(label);
            }
            row.Killer.style.unityFontStyleAndWeight = row.Victim.style.unityFontStyleAndWeight = FontStyle.Bold;
            row.Assists.style.fontSize = 14;
            return row;
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
