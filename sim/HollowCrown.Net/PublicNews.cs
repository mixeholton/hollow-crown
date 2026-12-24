using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Units;
using Loyal = HollowCrown.Sim.Jungle.Loyalty;

namespace HollowCrown.Net
{
    /// <summary>A great monster's or a jungle camp's timer as a team is told it.</summary>
    public struct TimerView
    {
        public bool Up;
        /// <summary>As the server's <see cref="MatchNews"/> has it.</summary>
        public long NextSpawnTick;
        /// <summary>A pit's monster while it is up; none otherwise, and always none for a camp.</summary>
        public UnitId Monster;
    }

    /// <summary>
    /// The public news in a snapshot (docs/BLUEPRINT.md §3, Client match view row): what the server's bots read from
    /// <see cref="MatchNews"/>, as one team may know it. Every pit; only this team's own half of the jungle
    /// (the bots read no other, and an enemy timer on the wire would be a gift to a modified client); every Bulwark
    /// standing or not; Claimants alive, sieges and loyalties, both teams'; when the Crown appears and who holds it. Where the
    /// Crown lies and who wears it travel in the snapshot's state already. Fixed arrays: nothing allocated.
    /// </summary>
    public sealed class PublicNews
    {
        private readonly TimerView[] _pits = new TimerView[MatchNews.MaxPits];
        private readonly TimerView[] _camps = new TimerView[MatchNews.MaxCamps];
        private readonly bool[] _standing = new bool[MatchNews.MaxBulwarks];
        private readonly int[] _alive = new int[3];
        private readonly long[] _siegeUntil = new long[3];
        private readonly int[] _loyalty = new int[3];

        public int PitCount { get; private set; }
        public ref readonly TimerView Pit(int index) => ref _pits[Check(index, PitCount)];
        /// <summary>This team's own camps, in the order <see cref="MatchNews"/> lists camps.</summary>
        public int CampCount { get; private set; }
        public ref readonly TimerView Camp(int index) => ref _camps[Check(index, CampCount)];
        /// <summary>Both teams' Bulwarks, in the order <see cref="MatchNews"/> lists them.</summary>
        public int BulwarkCount { get; private set; }
        public bool Standing(int index) => _standing[Check(index, BulwarkCount)];
        public int Alive(TeamId team) => _alive[(int)team];
        public long SiegeUntilTick(TeamId team) => _siegeUntil[(int)team];
        public int Loyalty(TeamId team) => _loyalty[(int)team];
        public bool HasCrown { get; private set; }
        /// <summary>When the Crown appears; 0 without a Crown.</summary>
        public long CrownSpawnTick { get; private set; }
        public TeamId CrownHolder { get; private set; }

        private static int Check(int index, int count) =>
            (uint)index < (uint)count ? index : throw new ArgumentOutOfRangeException(nameof(index));

        /// <summary>Takes what <paramref name="news"/> (just updated from the world) tells <paramref name="team"/>.</summary>
        internal void Capture(MatchNews news, TeamId team)
        {
            PitCount = news.PitCount;
            for (int i = 0; i < PitCount; i++)
            {
                MonsterPit p = news.Pit(i);
                _pits[i] = new TimerView { Up = p.Up, NextSpawnTick = Tick(p.NextSpawnTick), Monster = p.Monster }; // none while down
            }
            CampCount = 0;
            for (int i = 0; i < news.CampCount; i++)
            {
                JungleCamp c = news.Camp(i);
                if (c.Side == team) _camps[CampCount++] = new TimerView { Up = c.Up, NextSpawnTick = Tick(c.NextSpawnTick) };
            }
            BulwarkCount = news.BulwarkCount;
            for (int i = 0; i < BulwarkCount; i++) _standing[i] = news.Bulwark(i).Standing;
            for (int t = 1; t <= 2; t++)
            {
                _alive[t] = Math.Min(Snapshot.MaxClaimants, news.Alive((TeamId)t));
                _siegeUntil[t] = Tick(news.SiegeUntilTick((TeamId)t));
                _loyalty[t] = news.Loyalty((TeamId)t);
            }
            HasCrown = news.HasCrown;
            CrownSpawnTick = HasCrown ? Tick(news.CrownSpawnTick) : 0;
            CrownHolder = HasCrown ? news.CrownHolder : TeamId.Neutral;
        }

        /// <summary>A tick as the wire carries it (a match never comes near the bound).</summary>
        private static long Tick(long tick) => Math.Min(uint.MaxValue, tick); // never negative

