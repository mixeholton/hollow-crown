using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>
    /// The last few dozen snapshots of one team, kept on both ends: the server encodes each new one against the newest
    /// one the client acknowledged, and the client decodes it against its own copy of that one (docs/BLUEPRINT.md §3).
    /// A ring of reused instances: no allocation after construction.
    /// </summary>
    public sealed class SnapshotHistory
    {
        /// <summary>Two seconds at 30 Hz. An acknowledgement older than this gets a full snapshot.</summary>
        public const int DefaultCapacity = 64;

        private readonly Snapshot[] _ring;
        private readonly BitReader _peek = new BitReader(Array.Empty<byte>(), 0);
        /// <summary>Messages are decoded here and swapped into the ring only when good, so a bad one destroys nothing.</summary>
        private Snapshot _spare = new Snapshot();

        public SnapshotHistory(int capacity = DefaultCapacity)
        {
            if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
            _ring = new Snapshot[capacity];
            for (int i = 0; i < capacity; i++) _ring[i] = new Snapshot();
        }

        public int Capacity => _ring.Length;

        /// <summary>The snapshot of <paramref name="tick"/>, if it is still kept and whole.</summary>
        public bool TryGet(uint tick, out Snapshot snapshot)
        {
            snapshot = _ring[tick % (uint)_ring.Length];
            return snapshot.IsValid && snapshot.Tick == tick;
        }

        /// <summary>Server: takes <paramref name="team"/>'s view of the world now into the ring and returns it.</summary>
        public Snapshot Capture(World world, TeamId team, WireContent content)
        {
            Snapshot s = _ring[(uint)world.Tick % (uint)_ring.Length];
            s.Capture(world, team, content);
            return s;
        }

        /// <summary>
        /// Server: writes the snapshot of <paramref name="tick"/> as a delta against <paramref name="ackedTick"/> when
        /// that one is still kept, else in full, carrying <paramref name="inputAck"/> (the last input frame taken
        /// from that client). False if it did not fit the writer's buffer.
        /// </summary>
        public bool Write(BitWriter writer, uint tick, uint ackedTick, out bool delta, ushort inputAck = 0)
        {
            if (!TryGet(tick, out Snapshot now)) throw new InvalidOperationException($"no snapshot of tick {tick} is kept");
            now.InputAck = inputAck;
            delta = ackedTick < tick && tick - ackedTick < (uint)_ring.Length && TryGet(ackedTick, out _);
            if (!delta) return now.Write(writer);
            TryGet(ackedTick, out Snapshot baseline);
            return now.WriteDelta(writer, baseline);
        }

        /// <summary>
        /// Client: decodes a full or delta snapshot and keeps it. False, with everything kept as it was, if the message
        /// is malformed, arrived late (its place in the ring already holds the same or a newer tick: packets reorder)
        /// or its baseline is no longer here (the client then waits for a full one, which the server sends
        /// once acknowledgements stop arriving). Never throws on bad input.
        /// </summary>
        public bool TryReceive(byte[] buffer, int byteCount, WireContent content, out Snapshot? snapshot)
        {
            snapshot = null;
            if (buffer == null || byteCount < 0 || byteCount > buffer.Length) return false;
            _peek.Reset(buffer, byteCount);
            uint type = _peek.ReadBits(8);
            uint tick = _peek.ReadVarUInt();
            if (_peek.IsBad) return false;
            bool ok;
            if (type == (uint)MessageType.Snapshot)
            {
                _peek.Reset(buffer, byteCount);
                ok = _spare.TryRead(_peek, content);
            }
            else if (type == (uint)MessageType.Delta)
            {
                uint gap = _peek.ReadVarUInt();
                if (_peek.IsBad || gap == 0 || gap >= (uint)_ring.Length || gap > tick) return false;
                if (!TryGet(tick - gap, out Snapshot baseline)) return false;
                _peek.Reset(buffer, byteCount);
                ok = _spare.TryReadDelta(_peek, baseline, content);
            }
            else return false;
            if (!ok) return false;
            int slot = (int)(tick % (uint)_ring.Length);
            if (_ring[slot].IsValid && _ring[slot].Tick >= tick) return false; // late or repeated: keep the newer one
            snapshot = _spare;
            _spare = _ring[slot];
            _ring[slot] = snapshot;
            return true;
        }
    }
}
