using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>One line of the scoreboard.</summary>
    public struct SeatView
    {
        public UnitId Unit;
        public TeamId Team;
        /// <summary>The Claimant picked (<see cref="WireContent.Archetype"/>), known even if never seen.</summary>
        public int Archetype;
        /// <summary>0 for one that is gone.</summary>
        public int Level;
        public int Kills;
        public int Deaths;
        public int Assists;
        /// <summary>When it returns, on the server's clock; 0 while it lives.</summary>
        public long RespawnAtTick;
    }

    /// <summary>
    /// The score in a snapshot (docs/BLUEPRINT.md §3, Score row): every Claimant's pick, level, kills, deaths, assists and
    /// respawn, the Regalia it carries (an enemy's as this team last saw it), and the last deaths for the kill feed.
    /// The rest is the same for both teams, seen or not, as deaths are announced: from <see cref="MatchScore"/>, whose
    /// seats these are. Fixed arrays: nothing allocated.
    /// </summary>
    public sealed class PublicScore
    {
        /// <summary>The most kills, deaths or assists the wire carries for one Claimant.</summary>
        public const int MaxCount = 1023;
        /// <summary>A piece's number goes in groups of so many bits.</summary>
        private const int RegaliaBits = 6;

        private readonly SeatView[] _seats = new SeatView[MatchScore.MaxSeats];
        private readonly int[] _regalia = new int[MatchScore.MaxSeats * Inventory.Slots];
        private readonly Fall[] _falls = new Fall[MatchScore.MaxFalls]; // oldest first

        public int SeatCount { get; private set; }
        public ref readonly SeatView Seat(int index) => ref _seats[Check(index, SeatCount)];

        /// <summary>Claimants that have died so far: tells a client which of the recent ones it has shown already.</summary>
        public int FallCount { get; private set; }
        public int RecentFalls => Math.Min(FallCount, MatchScore.MaxFalls);
        /// <summary>One of the last deaths, the oldest first: number <c>FallCount − RecentFalls + index</c> of the match.</summary>
        public ref readonly Fall Recent(int index) => ref _falls[Check(index, RecentFalls)];

        /// <summary>What a seat's Claimant carries in this slot, as catalogue index + 1; 0 for nothing.</summary>
        public int Regalia(int seat, int slot) => _regalia[Check(seat, SeatCount) * Inventory.Slots + slot];

        private static int Check(int index, int count) =>
            (uint)index < (uint)count ? index : throw new ArgumentOutOfRangeException(nameof(index));

        internal void Capture(World world, TeamId team, WireContent content)
        {
            MatchScore score = world.Score;
            SeatCount = score.SeatCount;
            for (int i = 0; i < SeatCount; i++)
            {
                ref SeatView v = ref _seats[i];
                v.Unit = score.UnitAt(i);
                v.Team = score.TeamAt(i);
                v.Kills = Math.Min(MaxCount, score.Kills(i));
                v.Deaths = Math.Min(MaxCount, score.Deaths(i));
                v.Assists = Math.Min(MaxCount, score.Assists(i));
                bool there = world.Units.TryGet(v.Unit, out Unit? unit);
                v.Archetype = there ? content.ArchetypeIndex(unit!.Archetype) : 0;
                v.Level = there ? unit!.Stats.Level : 0;
                v.RespawnAtTick = there && unit!.IsDead ? Math.Min(uint.MaxValue, unit.RespawnAtTick) : 0;
                for (int s = 0; s < Inventory.Slots; s++)
                {
                    RegaliaDefinition? piece = v.Team != team ? score.Shown(i, s) : there ? unit!.Regalia[s] : null;
                    _regalia[i * Inventory.Slots + s] = piece == null ? 0 : piece.Index + 1;
                }
            }
            FallCount = SeatCount == 0 ? 0 : score.FallCount;
            for (int i = 0; i < RecentFalls; i++) _falls[i] = score.Recent(i);
        }

        internal void Write(BitWriter w)
        {
            w.WriteRanged(SeatCount, 0, MatchScore.MaxSeats);
            if (SeatCount == 0) return;
            for (int i = 0; i < SeatCount; i++)
            {
                ref readonly SeatView v = ref _seats[i];
                Snapshot.WriteOptionalId(w, v.Unit);
                w.WriteRanged((int)v.Team, 1, 2);
                w.WriteVarUInt((uint)v.Archetype);
                w.WriteRanged(v.Level, 0, Progression.MaxLevel);
                w.WriteRanged(v.Kills, 0, MaxCount);
                w.WriteRanged(v.Deaths, 0, MaxCount);
                w.WriteRanged(v.Assists, 0, MaxCount);
                w.WriteBool(v.RespawnAtTick > 0);
                if (v.RespawnAtTick > 0) w.WriteVarUInt((uint)v.RespawnAtTick);
                for (int s = 0; s < Inventory.Slots; s++) w.WriteVarBits((uint)_regalia[i * Inventory.Slots + s], RegaliaBits);
            }
            w.WriteRanged(FallCount, 0, MatchScore.MaxSeats * MaxCount);
            for (int i = 0; i < RecentFalls; i++)
            {
                ref readonly Fall f = ref _falls[i];
                w.WriteVarUInt((uint)f.Tick);
                w.WriteRanged(f.Victim, 0, SeatCount - 1);
                w.WriteRanged(f.Killer, MatchScore.NoSeat, SeatCount - 1);
                w.WriteBits((uint)f.Assists, SeatCount);
            }
        }

        /// <summary>
        /// Reads what <see cref="Write"/> wrote. False on an archetype this content or a piece this content does not have; anything else malformed
        /// turns the reader bad, and the caller keeps nothing.
        /// </summary>
        internal bool Read(BitReader r, WireContent content)
        {
            SeatCount = r.ReadRanged(0, MatchScore.MaxSeats);
            FallCount = 0;
            if (SeatCount == 0) return true;
            for (int i = 0; i < SeatCount; i++)
            {
                ref SeatView v = ref _seats[i];
                v.Unit = Snapshot.ReadOptionalId(r);
                v.Team = (TeamId)r.ReadRanged(1, 2);
                uint archetype = r.ReadVarUInt();
                if (archetype >= (uint)content.ArchetypeCount) return false;
                v.Archetype = (int)archetype;
                v.Level = r.ReadRanged(0, Progression.MaxLevel);
                v.Kills = r.ReadRanged(0, MaxCount);
                v.Deaths = r.ReadRanged(0, MaxCount);
                v.Assists = r.ReadRanged(0, MaxCount);
                v.RespawnAtTick = r.ReadBool() ? r.ReadVarUInt() : 0;
                for (int s = 0; s < Inventory.Slots; s++)
                {
                    uint piece = r.ReadVarBits(RegaliaBits);
                    if (piece > (uint)content.RegaliaCount) return false;
                    _regalia[i * Inventory.Slots + s] = (int)piece;
                }
            }
            FallCount = r.ReadRanged(0, MatchScore.MaxSeats * MaxCount);
            for (int i = 0; i < RecentFalls; i++)
            {
                long tick = r.ReadVarUInt();
                int victim = r.ReadRanged(0, SeatCount - 1);
                int killer = r.ReadRanged(MatchScore.NoSeat, SeatCount - 1);
                _falls[i] = new Fall(tick, victim, killer, (int)r.ReadBits(SeatCount));
            }
            return true;
        }

        public bool ContentEquals(PublicScore other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (SeatCount != other.SeatCount || FallCount != other.FallCount) return false;
            for (int i = 0; i < SeatCount; i++)
            {
                ref readonly SeatView a = ref _seats[i], b = ref other._seats[i];
                if (a.Unit != b.Unit || a.Team != b.Team || a.Archetype != b.Archetype || a.Level != b.Level || a.Kills != b.Kills ||
                    a.Deaths != b.Deaths || a.Assists != b.Assists || a.RespawnAtTick != b.RespawnAtTick) return false;
                for (int s = i * Inventory.Slots; s < (i + 1) * Inventory.Slots; s++) if (_regalia[s] != other._regalia[s]) return false;
            }
            for (int i = 0; i < RecentFalls; i++)
            {
                ref readonly Fall a = ref _falls[i], b = ref other._falls[i];
                if (a.Tick != b.Tick || a.Victim != b.Victim || a.Killer != b.Killer || a.Assists != b.Assists) return false;
            }
            return true;
        }

        internal void CopyFrom(PublicScore other)
        {
            SeatCount = other.SeatCount;
            Array.Copy(other._seats, _seats, SeatCount);
            Array.Copy(other._regalia, _regalia, SeatCount * Inventory.Slots);
            FallCount = other.FallCount;
            Array.Copy(other._falls, _falls, RecentFalls);
        }
    }
}