        internal void Write(BitWriter w)
        {
            w.WriteRanged(PitCount, 0, MatchNews.MaxPits);
            for (int i = 0; i < PitCount; i++)
            {
                WriteTimer(w, in _pits[i]);
                if (_pits[i].Up) Snapshot.WriteOptionalId(w, _pits[i].Monster);
            }
            w.WriteRanged(CampCount, 0, MatchNews.MaxCamps);
            for (int i = 0; i < CampCount; i++) WriteTimer(w, in _camps[i]);
            w.WriteRanged(BulwarkCount, 0, MatchNews.MaxBulwarks);
            for (int i = 0; i < BulwarkCount; i++) w.WriteBool(_standing[i]);
            for (int t = 1; t <= 2; t++)
            {
                w.WriteRanged(_alive[t], 0, Snapshot.MaxClaimants);
                w.WriteVarUInt((uint)_siegeUntil[t]);
                w.WriteRanged(_loyalty[t], 0, Loyal.MostCounted);
            }
            w.WriteBool(HasCrown);
            if (!HasCrown) return;
            w.WriteVarUInt((uint)CrownSpawnTick);
            w.WriteRanged((int)CrownHolder, 0, 2);
        }

        private static void WriteTimer(BitWriter w, in TimerView v)
        {
            w.WriteBool(v.Up);
            w.WriteVarUInt((uint)v.NextSpawnTick);
        }

        /// <summary>Reads what <see cref="Write"/> wrote; on a malformed message the reader turns bad, and the caller keeps nothing.</summary>
        internal void Read(BitReader r)
        {
            PitCount = r.ReadRanged(0, MatchNews.MaxPits);
            for (int i = 0; i < PitCount; i++)
            {
                ReadTimer(r, ref _pits[i]);
                _pits[i].Monster = _pits[i].Up ? Snapshot.ReadOptionalId(r) : UnitId.None;
            }
            CampCount = r.ReadRanged(0, MatchNews.MaxCamps);
            for (int i = 0; i < CampCount; i++) ReadTimer(r, ref _camps[i]); // a camp's monster is never set: always none
            BulwarkCount = r.ReadRanged(0, MatchNews.MaxBulwarks);
            for (int i = 0; i < BulwarkCount; i++) _standing[i] = r.ReadBool();
            for (int t = 1; t <= 2; t++)
            {
                _alive[t] = r.ReadRanged(0, Snapshot.MaxClaimants);
                _siegeUntil[t] = r.ReadVarUInt();
                _loyalty[t] = r.ReadRanged(0, Loyal.MostCounted);
            }
            HasCrown = r.ReadBool();
            CrownSpawnTick = HasCrown ? r.ReadVarUInt() : 0;
            CrownHolder = HasCrown ? (TeamId)r.ReadRanged(0, 2) : TeamId.Neutral;
        }

        private static void ReadTimer(BitReader r, ref TimerView v)
        {
            v.Up = r.ReadBool();
            v.NextSpawnTick = r.ReadVarUInt();
        }

        public bool ContentEquals(PublicNews other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (PitCount != other.PitCount || CampCount != other.CampCount || BulwarkCount != other.BulwarkCount ||
                HasCrown != other.HasCrown || CrownSpawnTick != other.CrownSpawnTick || CrownHolder != other.CrownHolder) return false;
            for (int i = 0; i < PitCount; i++)
                if (!TimerEquals(in _pits[i], in other._pits[i])) return false;
            for (int i = 0; i < CampCount; i++)
                if (!TimerEquals(in _camps[i], in other._camps[i])) return false;
            for (int i = 0; i < BulwarkCount; i++)
                if (_standing[i] != other._standing[i]) return false;
            for (int t = 1; t <= 2; t++)
                if (_alive[t] != other._alive[t] || _siegeUntil[t] != other._siegeUntil[t] || _loyalty[t] != other._loyalty[t]) return false;
            return true;
        }

        private static bool TimerEquals(in TimerView a, in TimerView b) =>
            a.Up == b.Up && a.NextSpawnTick == b.NextSpawnTick && a.Monster == b.Monster;

        internal void CopyFrom(PublicNews other)
        {
            PitCount = other.PitCount;
            Array.Copy(other._pits, _pits, PitCount);
            CampCount = other.CampCount;
            Array.Copy(other._camps, _camps, CampCount);
            BulwarkCount = other.BulwarkCount;
            Array.Copy(other._standing, _standing, BulwarkCount);
            Array.Copy(other._alive, _alive, _alive.Length);
            Array.Copy(other._siegeUntil, _siegeUntil, _siegeUntil.Length);
            Array.Copy(other._loyalty, _loyalty, _loyalty.Length);
            HasCrown = other.HasCrown;
            CrownSpawnTick = other.CrownSpawnTick;
            CrownHolder = other.CrownHolder;
        }
    }
}
