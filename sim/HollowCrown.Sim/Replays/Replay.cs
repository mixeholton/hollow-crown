using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Replays
{
    /// <summary>One recorded command and the tick it was applied on.</summary>
    public readonly struct ReplayCommand
    {
        public readonly long Tick;
        public readonly Command Command;

        public ReplayCommand(long tick, in Command command)
        {
            Tick = tick;
            Command = command;
        }
    }

    /// <summary>
    /// A recorded match (docs/BLUEPRINT.md §4 Replays, §10 golden replays): the content it was played with, the match
    /// setup, every command with its tick, and the state hash every <see cref="CheckpointTicks"/> ticks and at the end.
    /// Replaying the commands on the same build and content gives the same hashes; the first checkpoint that differs
    /// says within 10 s when a match went another way. Bots are not part of it: they only ever sent commands.
    /// </summary>
    public sealed class Replay
    {
        /// <summary>Bump when the file layout changes; old files are then refused, not misread.</summary>
        public const int FormatVersion = 2;
        /// <summary>Format 1 said nothing of bodies: every order in it is for all there are.</summary>
        public const int OldestFormat = 1;
        public const int DefaultCheckpointTicks = 10 * SimInfo.TicksPerSecond;
        private const int MaxNames = 64;
        private static readonly byte[] Magic = { (byte)'H', (byte)'C', (byte)'R', (byte)'P' };

        public ulong ContentFingerprint { get; set; }
        public ulong Seed { get; set; }
        public string[] Team1 { get; set; } = Array.Empty<string>();
        public string[] Team2 { get; set; } = Array.Empty<string>();
        /// <summary>Free text for whoever made it, such as the command line that recorded it (so it can be recorded again).</summary>
        public string Note { get; set; } = "";
        public int CheckpointTicks { get; set; } = DefaultCheckpointTicks;
        public List<ReplayCommand> Commands { get; } = new List<ReplayCommand>();
        /// <summary>The state hash after tick <c>(i + 1) × CheckpointTicks</c>.</summary>
        public List<ulong> Checkpoints { get; } = new List<ulong>();
        public long EndTick { get; set; }
        public MatchResult Result { get; set; }
        public ulong FinalHash { get; set; }

        /// <summary>Writes the replay gzip-compressed.</summary>
        public void Write(Stream stream)
        {
            using var gzip = new GZipStream(stream, CompressionLevel.Optimal, leaveOpen: true);
            using var w = new BinaryWriter(gzip, Encoding.UTF8, leaveOpen: true);
            w.Write(Magic);
            w.Write(FormatVersion);
            w.Write(ContentFingerprint);
            w.Write(Seed);
            WriteStrings(w, Team1);
            WriteStrings(w, Team2);
            w.Write(Note);
            w.Write(CheckpointTicks);
            w.Write(EndTick);
            w.Write((byte)Result);
            w.Write(FinalHash);

            w.Write(Commands.Count);
            long tick = 0;
            foreach (ReplayCommand rc in Commands)
            {
                if (rc.Tick < tick) throw new InvalidOperationException("replay commands must be in tick order");
                Command c = rc.Command;
                WriteVarint(w, (ulong)(rc.Tick - tick));
                tick = rc.Tick;
                w.Write((byte)c.Type);
                WriteId(w, c.Unit);
                w.Write(c.Point.X);
                w.Write(c.Point.Y);
                WriteId(w, c.Target);
                WriteVarint(w, (ulong)(uint)c.Slot);
                if (Command.NamesABody(c.Type)) w.Write((byte)c.Body);
            }

            w.Write(Checkpoints.Count);
            foreach (ulong h in Checkpoints) w.Write(h);
        }

        /// <summary>Reads a replay written by <see cref="Write"/>; throws <see cref="InvalidDataException"/> on anything else.</summary>
        public static Replay Read(Stream stream) => Read(stream, whole: true);

        /// <summary>The same without the commands and the checkpoints: enough for a list of matches.</summary>
        public static Replay ReadHead(Stream stream) => Read(stream, whole: false);

        private static Replay Read(Stream stream, bool whole)
        {
            using var gzip = new GZipStream(stream, CompressionMode.Decompress, leaveOpen: true);
            using var r = new BinaryReader(gzip, Encoding.UTF8, leaveOpen: true);
            try
            {
                byte[] magic = r.ReadBytes(Magic.Length);
                for (int i = 0; i < Magic.Length; i++)
                    if (magic.Length != Magic.Length || magic[i] != Magic[i]) throw new InvalidDataException("not a Hollow Crown replay");
                int version = r.ReadInt32();
                if (version < OldestFormat || version > FormatVersion) throw new InvalidDataException($"replay format {version}; this build reads {OldestFormat} to {FormatVersion}");

                var replay = new Replay
                {
                    ContentFingerprint = r.ReadUInt64(),
                    Seed = r.ReadUInt64(),
                    Team1 = ReadStrings(r),
                    Team2 = ReadStrings(r),
                    Note = r.ReadString(),
                    CheckpointTicks = r.ReadInt32(),
                    EndTick = r.ReadInt64(),
                    Result = (MatchResult)r.ReadByte(),
                    FinalHash = r.ReadUInt64(),
                };
                if (replay.CheckpointTicks < 1) throw new InvalidDataException("checkpoint interval below 1 tick");
                if (!whole) return replay;

                int commands = Count(r);
                long tick = 0;
                for (int i = 0; i < commands; i++)
                {
                    tick += (long)ReadVarint(r);
                    var type = (CommandType)r.ReadByte();
                    UnitId unit = ReadId(r);
                    var point = new Vec2(r.ReadSingle(), r.ReadSingle());
                    UnitId target = ReadId(r);
                    int slot = (int)(uint)ReadVarint(r);
                    int body = version > 1 && Command.NamesABody(type) ? r.ReadByte() : 0;
                    replay.Commands.Add(new ReplayCommand(tick, Command.FromParts(type, unit, point, target, slot, body)));
                }
                int checkpoints = Count(r);
                for (int i = 0; i < checkpoints; i++) replay.Checkpoints.Add(r.ReadUInt64());
                return replay;
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("replay ends early", e);
            }
        }

        private static int Count(BinaryReader r)
        {
            int n = r.ReadInt32();
            if (n < 0) throw new InvalidDataException("negative count");
            return n;
        }

        private static void WriteStrings(BinaryWriter w, string[] items)
        {
            w.Write(items.Length);
            foreach (string s in items) w.Write(s);
        }

        private static string[] ReadStrings(BinaryReader r)
        {
            int count = Count(r);
            if (count > MaxNames) throw new InvalidDataException("too many names"); // a damaged file must not ask for the whole memory
            var items = new string[count];
            for (int i = 0; i < items.Length; i++) items[i] = r.ReadString();
            return items;
        }

        private static void WriteId(BinaryWriter w, UnitId id)
        {
            WriteVarint(w, (ulong)(uint)id.Index);
            WriteVarint(w, (ulong)(uint)id.Generation);
        }

        private static UnitId ReadId(BinaryReader r) => new UnitId((int)(uint)ReadVarint(r), (int)(uint)ReadVarint(r));

        private static void WriteVarint(BinaryWriter w, ulong value)
        {
            while (value >= 0x80)
            {
                w.Write((byte)(value | 0x80));
                value >>= 7;
            }
            w.Write((byte)value);
        }

        private static ulong ReadVarint(BinaryReader r)
        {
            ulong value = 0;
            for (int shift = 0; shift < 64; shift += 7)
            {
                byte b = r.ReadByte();
                value |= (ulong)(b & 0x7F) << shift;
                if (b < 0x80) return value;
            }
            throw new InvalidDataException("varint too long");
        }
    }
}
