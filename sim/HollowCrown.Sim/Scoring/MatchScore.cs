using System;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Scoring
{
    /// <summary>One Claimant's death, as the kill feed tells it. Seats are <see cref="MatchScore"/>'s.</summary>
    public readonly struct Fall
    {
        public readonly long Tick;
        /// <summary>The seat that died.</summary>
        public readonly int Victim;
        /// <summary>The seat that gets the kill; <see cref="MatchScore.NoSeat"/> if no Claimant had a hand in it.</summary>
        public readonly int Killer;
        /// <summary>The seats that get an assist, one bit each.</summary>
        public readonly int Assists;

        public Fall(long tick, int victim, int killer, int assists)
        {
            Tick = tick;
            Victim = victim;
            Killer = killer;
            Assists = assists;
        }
    }

    /// <summary>
    /// Kills, deaths and assists (docs/BLUEPRINT.md §2.2, Score). The kill goes to the enemy Claimant who struck the
    /// killing blow; if a Levy, a Bulwark, a monster or nothing did, to the enemy Claimant who last acted on the victim
    /// within <see cref="CreditSeconds"/>; else to no one. An assist goes to every other Claimant of the killer's
    /// team who, within the same time, acted on the victim (damage, crowd control, a stat change) or helped the
    /// killer (a heal that restored health, a shield, a buff). Gold and experience follow it
    /// (<see cref="Economy.EconomySystem"/>).
    /// </summary>
    public sealed class MatchScore
    {
        /// <summary>The most Claimants it counts: two full teams.</summary>
        public const int MaxSeats = 10;
        /// <summary>How many of the last deaths it keeps, for the kill feed.</summary>
        public const int MaxFalls = 8;
        public const int NoSeat = -1;
        public const float CreditSeconds = 10f;

        public static readonly long CreditTicks = SimInfo.SecondsToTicks(CreditSeconds);

        private readonly UnitId[] _units = new UnitId[MaxSeats];
        private readonly TeamId[] _teams = new TeamId[MaxSeats];
        private readonly int[] _kills = new int[MaxSeats];
        private readonly int[] _deaths = new int[MaxSeats];
        private readonly int[] _assists = new int[MaxSeats];
        /// <summary>[by, on]: when that seat last acted on this one (harm for an enemy, help for an ally); 0 = never.</summary>
        private readonly long[,] _acted = new long[MaxSeats, MaxSeats];
        private readonly RegaliaDefinition?[] _shown = new RegaliaDefinition?[MaxSeats * Inventory.Slots];
        private readonly Fall[] _falls = new Fall[MaxFalls]; // fall n sits at n % MaxFalls

        public int SeatCount { get; private set; }
        public UnitId UnitAt(int seat) => _units[Check(seat, SeatCount)];
        public TeamId TeamAt(int seat) => _teams[Check(seat, SeatCount)];
        public int Kills(int seat) => _kills[Check(seat, SeatCount)];
        public int Deaths(int seat) => _deaths[Check(seat, SeatCount)];
        public int Assists(int seat) => _assists[Check(seat, SeatCount)];

        /// <summary>The Regalia in this slot when the other side last saw this seat's Claimant; null for none.</summary>
        public RegaliaDefinition? Shown(int seat, int slot) => _shown[Check(seat, SeatCount) * Inventory.Slots + slot];

        /// <summary>The other side sees this Claimant now, and what it carries.</summary>
        internal void Show(Unit claimant)
        {
            if (claimant.Seat < 0) return;
            for (int s = 0; s < Inventory.Slots; s++) _shown[claimant.Seat * Inventory.Slots + s] = claimant.Regalia[s];
        }

        /// <summary>When <paramref name="by"/> last acted on <paramref name="on"/>; 0 = never, or not since <paramref name="on"/> last died.</summary>
        internal long ActedAt(int by, int on) => _acted[by, on];

        /// <summary>Claimants that have died so far.</summary>
        public int FallCount { get; private set; }
        /// <summary>How many of them are still kept.</summary>
        public int RecentFalls => Math.Min(FallCount, MaxFalls);
        /// <summary>A kept death: 0 is the oldest of the <see cref="RecentFalls"/>, the last one the latest.</summary>
        public Fall Recent(int index) => _falls[(FallCount - RecentFalls + Check(index, RecentFalls)) % MaxFalls];

        private static int Check(int index, int count) =>
            (uint)index < (uint)count ? index : throw new ArgumentOutOfRangeException(nameof(index));

        /// <summary>Gives a Claimant the next seat. Beyond <see cref="MaxSeats"/> (no real match) it goes uncounted.</summary>
        internal void Seat(Unit claimant)
        {
            if (SeatCount == MaxSeats) return;
            claimant.Seat = SeatCount;
            _units[SeatCount] = claimant.Id;
            _teams[SeatCount] = claimant.Team;
            SeatCount++;
        }

        /// <summary>
        /// Notes that <paramref name="by"/> did something to <paramref name="on"/> this tick that counts toward a kill or
        /// an assist. Ignored for units without a seat and for what a unit does to itself, so callers need not ask.
        /// </summary>
        internal void Acted(Unit? by, Unit on, long tick)
        {
            if (on.IsLikeness) return; // it was not she
            if (by == null || by.Seat < 0 || on.Seat < 0 || by.Seat == on.Seat) return;
            _acted[by.Seat, on.Seat] = tick;
        }

        /// <summary>
        /// Who gets the kill of <paramref name="victim"/>, a Claimant with a seat, and who the assists, if it fell this
        /// tick. Changes nothing. Ask while <see cref="Unit.Killer"/> still names the killing blow.
        /// </summary>
        internal Fall Judge(Unit victim, long tick)
        {
            int v = victim.Seat;
            int killer = NoSeat;
            long latest = 0;
            for (int s = 0; s < SeatCount; s++)
            {
                if (_teams[s] == _teams[v]) continue;
                if (_units[s] == victim.Killer)
                {
                    killer = s;
                    break;
                }
                if (Recently(s, v, tick) && _acted[s, v] > latest)
                {
                    killer = s;
                    latest = _acted[s, v];
                }
            }

            int assists = 0;
            if (killer != NoSeat)
                for (int s = 0; s < SeatCount; s++)
                {
                    if (s == killer || _teams[s] != _teams[killer]) continue;
                    if (Recently(s, v, tick) || Recently(s, killer, tick)) assists |= 1 << s;
                }
            return new Fall(tick, v, killer, assists);
        }

        /// <summary>Counts a death. Call once per death, while <see cref="Unit.Killer"/> still names the killing blow.</summary>
        internal void Died(Unit victim, long tick)
        {
            int v = victim.Seat;
            if (v < 0) return;
            Fall fall = Judge(victim, tick);
            _deaths[v]++;
            if (fall.Killer != NoSeat) _kills[fall.Killer]++;
            for (int s = 0; s < SeatCount; s++)
                if ((fall.Assists & (1 << s)) != 0) _assists[s]++;
            _falls[FallCount % MaxFalls] = fall;
            FallCount++;
            for (int s = 0; s < SeatCount; s++) _acted[s, v] = 0; // the next life starts clean
        }

        private bool Recently(int by, int on, long tick) => _acted[by, on] > 0 && tick - _acted[by, on] <= CreditTicks;
    }
}
