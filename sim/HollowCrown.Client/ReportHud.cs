using System;
using System.Globalization;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>What is told of everybody when the match is over; the numbers of the page's columns.</summary>
    public enum ReportColumn { Damage, Buildings, Taken, Healed, Gold, LastHits }

    /// <summary>One Claimant's line on the page about the match.</summary>
    public sealed class ReportRow
    {
        public const int Columns = 6;

        public string Name { get; internal set; } = "";
        /// <summary>What its player is called; "" for a bot.</summary>
        public string Player { get; internal set; } = "";
        public BarSide Side { get; internal set; }
        public string Level { get; internal set; } = "";
        /// <summary>Kills / deaths / assists.</summary>
        public string Score { get; internal set; } = "";
        internal readonly string[] Texts = new string[Columns];
        internal readonly int[] Numbers = new int[Columns];
        internal readonly bool[] Firsts = new bool[Columns];
        internal readonly string[] Pieces = new string[Inventory.Slots];

        public string this[ReportColumn column] => Texts[(int)column];
        /// <summary>Nobody in the match has a higher number there.</summary>
        public bool IsBest(ReportColumn column) => Firsts[(int)column];
        /// <summary>What it carried at the end, by content id; "" for nothing.</summary>
        public string Regalia(int slot) => Pieces[slot];
    }

    /// <summary>
    /// The page about a match that is over (M10), from the server's <see cref="MatchReport"/>: how it went, how long it took, and what
    /// everybody did, the own team first. It comes <see cref="After"/> seconds later than the report, so that the Throne is
    /// seen falling. All of it is put into words once; other frames allocate nothing.
    /// </summary>
    public sealed class ReportHud
    {
        public const double After = 3.5;
        private static readonly string[] Headings = { "Damage", "To buildings", "Taken", "Healed", "Gold", "Last hits" };

        private readonly WireContent _wire;
        private readonly GameContent _content;
        private readonly ReportRow[] _rows = new ReportRow[MatchScore.MaxSeats];
        private MatchReport? _told;
        private double _since;

        public ReportHud(GameContent content, WireContent wire)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _wire = wire ?? throw new ArgumentNullException(nameof(wire));
            for (int i = 0; i < _rows.Length; i++) _rows[i] = new ReportRow();
        }

        public static string Heading(ReportColumn column) => Headings[(int)column];

        public bool Shown { get; private set; }
        /// <summary>"Victory", "Defeat" or "Draw".</summary>
        public string Title { get; private set; } = "";
        /// <summary>"The enemy's Throne has fallen after 28:12".</summary>
        public string Detail { get; private set; } = "";
        public int Count { get; private set; }
        /// <summary>The own team's rows come first: this many.</summary>
        public int OwnCount { get; private set; }
        public ReportRow this[int row] => (uint)row < (uint)Count ? _rows[row] : throw new ArgumentOutOfRangeException(nameof(row));
        /// <summary>"Your team: 24 kills, 61,200 gold", and the same of the enemies.</summary>
        public string Own { get; private set; } = "";
        public string Enemy { get; private set; } = "";

        /// <param name="report">What the server has told; null before the end.</param>
        /// <param name="me">The player's own Claimant.</param>
        /// <param name="names">What the players are called; null for nobody known.</param>
        public void Update(MatchReport? report, UnitId me, TeamId team, double now, SeatNames? names = null)
        {
            if (report == null) return;
            if (!ReferenceEquals(report, _told))
            {
                _told = report;
                _since = now;
                Tell(report, me, team, names);
            }
            if (!Shown && now - _since >= After) Shown = true;
        }

        private void Tell(MatchReport report, UnitId me, TeamId team, SeatNames? names)
        {
            ClientNotice how = ClientNotice.Ending(report.Result, team, "");
            Title = how.Title;
            Detail = how.Detail + " after " + HudText.Clock(report.Tick / (double)SimInfo.TicksPerSecond);
            Count = OwnCount = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                int kills = 0, gold = 0, pick = 0;
                for (int i = 0; i < report.Count; i++)
                {
                    ref readonly ReportLine line = ref report[i];
                    if (line.Team == team != (pass == 0)) continue;
                    ReportRow row = _rows[Count++];
                    row.Player = names?[line.Team, pick++] ?? "";
                    Write(row, in line, line.Unit == me ? BarSide.Own : pass == 0 ? BarSide.Ally : BarSide.Enemy);
                    for (int s = 0; s < Inventory.Slots; s++)
                        row.Pieces[s] = report.Regalia(i, s) is int piece && piece > 0 ? _content.Regalia[piece - 1].Id : "";
                    kills += line.Kills;
                    gold += line.Gold;
                }
                string all = string.Format(CultureInfo.InvariantCulture, "{0}: {1} {2}, {3:N0} gold", pass == 0 ? "Your team" : "Enemies", kills, kills == 1 ? "kill" : "kills", gold);
                if (pass == 0) (Own, OwnCount) = (all, Count);
                else Enemy = all;
            }
            for (int c = 0; c < ReportRow.Columns; c++)
            {
                int most = 1; // nothing is no feat
                for (int i = 0; i < Count; i++) most = Math.Max(most, _rows[i].Numbers[c]);
                for (int i = 0; i < Count; i++) _rows[i].Firsts[c] = _rows[i].Numbers[c] == most;
            }
        }

        private void Write(ReportRow row, in ReportLine line, BarSide side)
        {
            string id = _wire.Archetype(line.Archetype);
            row.Name = HudText.Name(id);
            for (int i = 0; i < _content.Claimants.Count; i++)
                if (_content.Claimants[i].Id == id) row.Name = HudText.ShortName(_content.Claimants[i].Name);
            row.Side = side;
            row.Level = line.Level.ToString(CultureInfo.InvariantCulture);
            row.Score = string.Format(CultureInfo.InvariantCulture, "{0} / {1} / {2}", line.Kills, line.Deaths, line.Assists);
            Number(row, ReportColumn.Damage, line.ToClaimants);
            Number(row, ReportColumn.Buildings, line.ToBuildings);
            Number(row, ReportColumn.Taken, line.Taken);
            Number(row, ReportColumn.Healed, line.Healed);
            Number(row, ReportColumn.Gold, line.Gold);
            Number(row, ReportColumn.LastHits, line.LastHits);
        }

        private static void Number(ReportRow row, ReportColumn column, int number)
        {
            row.Numbers[(int)column] = number;
            row.Texts[(int)column] = number.ToString("N0", CultureInfo.InvariantCulture);
        }
    }
}
