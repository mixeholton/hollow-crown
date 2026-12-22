using System;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>A unit as the view draws it at the render time: between two snapshots, or held at the last one.</summary>
    public struct InterpolatedUnit
    {
        public UnitId Id;
        /// <summary>Its place in <see cref="SnapshotInterpolator.From"/>: everything but place and facing is read there.</summary>
        public int Index;
        public Vec2 Position;
        /// <summary>Radians in [0, 2π), counter-clockwise from +X, turned the short way round between the two snapshots.</summary>
        public float Facing;
        /// <summary>Moved too far for a step (recall, respawn): drawn at the old place until the new snapshot, then there.</summary>
        public bool Snapped;
    }

    /// <summary>
    /// Snapshot interpolation (docs/BLUEPRINT.md §2 View, §3): the view draws every unit at a render time a little
    /// behind the newest snapshot, between the two snapshots around it, so 30 Hz updates move smoothly at any frame
    /// rate and a lost snapshot is bridged by the next. The units are those of the older snapshot: one seen only in
    /// the newer appears when the render time reaches it; one gone from the newer stays at its last place until then.
    /// Past the newest snapshot everything holds there (<see cref="Starved"/>): no extrapolation, so nothing is ever
    /// drawn where the server did not put it. With nothing kept from before the render time (the start, or back after a
    /// lost connection) everything stands at the first snapshot after it until the render time is there.
    /// No allocation after construction.
    /// </summary>
    public sealed class SnapshotInterpolator
    {
        /// <summary>
        /// A unit that moved further than this per tick between its two snapshots jumped (recall, respawn) rather than
        /// walked: the fastest walk is about 0.2 m a tick and the fastest dash 0.67 m (20 m/s).
        /// </summary>
        public const float SnapMetresPerTick = 1.5f;

        private const float AngleStep = (float)(2 * Math.PI / (1 << Quantize.AngleBits));

        private readonly InterpolatedUnit[] _units = new InterpolatedUnit[Snapshot.MaxUnits];
        /// <summary>By unit index: its place in the newer snapshot + 1, or 0; cleared after each update.</summary>
        private readonly int[] _inTo = new int[Snapshot.MaxUnits];

        /// <summary>The snapshot at or before the render time, the first after it when there is none, or null with nothing to draw.</summary>
        public Snapshot? From { get; private set; }
        /// <summary>The first kept snapshot after both, or null while units hold at <see cref="From"/>.</summary>
        public Snapshot? To { get; private set; }
        /// <summary>How far from <see cref="From"/> to <see cref="To"/> the render time is, 0 to 1 (0 without To).</summary>
        public float Alpha { get; private set; }
        /// <summary>The render time is past the newest snapshot: units hold.</summary>
        public bool Starved { get; private set; }
        /// <summary>The moment drawn, in ticks; never past the newest snapshot, whose world is all that is known.</summary>
        public double RenderTick { get; private set; }
        public int Count { get; private set; }

        public ref readonly InterpolatedUnit this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _units[index];
            }
        }

        /// <summary>
        /// The units at <paramref name="renderTick"/> (fractional ticks) from the snapshots kept in
        /// <paramref name="history"/>, the newest of which is <paramref name="latestTick"/>. False, with nothing to
        /// draw, before the first snapshot, and when the render time fell out of the history (the clock is then far
        /// behind and should be reset).
        /// </summary>
        public bool Update(SnapshotHistory history, uint latestTick, double renderTick)
        {
            Count = 0;
            From = To = null;
            Alpha = 0f;
            Starved = false;
            RenderTick = 0;
            if (!history.TryGet(latestTick, out Snapshot latest)) return false;
            RenderTick = Math.Min(Math.Max(0, renderTick), latestTick);
            if (renderTick >= latestTick)
            {
                From = latest;
                Starved = renderTick > latestTick;
            }
            else
            {
                if (renderTick < 0) renderTick = 0; // a cast of a negative double to uint is 0 on .NET 9+, not on Mono
                uint floor = (uint)Math.Floor(renderTick);
                uint oldest = latestTick >= (uint)history.Capacity ? latestTick - (uint)history.Capacity + 1 : 0;
                if (floor < oldest) return false;
                for (uint t = floor; From == null; t--)
                {
                    if (history.TryGet(t, out Snapshot s)) From = s;
                    if (t == oldest) break;
                }
                Snapshot next = latest;
                for (uint t = floor + 1; t < latestTick; t++)
                    if (history.TryGet(t, out Snapshot s)) { next = s; break; }
                if (From == null) From = next;
                else
                {
                    To = next;
                    Alpha = (float)((renderTick - From.Tick) / (next.Tick - From.Tick));
                }
            }
            Fill();
            return true;
        }

        private void Fill()
        {
            Snapshot from = From!, to = To!;
            if (To != null)
                for (int i = 0; i < to.Count; i++) _inTo[to[i].Id.Index] = i + 1;
            float gap = To == null ? 0 : to.Tick - from.Tick;
            for (int i = 0; i < from.Count; i++)
            {
                ref readonly UnitView a = ref from[i];
                ref InterpolatedUnit u = ref _units[Count++];
                u.Id = a.Id;
                u.Index = i;
                u.Snapped = false;
                u.Position = a.Position;
                u.Facing = a.Facing * AngleStep;
                if (To == null) continue;
                int j = _inTo[a.Id.Index] - 1;
                if (j < 0) continue;
                ref readonly UnitView b = ref to[j];
                if (b.Id != a.Id) continue; // the slot went to a new unit
                if (Vec2.DistanceSquared(a.Position, b.Position) > SnapMetresPerTick * SnapMetresPerTick * gap * gap)
                {
                    u.Snapped = true;
                    continue;
                }
                u.Position = new Vec2(a.Position.X + (b.Position.X - a.Position.X) * Alpha, a.Position.Y + (b.Position.Y - a.Position.Y) * Alpha);
                int turn = (b.Facing - a.Facing) & ((1 << Quantize.AngleBits) - 1);
                if (turn >= 1 << (Quantize.AngleBits - 1)) turn -= 1 << Quantize.AngleBits;
                float steps = a.Facing + turn * Alpha;
                if (steps < 0f) steps += 1 << Quantize.AngleBits;
                else if (steps >= 1 << Quantize.AngleBits) steps -= 1 << Quantize.AngleBits;
                u.Facing = steps * AngleStep;
            }
            if (To != null)
                for (int i = 0; i < to.Count; i++) _inTo[to[i].Id.Index] = 0;
        }
    }
}
