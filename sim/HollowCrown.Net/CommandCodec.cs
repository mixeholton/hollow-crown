using System;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>
    /// One player command on the wire. A client controls exactly one Claimant, so a command names no unit of its own:
    /// the server reads it as an order for the unit that client owns, and no message can steer someone else's
    /// (docs/BLUEPRINT.md §3, security). Points travel at 1 cm; the world still checks every command when it runs.
    /// </summary>
    public static class CommandCodec
    {
        public const int TypeBits = 4;
        /// <summary>Highest ability slot on the wire; the world refuses slots it has no ability for.</summary>
        public const int MaxCastSlot = Sim.Units.AbilitySlots.Count - 1;
        /// <summary>Unit handles are slot indexes below this (MatchFactory.UnitCapacity) plus a generation.</summary>
        public const int UnitIndexLimit = 1024;
        /// <summary>The most a command can take, in bits: type, cast slot, a point, a target with a 5-byte generation.</summary>
        public const int MaxBits = TypeBits + 4 + 32 + 1 + 10 + 40;

        public static void Write(BitWriter writer, in Command command)
        {
            if (command.Type == CommandType.None || command.Type > CommandType.Last)
                throw new ArgumentException($"no wire form for {command.Type}", nameof(command));
            writer.WriteBits((uint)command.Type, TypeBits);
            if (Command.NamesABody(command.Type)) writer.WriteRanged(command.Body, 0, Unit.MaxBodies);
            switch (command.Type)
            {
                case CommandType.Move:
                case CommandType.AttackMove:
                    WritePoint(writer, command.Point);
                    break;
                case CommandType.Ping:
                    writer.WriteRanged(command.Slot, 0, (int)PingKind.Danger);
                    WritePoint(writer, command.Point);
                    break;
                case CommandType.Attack:
                    WriteUnit(writer, command.Target);
                    break;
                case CommandType.Cast:
                    writer.WriteRanged(command.Slot, 0, MaxCastSlot);
                    WritePoint(writer, command.Point);
                    writer.WriteBool(!command.Target.IsNone);
                    if (!command.Target.IsNone) WriteUnit(writer, command.Target);
                    break;
                case CommandType.Buy:
                case CommandType.Sell:
                case CommandType.LevelUp:
                case CommandType.Choose:
                case CommandType.Serve:
                case CommandType.Practise:
                    if (command.Slot < 0) throw new ArgumentException("negative slot", nameof(command));
                    writer.WriteVarUInt((uint)command.Slot);
                    break;
                // Stop, Recall, Claim and Undo carry nothing.
            }
        }

        /// <summary>
        /// Reads one command as an order for <paramref name="sender"/>. False on anything malformed; never throws on
        /// bad input.
        /// </summary>
        public static bool TryRead(BitReader reader, UnitId sender, out Command command)
        {
            command = default;
            var type = (CommandType)reader.ReadBits(TypeBits);
            Vec2 point = Vec2.Zero;
            UnitId target = UnitId.None;
            int slot = 0;
            int body = Command.NamesABody(type) ? reader.ReadRanged(0, Unit.MaxBodies) : 0;
            switch (type)
            {
                case CommandType.Move:
                case CommandType.AttackMove:
                    point = ReadPoint(reader);
                    break;
                case CommandType.Ping:
                    slot = reader.ReadRanged(0, (int)PingKind.Danger);
                    point = ReadPoint(reader);
                    break;
                case CommandType.Attack:
                    target = ReadUnit(reader);
                    break;
                case CommandType.Cast:
                    slot = reader.ReadRanged(0, MaxCastSlot);
                    point = ReadPoint(reader);
                    if (reader.ReadBool()) target = ReadUnit(reader);
                    break;
                case CommandType.Buy:
                case CommandType.Sell:
                case CommandType.LevelUp:
                case CommandType.Choose:
                case CommandType.Serve:
                case CommandType.Practise:
                    uint raw = reader.ReadVarUInt();
                    if (raw > int.MaxValue) return false;
                    slot = (int)raw;
                    break;
                case CommandType.Stop:
                case CommandType.Recall:
                case CommandType.Claim:
                case CommandType.Undo:
                    break;
                default:
                    return false;
            }
            if (reader.IsBad) return false;
            command = Command.FromParts(type, sender, point, target, slot, body);
            return true;
        }

        private static void WritePoint(BitWriter writer, Vec2 point)
        {
            if (!point.IsFinite) throw new ArgumentException("a command's point must be finite", nameof(point));
            writer.WriteQuantized(point.X, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
            writer.WriteQuantized(point.Y, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
        }

        private static Vec2 ReadPoint(BitReader reader) => new Vec2(
            reader.ReadQuantized(Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale),
            reader.ReadQuantized(Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale));

        internal static void WriteUnit(BitWriter writer, UnitId unit)
        {
            if (unit.Generation < 0) throw new ArgumentException("negative generation", nameof(unit));
            writer.WriteRanged(unit.Index, 0, UnitIndexLimit - 1);
            writer.WriteVarUInt((uint)unit.Generation);
        }

        internal static UnitId ReadUnit(BitReader reader)
        {
            int index = reader.ReadRanged(0, UnitIndexLimit - 1);
            uint generation = reader.ReadVarUInt();
            if (generation > int.MaxValue)
            {
                generation = 0; // a handle nobody holds; the world refuses it
            }
            return new UnitId(index, (int)generation);
        }
    }
}
