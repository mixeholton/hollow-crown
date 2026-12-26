using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>What one Claimant did in the match that is over.</summary>
    public struct ReportLine
    {
        public UnitId Unit;
        public TeamId Team;
        /// <summary>Who it was (<see cref="WireContent.Archetype"/>).</summary>
        public int Archetype;
        public int Level;
        public int Kills, Deaths, Assists;
        /// <summary>Whole numbers of <see cref="SeatTally"/>.</summary>
        public int ToClaimants, ToBuildings, Taken, Healed, Gold, LastHits;
    }

    /// <summary>
    /// Server to client, reliable, once the match is over and never before (it tells what the enemy did and carries): how it went and what
    /// everybody did in it.
    /// </summary>
    public sealed class MatchReport
    {
        private readonly ReportLine[] _lines = new ReportLine[MatchScore.MaxSeats];
        private readonly int[] _regalia = new int[MatchScore.MaxSeats * Inventory.Slots];

        public MatchResult Result { get; private set; }
        /// <summary>The tick it ended.</summary>
        public uint Tick { get; private set; }
        public int Count { get; private set; }
        public ref readonly ReportLine this[int line] => ref _lines[Check(line)];
        /// <summary>What it carried at the end, as catalogue index + 1; 0 for nothing.</summary>
        public int Regalia(int line, int slot) => _regalia[Check(line) * Inventory.Slots + slot];

        private int Check(int line) => (uint)line < (uint)Count ? line : throw new ArgumentOutOfRangeException(nameof(line));

        public void Capture(World world, WireContent content)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (content == null) throw new ArgumentNullException(nameof(content));
            MatchScore score = world.Score;
            Result = world.Result;
            Tick = (uint)world.Tick;
            Count = score.SeatCount;
            for (int i = 0; i < Count; i++)
            {
                bool there = world.Units.TryGet(score.UnitAt(i), out Unit? unit);
                ref readonly SeatTally did = ref world.Tally[i];
                _lines[i] = new ReportLine
                {
                    Unit = score.UnitAt(i), Team = score.TeamAt(i),
                    Archetype = there ? content.ArchetypeIndex(unit!.Archetype) : 0, Level = there ? Math.Min(unit!.Stats.Level, MaxLevel) : 0,
                    Kills = Math.Min(PublicScore.MaxCount, score.Kills(i)), Deaths = Math.Min(PublicScore.MaxCount, score.Deaths(i)), Assists = Math.Min(PublicScore.MaxCount, score.Assists(i)),
                    ToClaimants = Quantize.ToWhole(did.ToClaimants), ToBuildings = Quantize.ToWhole(did.ToBuildings), Taken = Quantize.ToWhole(did.Taken),
                    Healed = Quantize.ToWhole(did.Healed), Gold = Quantize.ToWhole(did.Gold), LastHits = Quantize.ToWhole(did.LastHits),
                };
                for (int s = 0; s < Inventory.Slots; s++) _regalia[i * Inventory.Slots + s] = there && unit!.Regalia[s] is RegaliaDefinition piece ? piece.Index + 1 : 0;
            }
        }

        /// <summary>No level comes near it.</summary>
        public const int MaxLevel = 31;

        public bool Write(BitWriter w)
        {
            w.WriteBits((uint)MessageType.MatchReport, 8);
            w.WriteRanged((int)Result, 0, (int)MatchResult.Draw);
            w.WriteVarUInt(Tick);
            w.WriteRanged(Count, 0, MatchScore.MaxSeats);
            for (int i = 0; i < Count; i++)
            {
                ref readonly ReportLine l = ref _lines[i];
                Snapshot.WriteOptionalId(w, l.Unit);
                w.WriteRanged((int)l.Team, 1, 2);
                w.WriteVarUInt((uint)l.Archetype);
                w.WriteRanged(l.Level, 0, MaxLevel);
                w.WriteRanged(l.Kills, 0, PublicScore.MaxCount);
                w.WriteRanged(l.Deaths, 0, PublicScore.MaxCount);
                w.WriteRanged(l.Assists, 0, PublicScore.MaxCount);
                w.WriteRanged(l.ToClaimants, 0, Quantize.MaxWhole);
                w.WriteRanged(l.ToBuildings, 0, Quantize.MaxWhole);
                w.WriteRanged(l.Taken, 0, Quantize.MaxWhole);
                w.WriteRanged(l.Healed, 0, Quantize.MaxWhole);
                w.WriteRanged(l.Gold, 0, Quantize.MaxWhole);
                w.WriteRanged(l.LastHits, 0, Quantize.MaxWhole);
                for (int s = 0; s < Inventory.Slots; s++) w.WriteVarUInt((uint)_regalia[i * Inventory.Slots + s]);
            }
            return !w.Overflowed;
        }

        /// <summary>The report in a message; null for anything malformed, that names what this content does not have, or of a match that goes on.</summary>
        public static MatchReport? TryRead(BitReader r, WireContent content)
        {
            if (r.ReadBits(8) != (uint)MessageType.MatchReport) return null;
            var report = new MatchReport { Result = (MatchResult)r.ReadRanged(0, (int)MatchResult.Draw), Tick = r.ReadVarUInt(), Count = r.ReadRanged(0, MatchScore.MaxSeats) };
            bool known = report.Result != MatchResult.Ongoing;
            for (int i = 0; i < report.Count; i++)
            {
                ref ReportLine l = ref report._lines[i];
                l.Unit = Snapshot.ReadOptionalId(r);
                l.Team = (TeamId)r.ReadRanged(1, 2);
                uint archetype = r.ReadVarUInt();
                known &= archetype < (uint)content.ArchetypeCount;
                l.Archetype = (int)archetype;
                l.Level = r.ReadRanged(0, MaxLevel);
                l.Kills = r.ReadRanged(0, PublicScore.MaxCount);
                l.Deaths = r.ReadRanged(0, PublicScore.MaxCount);
                l.Assists = r.ReadRanged(0, PublicScore.MaxCount);
                l.ToClaimants = r.ReadRanged(0, Quantize.MaxWhole);
                l.ToBuildings = r.ReadRanged(0, Quantize.MaxWhole);
                l.Taken = r.ReadRanged(0, Quantize.MaxWhole);
                l.Healed = r.ReadRanged(0, Quantize.MaxWhole);
                l.Gold = r.ReadRanged(0, Quantize.MaxWhole);
                l.LastHits = r.ReadRanged(0, Quantize.MaxWhole);
                for (int s = 0; s < Inventory.Slots; s++)
                {
                    uint piece = r.ReadVarUInt();
                    known &= piece <= (uint)content.RegaliaCount;
                    report._regalia[i * Inventory.Slots + s] = (int)piece;
                }
            }
            return known && Handshake.Ends(r) ? report : null;
        }
    }
}
