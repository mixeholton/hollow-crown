using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>What one of the team has just pointed out to the others (<see cref="TeamPings"/>).</summary>
    public struct PingView
    {
        public UnitId Unit;
        public PingKind Kind;
        public uint Tick;
        public Vec2 At;
    }

    /// <summary>
    /// The team's pings (protocol 31), the last of each player for <see cref="PingTicks"/>: the other side never hears of
    /// them. Sent whole when one comes or goes, else a bit.
    /// </summary>
    public sealed partial class Snapshot
    {
        public const int MaxPings = 5;
        public const int PingTicks = 5 * SimInfo.TicksPerSecond;

        private readonly PingView[] _pings = new PingView[MaxPings];
        private int _readPingCount;

        public int PingCount { get; private set; }
        public ref readonly PingView Ping(int index)
        {
            if ((uint)index >= (uint)PingCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _pings[index];
        }

        private void CapturePings(TeamPings pings, TeamId team, long tick)
        {
            PingCount = 0;
            for (int seat = 0; seat < pings.Count && PingCount < MaxPings; seat++)
            {
                ref readonly TeamPing p = ref pings[seat];
                if (p.Team != team || p.Tick == 0 || tick - p.Tick >= PingTicks) continue;
                _pings[PingCount++] = new PingView { Unit = p.Unit, Kind = p.Kind, Tick = (uint)p.Tick, At = Quantize.Point(p.At) };
            }
        }

        private void WritePings(BitWriter w)
        {
            w.WriteRanged(PingCount, 0, MaxPings);
            for (int i = 0; i < PingCount; i++)
            {
                WriteId(w, _pings[i].Unit);
                w.WriteRanged((int)_pings[i].Kind, 0, (int)PingKind.Danger);
                w.WriteRanged((int)(Tick - _pings[i].Tick), 0, PingTicks - 1);
                WritePoint(w, _pings[i].At);
            }
        }

        private bool ReadPings(BitReader r, uint tick)
        {
            _readPingCount = r.ReadRanged(0, MaxPings);
            for (int i = 0; i < _readPingCount; i++)
            {
                ref PingView p = ref _pings[i];
                p.Unit = ReadId(r);
                p.Kind = (PingKind)r.ReadRanged(0, (int)PingKind.Danger);
                uint age = (uint)r.ReadRanged(0, PingTicks - 1);
                p.At = ReadPoint(r);
                if (r.IsBad || age >= tick) return false;
                p.Tick = tick - age;
            }
            return !r.IsBad;
        }

        private void KeepPings(Snapshot baseline)
        {
            _readPingCount = baseline.PingCount;
            Array.Copy(baseline._pings, _pings, baseline.PingCount);
        }

        private bool SamePings(Snapshot other)
        {
            if (PingCount != other.PingCount) return false;
            for (int i = 0; i < PingCount; i++)
            {
                ref readonly PingView a = ref _pings[i], b = ref other._pings[i];
                if (a.Unit != b.Unit || a.Kind != b.Kind || a.Tick != b.Tick || a.At != b.At) return false;
            }
            return true;
        }
    }
}
