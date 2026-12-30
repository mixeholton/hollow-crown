using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Jungle;
using Limits = HollowCrown.Sim.Jungle.Boons;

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
        /// <summary>A pit's kind, there or coming, and whether it is an elder; always the first and none for a camp.</summary>
        public int Which;
        public bool IsElder;
    }

    /// <summary>
    /// The public news in a snapshot (docs/BLUEPRINT.md §3, Client match view row): what the server's bots read from
    /// <see cref="MatchNews"/>, as one team may know it. Every pit; only this team's own half of the jungle
    /// (the bots read no other, and an enemy timer on the wire would be a gift to a modified client); every Bulwark
    /// standing or not; Claimants alive, what both teams have of the great monsters; when the Crown appears and who holds it. Where the
    /// Crown lies and who wears it travel in the snapshot's state already. Fixed arrays: nothing allocated.
    /// </summary>
    public sealed class PublicNews
    {
        private readonly TimerView[] _pits = new TimerView[MatchNews.MaxPits];
        private readonly TimerView[] _camps = new TimerView[MatchNews.MaxCamps];
        private readonly bool[] _standing = new bool[MatchNews.MaxBulwarks];
        private readonly int[] _alive = new int[3];
        private readonly bool[] _knight = new bool[3];
        private readonly long[] _knightBack = new long[3];
        private readonly BoonNews[] _boons = { new BoonNews(), new BoonNews(), new BoonNews() };

        public int PitCount { get; private set; }
        public ref readonly TimerView Pit(int index) => ref _pits[Check(index, PitCount)];
        /// <summary>This team's own camps, in the order <see cref="MatchNews"/> lists camps.</summary>
        public int CampCount { get; private set; }
        public ref readonly TimerView Camp(int index) => ref _camps[Check(index, CampCount)];
        /// <summary>Both teams' Bulwarks, in the order <see cref="MatchNews"/> lists them.</summary>
        public int BulwarkCount { get; private set; }
        public bool Standing(int index) => _standing[Check(index, BulwarkCount)];
        public int Alive(TeamId team) => _alive[(int)team];
        /// <summary>As <see cref="MatchNews"/> has them.</summary>
        public bool KnightStands(TeamId team) => _knight[(int)team];
        public long KnightBackAt(TeamId team) => _knightBack[(int)team];
        public BoonNews Boons(TeamId team) => _boons[(int)team];
        public bool HasCrown { get; private set; }
        /// <summary>When the Crown appears; 0 without a Crown.</summary>
        public long CrownSpawnTick { get; private set; }
        public TeamId CrownHolder { get; private set; }
        /// <summary>This is a practice match, and how it is set (<see cref="Sim.Setup.PracticeGround"/>).</summary>
        public bool IsPractice { get; private set; }
        public bool NoCooldowns { get; private set; }
        public bool HasLevies { get; private set; }

        private static int Check(int index, int count) =>
            (uint)index < (uint)count ? index : throw new ArgumentOutOfRangeException(nameof(index));

        /// <summary>Takes what <paramref name="news"/> (just updated from the world) tells <paramref name="team"/>.</summary>
        internal void Capture(MatchNews news, TeamId team)
        {
            PitCount = news.PitCount;
            for (int i = 0; i < PitCount; i++)
            {
                MonsterPit p = news.Pit(i);
                _pits[i] = new TimerView { Up = p.Up, NextSpawnTick = Tick(p.NextSpawnTick), Monster = p.Monster, Which = p.Which, IsElder = p.IsElder }; // no monster while down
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
                _boons[t].CopyFrom(news.Boons((TeamId)t));
                (_knight[t], _knightBack[t]) = (news.KnightStands((TeamId)t), Tick(news.KnightBackAt((TeamId)t)));
            }
            HasCrown = news.HasCrown;
            CrownSpawnTick = HasCrown ? Tick(news.CrownSpawnTick) : 0;
            CrownHolder = HasCrown ? news.CrownHolder : TeamId.Neutral;
        }

        internal void Capture(Sim.Setup.PracticeGround? practice) =>
            (IsPractice, NoCooldowns, HasLevies) = (practice != null, practice?.NoCooldowns ?? false, practice?.HasLevies ?? false);

        /// <summary>A tick as the wire carries it (a match never comes near the bound).</summary>
        private static long Tick(long tick) => Math.Min(uint.MaxValue, tick); // never negative

        internal void Write(BitWriter w)
        {
            w.WriteBool(IsPractice);
            if (IsPractice) w.WriteBool(NoCooldowns);
            if (IsPractice) w.WriteBool(HasLevies);
            w.WriteRanged(PitCount, 0, MatchNews.MaxPits);
            for (int i = 0; i < PitCount; i++)
            {
                WriteTimer(w, in _pits[i]);
                w.WriteRanged(_pits[i].Which, 0, Limits.MostKinds - 1);
                w.WriteBool(_pits[i].IsElder);
                if (_pits[i].Up) Snapshot.WriteOptionalId(w, _pits[i].Monster);
            }
            w.WriteRanged(CampCount, 0, MatchNews.MaxCamps);
            for (int i = 0; i < CampCount; i++) WriteTimer(w, in _camps[i]);
            w.WriteRanged(BulwarkCount, 0, MatchNews.MaxBulwarks);
            for (int i = 0; i < BulwarkCount; i++) w.WriteBool(_standing[i]);
            for (int t = 1; t <= 2; t++)
            {
                w.WriteRanged(_alive[t], 0, Snapshot.MaxClaimants);
                WriteBoons(w, _boons[t]);
                w.WriteBool(_knight[t]);
                if (!_knight[t]) w.WriteVarUInt((uint)_knightBack[t]);
            }
            w.WriteBool(HasCrown);
            if (!HasCrown) return;
            w.WriteVarUInt((uint)CrownSpawnTick);
            w.WriteRanged((int)CrownHolder, 0, 2);
        }

        private static void WriteBoons(BitWriter w, BoonNews b)
        {
            w.WriteRanged(b.Gaolers, 0, Limits.MostCounted);
            for (int k = 0; k < Limits.MostKinds; k++)
            {
                w.WriteBool(b.Hounds(k) > 0);
                if (b.Hounds(k) > 0) w.WriteRanged(b.Hounds(k), 0, Limits.MostCounted);
                w.WriteBool(b.Until(k) > 0);
                if (b.Until(k) > 0) w.WriteVarUInt((uint)Tick(b.Until(k)));
            }
        }

        private static void ReadBoons(BitReader r, BoonNews b)
        {
            b.SetGaolers(r.ReadRanged(0, Limits.MostCounted));
            for (int k = 0; k < Limits.MostKinds; k++)
            {
                int hounds = r.ReadBool() ? r.ReadRanged(0, Limits.MostCounted) : 0;
                b.Set(k, hounds, r.ReadBool() ? r.ReadVarUInt() : 0);
            }
        }

        private static void WriteTimer(BitWriter w, in TimerView v)
        {
            w.WriteBool(v.Up);
            w.WriteVarUInt((uint)v.NextSpawnTick);
        }

        /// <summary>Reads what <see cref="Write"/> wrote; on a malformed message the reader turns bad, and the caller keeps nothing.</summary>
        internal void Read(BitReader r)
        {
            IsPractice = r.ReadBool();
            NoCooldowns = IsPractice && r.ReadBool();
            HasLevies = IsPractice && r.ReadBool();
            PitCount = r.ReadRanged(0, MatchNews.MaxPits);
            for (int i = 0; i < PitCount; i++)
            {
                ReadTimer(r, ref _pits[i]);
                _pits[i].Which = r.ReadRanged(0, Limits.MostKinds - 1);
                _pits[i].IsElder = r.ReadBool();
                _pits[i].Monster = _pits[i].Up ? Snapshot.ReadOptionalId(r) : UnitId.None;
            }
            CampCount = r.ReadRanged(0, MatchNews.MaxCamps);
            for (int i = 0; i < CampCount; i++) ReadTimer(r, ref _camps[i]); // a camp's monster is never set: always none
            BulwarkCount = r.ReadRanged(0, MatchNews.MaxBulwarks);
            for (int i = 0; i < BulwarkCount; i++) _standing[i] = r.ReadBool();
            for (int t = 1; t <= 2; t++)
            {
                _alive[t] = r.ReadRanged(0, Snapshot.MaxClaimants);
                ReadBoons(r, _boons[t]);
                _knight[t] = r.ReadBool();
                _knightBack[t] = _knight[t] ? 0 : r.ReadVarUInt();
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
            if (IsPractice != other.IsPractice || NoCooldowns != other.NoCooldowns || HasLevies != other.HasLevies) return false;
            if (PitCount != other.PitCount || CampCount != other.CampCount || BulwarkCount != other.BulwarkCount ||
                HasCrown != other.HasCrown || CrownSpawnTick != other.CrownSpawnTick || CrownHolder != other.CrownHolder) return false;
            for (int i = 0; i < PitCount; i++)
                if (!TimerEquals(in _pits[i], in other._pits[i])) return false;
            for (int i = 0; i < CampCount; i++)
                if (!TimerEquals(in _camps[i], in other._camps[i])) return false;
            for (int i = 0; i < BulwarkCount; i++)
                if (_standing[i] != other._standing[i]) return false;
            for (int t = 1; t <= 2; t++)
                if (_alive[t] != other._alive[t] || _knight[t] != other._knight[t] || _knightBack[t] != other._knightBack[t] || !_boons[t].ContentEquals(other._boons[t])) return false;
            return true;
        }

        private static bool TimerEquals(in TimerView a, in TimerView b) =>
            a.Up == b.Up && a.NextSpawnTick == b.NextSpawnTick && a.Monster == b.Monster && a.Which == b.Which && a.IsElder == b.IsElder;

        internal void CopyFrom(PublicNews other)
        {
            (IsPractice, NoCooldowns, HasLevies) = (other.IsPractice, other.NoCooldowns, other.HasLevies);
            PitCount = other.PitCount;
            Array.Copy(other._pits, _pits, PitCount);
            CampCount = other.CampCount;
            Array.Copy(other._camps, _camps, CampCount);
            BulwarkCount = other.BulwarkCount;
            Array.Copy(other._standing, _standing, BulwarkCount);
            Array.Copy(other._alive, _alive, _alive.Length);
            Array.Copy(other._knight, _knight, _knight.Length);
            Array.Copy(other._knightBack, _knightBack, _knightBack.Length);
            for (int t = 1; t <= 2; t++) _boons[t].CopyFrom(other._boons[t]);
            HasCrown = other.HasCrown;
            CrownSpawnTick = other.CrownSpawnTick;
            CrownHolder = other.CrownHolder;
        }
    }
}
