using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>One Levy, monster or likeness that came to its end where the team saw it (<see cref="FallenLog"/>).</summary>
    public struct FallenView
    {
        /// <summary>The first snapshot tick without it.</summary>
        public uint Tick;
        public UnitId Id;
    }

    /// <summary>
    /// Who fell just now (protocol 19): told as strikes are, in every snapshot of <see cref="FallenTicks"/>, and in a delta
    /// only until it is acknowledged. A unit gone from the snapshots and not named here is out of sight, not dead.
    /// </summary>
    public sealed partial class Snapshot
    {
        /// <summary>Told at once; with more, the latest.</summary>
        public const int MaxFallen = 63;
        /// <summary>So a client that missed eleven snapshots in a row still hears of it.</summary>
        public const int FallenTicks = 12;

        private readonly FallenView[] _fallen = new FallenView[MaxFallen];
        private int _readFallenCount;

        /// <summary>Who fell in the last <see cref="FallenTicks"/>, oldest first.</summary>
        public int FallenCount { get; private set; }
        public ref readonly FallenView Fallen(int index)
        {
            if ((uint)index >= (uint)FallenCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _fallen[index];
        }

        /// <summary>
        /// Whether <paramref name="id"/>, last seen at <paramref name="seenAt"/>, is among them. One that was seen after its fall
        /// did not fall: a likeness called soon after another broke may go by that one's id.
        /// </summary>
        public bool Fell(UnitId id, uint seenAt)
        {
            for (int i = 0; i < FallenCount; i++) if (_fallen[i].Id == id && _fallen[i].Tick > seenAt) return true;
            return false;
        }

        private void CaptureFallen(FallenLog log, TeamId team, long tick)
        {
            int first = log.Count, count = 0;
            while (first > 0 && count < MaxFallen && log[first - 1].Tick > tick - FallenTicks)
                if (log[--first].SeenBy(team)) count++;
            FallenCount = 0;
            for (int i = first; i < log.Count; i++)
                if (log[i].SeenBy(team)) _fallen[FallenCount++] = new FallenView { Tick = (uint)log[i].Tick, Id = log[i].IdFor(team) };
        }

        private void WriteFallen(BitWriter w, int first)
        {
            w.WriteVarBits((uint)(FallenCount - first), GapBits);
            for (int i = first; i < FallenCount; i++)
            {
                w.WriteRanged((int)(Tick - _fallen[i].Tick), 0, FallenTicks - 1);
                WriteId(w, _fallen[i].Id);
            }
        }

        /// <summary>Reads the fallen after the <see cref="_readFallenCount"/> there are: each no older than the one before it.</summary>
        private bool ReadFallen(BitReader r, uint tick)
        {
            uint count = r.ReadVarBits(GapBits);
            if (r.IsBad || count > MaxFallen - _readFallenCount) return false;
            for (uint i = 0; i < count; i++)
            {
                uint age = (uint)r.ReadRanged(0, FallenTicks - 1);
                UnitId id = ReadId(r);
                if (r.IsBad || age > tick) return false;
                if (_readFallenCount > 0 && _fallen[_readFallenCount - 1].Tick > tick - age) return false;
                _fallen[_readFallenCount++] = new FallenView { Tick = tick - age, Id = id };
            }
            return true;
        }

        /// <summary>The baseline's that are still told, then the new ones; all of them if that is not what there is.</summary>
        private void WriteFallenChanges(BitWriter w, Snapshot baseline)
        {
            int kept = KeptFallen(baseline);
            w.WriteBool(kept != FallenCount);
            if (kept == FallenCount) return;
            w.WriteBool(kept < 0);
            WriteFallen(w, Math.Max(0, kept));
        }

        private bool ReadFallenChanges(BitReader r, Snapshot baseline, uint tick)
        {
            _readFallenCount = 0;
            bool changed = r.ReadBool();
            if (!changed || !r.ReadBool())
                for (int i = 0; i < baseline.FallenCount; i++)
                    if (tick - baseline._fallen[i].Tick < FallenTicks) _fallen[_readFallenCount++] = baseline._fallen[i];
            return !changed || ReadFallen(r, tick);
        }

        private int KeptFallen(Snapshot baseline)
        {
            int kept = 0;
            for (int i = 0; i < baseline.FallenCount; i++)
            {
                if (Tick - baseline._fallen[i].Tick >= FallenTicks) continue;
                if (kept >= FallenCount || !FallenEquals(in _fallen[kept], in baseline._fallen[i])) return -1;
                kept++;
            }
            return kept;
        }

        private bool SameFallen(Snapshot other)
        {
            if (FallenCount != other.FallenCount) return false;
            for (int i = 0; i < FallenCount; i++) if (!FallenEquals(in _fallen[i], in other._fallen[i])) return false;
            return true;
        }

        private static bool FallenEquals(in FallenView a, in FallenView b) => a.Tick == b.Tick && a.Id == b.Id;
    }
}
