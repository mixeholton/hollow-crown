using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HollowCrown.Sim;
using HollowCrown.Sim.Units;

namespace HollowCrown.Harness
{
    /// <summary>How often one Claimant, or one Regalia, was on the winning side.</summary>
    public sealed class WinRate
    {
        public string Id { get; }
        public int Played { get; internal set; }
        public int Won { get; internal set; }

        public WinRate(string id) => Id = id;

        public double Rate => Played == 0 ? 0 : (double)Won / Played;

        /// <summary>Outside the band docs/BLUEPRINT.md §6.3 allows (45 to 55%).</summary>
        public bool OutsideBand => Played > 0 && (Rate < Balance.BandLow || Rate > Balance.BandHigh);

        /// <summary>
        /// More than two standard deviations from even, were it a coin flip: |won − played/2| &gt; √played (about 1
        /// chance in 20 by luck alone). With 32 matches that is 22 wins or more, or 10 or fewer.
        /// </summary>
        public bool BeyondNoise => Played > 0 && Math.Abs(Won - Played / 2.0) > Math.Sqrt(Played);

        /// <summary>Flagged: outside the band and beyond the noise, so not luck.</summary>
        public bool Flagged => OutsideBand && BeyondNoise;
    }

    /// <summary>
    /// Win rates per Claimant and per Regalia over a soak's finished matches (docs/BLUEPRINT.md §6.3). A Claimant's
    /// rate is the share of its matches its team won; a Regalia's is the share of Claimant-matches ending with it in
    /// the inventory that were won (each Regalia once per Claimant, however many it held).
    /// </summary>
    public sealed class Balance
    {
        public const double BandLow = 0.45, BandHigh = 0.55;

        /// <summary>
        /// Team 1's wins: on a mirrored map, with every line-up played from both sides, anything but even is a bias
        /// of the sim or the map, not of a Claimant.
        /// </summary>
        public WinRate Side { get; }
        public IReadOnlyList<WinRate> Claimants { get; }
        public IReadOnlyList<WinRate> Regalia { get; }
        /// <summary>Matches counted: finished ones only (no winner says nothing about balance).</summary>
        public int Matches { get; }

        private Balance(WinRate side, IReadOnlyList<WinRate> claimants, IReadOnlyList<WinRate> regalia, int matches)
        {
            Side = side;
            Claimants = claimants;
            Regalia = regalia;
            Matches = matches;
        }

        public static Balance Of(IEnumerable<MatchReport> matches)
        {
            var claimants = new SortedDictionary<string, WinRate>(StringComparer.Ordinal);
            var regalia = new SortedDictionary<string, WinRate>(StringComparer.Ordinal);
            int counted = 0;
            var side = new WinRate("team 1");
            foreach (MatchReport m in matches)
            {
                if (m.Result != MatchResult.Team1Won && m.Result != MatchResult.Team2Won) continue;
                counted++;
                TeamId winner = m.Result == MatchResult.Team1Won ? TeamId.Team1 : TeamId.Team2;
                side.Played++;
                if (winner == TeamId.Team1) side.Won++;
                foreach (Seat seat in m.Seats)
                {
                    bool won = seat.Team == winner;
                    Count(claimants, seat.Claimant, won);
                    foreach (string r in seat.Regalia.Distinct()) Count(regalia, r, won);
                }
            }
            return new Balance(side, claimants.Values.ToArray(), regalia.Values.ToArray(), counted);
        }

        private static void Count(SortedDictionary<string, WinRate> rates, string id, bool won)
        {
            if (!rates.TryGetValue(id, out WinRate? rate)) rates[id] = rate = new WinRate(id);
            rate.Played++;
            if (won) rate.Won++;
        }

        public string Report()
        {
            var b = new StringBuilder();
            b.Append("balance over ").Append(Matches).Append(" finished matches (flag: outside 45-55% and beyond two standard deviations of a coin flip)\n");
            Table(b, "Map side", new[] { Side });
            Table(b, "Claimant", Claimants);
            Table(b, "Regalia (held at the end)", Regalia);
            int flags = (Side.Flagged ? 1 : 0) + Claimants.Count(c => c.Flagged) + Regalia.Count(r => r.Flagged);
            b.Append(flags == 0 ? "BALANCE: nothing flagged" : $"BALANCE: {flags} flagged");
            return b.ToString();
        }

        private static void Table(StringBuilder b, string title, IReadOnlyList<WinRate> rates)
        {
            b.Append("  ").Append(title).Append('\n');
            foreach (WinRate r in rates.OrderByDescending(r => r.Rate).ThenBy(r => r.Id, StringComparer.Ordinal))
            {
                string mark = r.Flagged ? "  FLAG" : r.OutsideBand ? "  (outside the band, within the noise)" : "";
                b.Append(string.Format(CultureInfo.InvariantCulture, "    {0,-26} {1,3}/{2,-3} {3,5:P0}{4}\n", Short(r.Id), r.Won, r.Played, r.Rate, mark));
            }
        }

        private static string Short(string id)
        {
            int dot = id.IndexOf('.');
            return dot >= 0 ? id.Substring(dot + 1) : id;
        }
    }
}
