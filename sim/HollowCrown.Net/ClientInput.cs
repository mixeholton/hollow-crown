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
        /// <summary>Server to client, reliable: who sits where and has chosen whom, before the match is made.</summary>
        Choosing = 7,
        /// <summary>Client to server, reliable: whom I want to play.</summary>
        Choice = 8,
        /// <summary>Client to server, reliable: the free seat I want instead of mine, before the match is made.</summary>
        SeatWish = 9,
        /// <summary>Server to client, reliable, after the last snapshot: the match's replay (<see cref="Net.Recording"/>).</summary>
        Recording = 10,
        /// <summary>Server to client, reliable, to whoever fell: what felled it (<see cref="Net.DeathRecap"/>).</summary>
        DeathRecap = 11,
        /// <summary>Server to client, reliable, after the last snapshot: what everybody did (<see cref="Net.MatchReport"/>).</summary>
        MatchReport = 12,
        /// <summary>Server to client, reliable: what the players in the seats are called (<see cref="Net.SeatNames"/>).</summary>
        SeatNames = 13,
    }

    /// <summary>
    /// A client's message to the server, sent unreliably every client frame (docs/BLUEPRINT.md §3): the newest
    /// snapshot tick it has (the base for the next delta), and the input frames the server has not yet acknowledged.
    /// A frame is the commands issued in one client frame, numbered by a 16-bit sequence that counts only frames
    /// with commands; the frames in a message are consecutive and end at <see cref="Sequence"/>. Each frame is
    /// repeated in every message until a snapshot says the server took it, so a lost message costs nothing and no
    /// input waits behind another's resend. One instance is reused, so sending and receiving never allocate.
    /// </summary>
    public sealed class ClientInput
    {
        /// <summary>Frames per message: half a second of unacknowledged frames at 30 a second.</summary>
        public const int MaxFrames = 16;
        /// <summary>Commands in one frame. At 30+ frames a second, more than this is not a person clicking.</summary>
        public const int MaxCommandsPerFrame = 16;
        /// <summary>Commands in one message, across its frames.</summary>
        public const int MaxCommands = 32;
        /// <summary>Largest encoded size; a receive buffer of this many bytes takes any valid message.</summary>
        public const int MaxBytes = (8 + 40 + 5 + 16 + MaxFrames * 5 + MaxCommands * CommandCodec.MaxBits + 7) / 8;

        private readonly Command[] _commands = new Command[MaxCommands];
        private readonly int[] _frameEnd = new int[MaxFrames];

        /// <summary>The sequence of the last frame (the frames before it are one less each).</summary>
        public ushort Sequence { get; set; }
        /// <summary>The newest snapshot tick this client has received, or 0 for none yet.</summary>
        public uint AckedSnapshotTick { get; set; }
        public int FrameCount { get; private set; }
        /// <summary>Commands in all frames.</summary>
        public int Count { get; private set; }

        public ref readonly Command this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _commands[index];
            }
        }

        /// <summary>The sequence of frame <paramref name="frame"/>.</summary>
        public ushort FrameSequence(int frame)
        {
            if ((uint)frame >= (uint)FrameCount) throw new ArgumentOutOfRangeException(nameof(frame));
            return (ushort)(Sequence - (FrameCount - 1 - frame));
        }

        /// <summary>The index of frame <paramref name="frame"/>'s first command.</summary>
        public int FrameStart(int frame)
        {
            if ((uint)frame >= (uint)FrameCount) throw new ArgumentOutOfRangeException(nameof(frame));
            return frame == 0 ? 0 : _frameEnd[frame - 1];
        }

        public int FrameLength(int frame) => _frameEnd[frame] - FrameStart(frame);

        public void Clear() => FrameCount = Count = 0;

        /// <summary>Starts the next frame. False when the message holds <see cref="MaxFrames"/> already.</summary>
        public bool BeginFrame()
        {
            if (FrameCount == MaxFrames) return false;
            _frameEnd[FrameCount++] = Count;
            return true;
        }

        /// <summary>
        /// Adds a command to the last frame (to a first one if there is none). False when that frame or the message
        /// is full; the command waits for another.
        /// </summary>
        public bool TryAdd(in Command command)
        {
            if (FrameCount == 0) BeginFrame();
            if (Count == MaxCommands || FrameLength(FrameCount - 1) == MaxCommandsPerFrame) return false;
            _commands[Count++] = command;
            _frameEnd[FrameCount - 1] = Count;
            return true;
        }

        /// <summary>Encodes the message; false if it did not fit the writer's buffer. Every frame must hold a command.</summary>
        public bool Write(BitWriter writer)
        {
            for (int f = 0; f < FrameCount; f++)
                if (FrameLength(f) == 0) throw new InvalidOperationException($"frame {f} holds no command");
            writer.WriteBits((uint)MessageType.ClientInput, 8);
            writer.WriteVarUInt(AckedSnapshotTick);
            writer.WriteRanged(FrameCount, 0, MaxFrames);
            if (FrameCount > 0) writer.WriteBits(Sequence, 16);
            for (int f = 0; f < FrameCount; f++)
            {
                int start = FrameStart(f), length = FrameLength(f);
                writer.WriteRanged(length, 1, MaxCommandsPerFrame);
                for (int i = start; i < start + length; i++) CommandCodec.Write(writer, in _commands[i]);
            }
            return !writer.Overflowed;
        }

        /// <summary>
        /// Decodes a message from the client that owns <paramref name="sender"/>, every command an order for that unit.
        /// False, with no frames kept, on anything malformed: wrong type, cut short, out of range, more than
        /// <see cref="MaxCommands"/> commands, or bytes left over. Never throws on bad input.
        /// </summary>
        public bool TryRead(BitReader reader, UnitId sender)
        {
            Count = FrameCount = 0;
            if (reader.ReadBits(8) != (uint)MessageType.ClientInput) return false;
            uint acked = reader.ReadVarUInt();
            int frames = reader.ReadRanged(0, MaxFrames);
            ushort sequence = frames > 0 ? (ushort)reader.ReadBits(16) : (ushort)0;
            if (reader.IsBad) return false;
            int count = 0;
            for (int f = 0; f < frames; f++)
            {
                int length = reader.ReadRanged(1, MaxCommandsPerFrame);
                if (reader.IsBad || count + length > MaxCommands) return false;
                for (int i = 0; i < length; i++)
                    if (!CommandCodec.TryRead(reader, sender, out _commands[count++])) return false;
                _frameEnd[f] = count;
            }
            // Only the last byte's zero padding may remain.
            if (reader.BitsLeft >= 8 || reader.ReadBits(reader.BitsLeft) != 0) return false;
            Sequence = sequence;
            AckedSnapshotTick = acked;
            FrameCount = frames;
            Count = count;
            return true;
        }
    }
}
