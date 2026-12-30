using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One Claimant's line on the scoreboard.</summary>
    public struct ScoreLine
    {
        public UnitId Unit;
        public TeamId Team;
        /// <summary>The Claimant's number on the wire.</summary>
        public int Archetype;
        /// <summary>The Claimant's name, and what its player is called: "" for a bot.</summary>
        public string Name, Player;
        public int Level;
        public BarSide Side;
        public int Kills;
        public int Deaths;
        public int Assists;
        /// <summary>Whole seconds until it is back, rounded up; 0 while it lives.</summary>
        public int RespawnSeconds;
    }

    /// <summary>One line of the kill feed.</summary>
    public struct FeedLine
    {
        /// <summary>Which death of the match it is, from 0: the same line keeps its number as others come and go.</summary>
        public int Number;
        /// <summary>Who gets the kill; "" when no Claimant had a hand in it.</summary>
        public string Killer;
        public string Victim;
        public BarSide KillerSide;
        public BarSide VictimSide;
        public int Assists;
        /// <summary>The player killed, helped or died.</summary>
        public bool Mine;
    }

    /// <summary>
    /// The scoreboard and the kill feed as the player sees them (M6 HUD f), from the snapshot's
    /// <see cref="PublicScore"/>: the own team's lines first, each team in pick order, with both teams' kills and what each
    /// Claimant carries, an enemy as this team last saw it; and the
    /// deaths of the last <see cref="FeedSeconds"/>, the oldest first. What is in the feed follows from the deaths' own
    /// ticks, so a client that joins late or missed some snapshots shows neither old news nor the same news twice.
    /// Fixed arrays, names made once: updating allocates nothing.
    /// </summary>
    public sealed class ScoreHud
    {
        public const int FeedSeconds = 6;
        /// <summary>The most lines the feed shows; more deaths push the oldest out early.</summary>
        public const int MaxFeed = 5;

        private readonly string[] _names;
        private readonly RegaliaCatalogue _regalia;
        private readonly RegaliaDefinition?[] _pieces = new RegaliaDefinition?[MatchScore.MaxSeats * Inventory.Slots];
        private readonly ScoreLine[] _lines = new ScoreLine[MatchScore.MaxSeats];
        private readonly FeedLine[] _feed = new FeedLine[MaxFeed];

        public ScoreHud(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            _regalia = content.Regalia;
            _names = new string[wire.ArchetypeCount];
            for (int i = 0; i < _names.Length; i++) _names[i] = HudText.Name(wire.Archetype(i));
            for (int i = 0; i < content.Claimants.Count; i++)
                _names[wire.ArchetypeIndex(content.Claimants[i].Id)] = HudText.ShortName(content.Claimants[i].Name);
        }

        public int Count { get; private set; }
        /// <summary>The own team's lines come first: this many.</summary>
        public int OwnCount { get; private set; }
        public ref readonly ScoreLine this[int line] => ref _lines[Check(line, Count)];

        /// <summary>What a line's Claimant carries in this slot, an enemy when last seen; null for nothing.</summary>
        public RegaliaDefinition? Regalia(int line, int slot) => _pieces[Check(line, Count) * Inventory.Slots + Check(slot, Inventory.Slots)];

        /// <summary>What a piece on the board gives, in words.</summary>
        /// <param name="side">Whose it is.</param>
        public static string Words(RegaliaDefinition piece, BarSide side)
        {
            string text = HudText.Stats(piece);
            if (piece.Grows != GrowsWith.Nothing) text += "\n" + HudText.Growth(piece);
            return side == BarSide.Enemy ? text + "\nCarried when your team last saw them." : text;
        }

        /// <summary>All the kills of the own team, and of the other.</summary>
        public int OwnKills { get; private set; }
        public int EnemyKills { get; private set; }

        public int FeedCount { get; private set; }
        public ref readonly FeedLine Feed(int line) => ref _feed[Check(line, FeedCount)];

        private static int Check(int index, int count) =>
            (uint)index < (uint)count ? index : throw new ArgumentOutOfRangeException(nameof(index));

        /// <summary>
        /// The line of the Claimant that a unit of this team and looks is, or passes for: a likeness has the names of whom it
        /// is like. −1 for none.
        /// </summary>
        public int LineOf(TeamId team, int archetype)
        {
            for (int i = 0; i < Count; i++) if (_lines[i].Team == team && _lines[i].Archetype == archetype) return i;
            return -1;
        }

        /// <param name="me">The player's own Claimant.</param>
        /// <param name="names">What the players are called; null for nobody known.</param>
        public void Update(Snapshot snapshot, UnitId me, SeatNames? names = null)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            PublicScore score = snapshot.Score;
            Count = OwnCount = OwnKills = EnemyKills = FeedCount = 0;
            if (!snapshot.IsValid) return;

            int mine = MatchScore.NoSeat;
            for (int pass = 0; pass < 2; pass++)
            {
                int pick = 0; // the seats of a team stand in the order of its picks
                for (int s = 0; s < score.SeatCount; s++)
                {
                    ref readonly SeatView seat = ref score.Seat(s);
                    bool own = seat.Team == snapshot.Team;
                    if (own != (pass == 0)) continue;
                    if (seat.Unit == me) mine = s;
                    for (int slot = 0; slot < Inventory.Slots; slot++)
                    {
                        int piece = score.Regalia(s, slot);
                        _pieces[Count * Inventory.Slots + slot] = piece == 0 ? null : _regalia[piece - 1];
                    }
                    ref ScoreLine line = ref _lines[Count++];
                    line.Unit = seat.Unit;
                    (line.Team, line.Archetype, line.Level) = (seat.Team, seat.Archetype, seat.Level);
                    line.Name = _names[seat.Archetype];
                    line.Player = names?[seat.Team, pick] ?? "";
                    pick++;
                    line.Side = Side(in seat, snapshot.Team, me);
                    line.Kills = seat.Kills;
                    line.Deaths = seat.Deaths;
                    line.Assists = seat.Assists;
                    line.RespawnSeconds = (int)Math.Max(0, (seat.RespawnAtTick - snapshot.Tick + SimInfo.TicksPerSecond - 1) / SimInfo.TicksPerSecond);
                    if (own)
                    {
                        OwnCount++;
                        OwnKills += seat.Kills;
                    }
                    else EnemyKills += seat.Kills;
                }
            }

            for (int i = Math.Max(0, score.RecentFalls - MaxFeed); i < score.RecentFalls; i++)
            {
                ref readonly Fall fall = ref score.Recent(i);
                if (snapshot.Tick - fall.Tick >= FeedSeconds * SimInfo.TicksPerSecond) continue;
                ref readonly SeatView victim = ref score.Seat(fall.Victim);
                ref FeedLine line = ref _feed[FeedCount++];
                line.Number = score.FallCount - score.RecentFalls + i;
                line.Victim = _names[victim.Archetype];
                line.VictimSide = Side(in victim, snapshot.Team, me);
                bool killed = fall.Killer != MatchScore.NoSeat;
                line.Killer = killed ? _names[score.Seat(fall.Killer).Archetype] : "";
                line.KillerSide = killed ? Side(in score.Seat(fall.Killer), snapshot.Team, me) : BarSide.Neutral;
                line.Assists = 0;
                for (int s = 0; s < score.SeatCount; s++) line.Assists += (fall.Assists >> s) & 1;
                line.Mine = mine != MatchScore.NoSeat && (fall.Victim == mine || fall.Killer == mine || ((fall.Assists >> mine) & 1) != 0);
            }
        }

        private static BarSide Side(in SeatView seat, TeamId team, UnitId me) =>
            seat.Unit == me ? BarSide.Own : seat.Team == team ? BarSide.Ally : BarSide.Enemy;
    }
}
