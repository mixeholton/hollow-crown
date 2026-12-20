using System;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>What a client's first byte says the rest of the message is.</summary>
    public enum MessageType : byte
    {
        None = 0,
        ClientInput = 1,
        Snapshot = 2,
        /// <summary>A snapshot as changes from one the client acknowledged.</summary>
        Delta = 3,
        /// <summary>Client to server, reliable: who I am and which seat I want.</summary>
        Hello = 4,
        /// <summary>Server to client, reliable: the seat is yours.</summary>
        Welcome = 5,
        /// <summary>Server to client, reliable: no seat, and why. The server then disconnects.</summary>
        Refusal = 6,
    }

    /// <summary>
    /// A client's message to the server, sent every client frame: a sequence number, the newest snapshot tick it has
    /// (the base for the next delta), and the commands issued since the last message. One instance is reused, so
    /// sending and receiving never allocate.
    /// </summary>
    public sealed class ClientInput
    {
        /// <summary>Commands per message. At 30+ messages a second, more than this is not a person clicking.</summary>
        public const int MaxCommands = 16;
        /// <summary>Largest encoded size; a receive buffer of this many bytes takes any valid message.</summary>
        public const int MaxBytes = (8 + 16 + 40 + 5 + MaxCommands * CommandCodec.MaxBits + 7) / 8;

        private readonly Command[] _commands = new Command[MaxCommands];

        public ushort Sequence { get; set; }
        /// <summary>The newest snapshot tick this client has received, or 0 for none yet.</summary>
        public uint AckedSnapshotTick { get; set; }
        public int Count { get; private set; }

        public ref readonly Command this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _commands[index];
            }
        }

        public void Clear() => Count = 0;

        /// <summary>False when the message is full; the command waits for the next one.</summary>
        public bool TryAdd(in Command command)
        {
            if (Count == MaxCommands) return false;
            _commands[Count++] = command;
            return true;
        }

        /// <summary>Encodes the message; false if it did not fit the writer's buffer.</summary>
        public bool Write(BitWriter writer)
        {
            writer.WriteBits((uint)MessageType.ClientInput, 8);
            writer.WriteBits(Sequence, 16);
            writer.WriteVarUInt(AckedSnapshotTick);
            writer.WriteRanged(Count, 0, MaxCommands);
            for (int i = 0; i < Count; i++) CommandCodec.Write(writer, in _commands[i]);
            return !writer.Overflowed;
        }

        /// <summary>
        /// Decodes a message from the client that owns <paramref name="sender"/>, every command an order for that unit.
        /// False, with no commands kept, on anything malformed: wrong type, cut short, out of range, or bytes left over.
        /// Never throws on bad input.
        /// </summary>
        public bool TryRead(BitReader reader, UnitId sender)
        {
            Count = 0;
            if (reader.ReadBits(8) != (uint)MessageType.ClientInput) return false;
            ushort sequence = (ushort)reader.ReadBits(16);
            uint acked = reader.ReadVarUInt();
            int count = reader.ReadRanged(0, MaxCommands);
            if (reader.IsBad) return false;
            for (int i = 0; i < count; i++)
            {
                if (!CommandCodec.TryRead(reader, sender, out _commands[i])) return false;
            }
            // Only the last byte's zero padding may remain.
            if (reader.BitsLeft >= 8 || reader.ReadBits(reader.BitsLeft) != 0) return false;
            Sequence = sequence;
            AckedSnapshotTick = acked;
            Count = count;
            return true;
        }
    }
}
