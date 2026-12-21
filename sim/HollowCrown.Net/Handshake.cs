using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>The protocol's version: both ends must agree, as they must on the content fingerprint.</summary>
    public static class Protocol
    {
        /// <summary>2: unreliable inputs with frames repeated until acknowledged; snapshots carry the input acknowledgement.</summary>
        public const uint Version = 2;

        /// <summary>What a connection request must carry before the transport lets it in: the game and the version.</summary>
        public static readonly string ConnectionKey = "hollow-crown/" + Version;
    }

    /// <summary>Why the server turned a client away.</summary>
    public enum RefusalReason : byte
    {
        None = 0,
        Malformed = 1,
        /// <summary>Another protocol version.</summary>
        Version = 2,
        /// <summary>Other game content (<see cref="WireContent.Fingerprint"/>): the wire numbers would not agree.</summary>
        Content = 3,
        /// <summary>The match has no such seat (a pick past the team's size).</summary>
        NoSuchSeat = 4,
        /// <summary>Someone connected holds it.</summary>
        SeatTaken = 5,
        MatchOver = 6,
    }

    /// <summary>
    /// A client's first message: its protocol version, its content fingerprint and the seat it asks for (a team and
    /// a pick index). Seats will come from the matchmaker's ticket later (§9); for now a client names one.
    /// </summary>
    public sealed class Hello
    {
        public const int MaxBytes = 32;

        public uint Version { get; set; } = Protocol.Version;
        public ulong Fingerprint { get; set; }
        public TeamId Team { get; set; } = TeamId.Team1;
        public int Pick { get; set; }

        public bool Write(BitWriter w)
        {
            w.WriteBits((uint)MessageType.Hello, 8);
            w.WriteVarUInt(Version);
            w.WriteBits((uint)Fingerprint, 32);
            w.WriteBits((uint)(Fingerprint >> 32), 32);
            w.WriteRanged((int)Team, 1, 2);
            w.WriteRanged(Pick, 0, MatchFactory.MaxTeamSize - 1);
            return !w.Overflowed;
        }

        /// <summary>False on anything malformed; never throws.</summary>
        public bool TryRead(BitReader r)
        {
            if (r.ReadBits(8) != (uint)MessageType.Hello) return false;
            uint version = r.ReadVarUInt();
            ulong low = r.ReadBits(32), high = r.ReadBits(32);
            int team = r.ReadRanged(1, 2);
            int pick = r.ReadRanged(0, MatchFactory.MaxTeamSize - 1);
            if (!Handshake.Ends(r)) return false;
            Version = version;
            Fingerprint = low | high << 32;
            Team = (TeamId)team;
            Pick = pick;
            return true;
        }
    }

    /// <summary>The server's yes: the seat, the Claimant it plays, and the tick the match stands at.</summary>
    public sealed class Welcome
    {
        public const int MaxBytes = 32;

        public TeamId Team { get; set; } = TeamId.Team1;
        public int Pick { get; set; }
        public UnitId Claimant { get; set; }
        public uint Tick { get; set; }

        public bool Write(BitWriter w)
        {
            w.WriteBits((uint)MessageType.Welcome, 8);
            w.WriteRanged((int)Team, 1, 2);
            w.WriteRanged(Pick, 0, MatchFactory.MaxTeamSize - 1);
            CommandCodec.WriteUnit(w, Claimant);
            w.WriteVarUInt(Tick);
            return !w.Overflowed;
        }

        public bool TryRead(BitReader r)
        {
            if (r.ReadBits(8) != (uint)MessageType.Welcome) return false;
            int team = r.ReadRanged(1, 2);
            int pick = r.ReadRanged(0, MatchFactory.MaxTeamSize - 1);
            UnitId claimant = CommandCodec.ReadUnit(r);
            uint tick = r.ReadVarUInt();
            if (claimant.IsNone || !Handshake.Ends(r)) return false;
            Team = (TeamId)team;
            Pick = pick;
            Claimant = claimant;
            Tick = tick;
            return true;
        }
    }

    /// <summary>The server's no.</summary>
    public sealed class Refusal
    {
        public const int MaxBytes = 2;

        public RefusalReason Reason { get; set; }

        public bool Write(BitWriter w)
        {
            w.WriteBits((uint)MessageType.Refusal, 8);
            w.WriteRanged((int)Reason, 1, (int)RefusalReason.MatchOver);
            return !w.Overflowed;
        }

        public bool TryRead(BitReader r)
        {
            if (r.ReadBits(8) != (uint)MessageType.Refusal) return false;
            int reason = r.ReadRanged(1, (int)RefusalReason.MatchOver);
            if (!Handshake.Ends(r)) return false;
            Reason = (RefusalReason)reason;
            return true;
        }
    }

    internal static class Handshake
    {
        /// <summary>True if nothing went wrong and only the last byte's zero padding is left.</summary>
        internal static bool Ends(BitReader r) => !r.IsBad && r.BitsLeft < 8 && r.ReadBits(r.BitsLeft) == 0 && !r.IsBad;
    }
}
