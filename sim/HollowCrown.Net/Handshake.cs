using System;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>The protocol's version: both ends must agree, as they must on the content fingerprint.</summary>
    public static class Protocol
    {
        /// <summary>
        /// 2: unreliable inputs with frames repeated until acknowledged; snapshots carry the input acknowledgement.
        /// 3: seat tokens. 4: session ids. 5: snapshots carry the public news (timers, sieges, Bulwarks, the scoreboard).
        /// 6: units carry their lane and whether they are invulnerable; own Claimants their order and last hit.
        /// 7: an own Claimant's order may be an attack-move.
        /// 8: an own Claimant's move speed, whether it may walk and whether it is being moved, for prediction.
        /// 9: how dark a Nearsight is, and the team's own lanterns, for the client's fog.
        /// 10: the score: every Claimant's pick, kills, deaths, assists and respawn, and the last deaths.
        /// 11: what each unit is doing (an attack, a cast, a recall, a claim), since when, and when its blow falls,
        /// in place of the slot being cast.
        /// 12: the walls raised during the match, for drawing them and for prediction to walk round them; and what
        /// the team's own Claimants hit in the last moments, for showing it to who hit; and
        /// where each cast in sight lands, from its beginning.
        /// 13: which enemy Bulwark aims at an own Claimant, for warning its player.
        /// 14: an own Claimant's stats. 15: how often each piece of its Regalia has grown.
        /// 16: the draught it is under and how long it still works, what it pierces, and what everybody was last seen carrying.
        /// 19: which Levies and monsters were killed just now, for showing them fall.
        /// 20: which spells an own Claimant has chosen, and choosing them.
        /// 21: an own Claimant's role, and taking one; what it does to monsters.
        /// 24: choosing a Claimant before the match (<see cref="Choosing"/>, <see cref="Choice"/>).
        /// 25: private matches: a hello names a <see cref="RoomCode"/>, the choosing says it and one's own seat, which one may
        /// change (<see cref="SeatWish"/>).
        /// 29: practice matches: a hello may ask for one, the public news tell how it is set, and its orders
        /// (<see cref="Sim.Commands.CommandType.Practise"/>).
        /// 30: what an own Claimant may undo at the shop, and undoing it.
        /// 31: what the team points out to each other, and of which kind.
        /// 32: two more reasons to turn a client away, for a server on the internet.
        /// 33: three more ability slots, for what two keys in turn cast.
        /// 34: Claimants of several bodies: which of them an order is for.
        /// 37: Claimants strike and cast on the way, and a client foresees it.
        /// 39: what heals one who is nearly down: when an own Claimant's may again, and the mark on whoever it heals.
        /// 40: life steal among the own stats, and the mark on whoever heals less.
        /// 41: a hello says what its player is called, and everybody hears it (<see cref="SeatNames"/>); the score tells every Claimant's level.
        /// </summary>
        public const uint Version = 42;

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
        /// <summary>The seat's holder came back on another connection (with the seat's token): this one is stale.</summary>
        Replaced = 7,
        /// <summary>No private match has this number: mistyped, or over long ago.</summary>
        NoSuchRoom = 8,
        /// <summary>People hold every seat of it.</summary>
        RoomFull = 9,
        /// <summary>No more private matches fit on the server now.</summary>
        ServerFull = 10,
        /// <summary>Too much came from the client's address: connections, matches opened, or codes that were wrong.</summary>
        TooMany = 11,
        /// <summary>The server is about to stop: it opens no match, and closes those nobody is playing yet.</summary>
        Closing = 12,
    }

    /// <summary>
    /// A client's first message: its protocol version, its content fingerprint, the seat it asks for (a team and
    /// a pick index) and, coming back to a seat it held, that seat's token from its welcome (0 for a first join).
    /// A server of private matches is also told which one (<see cref="Room"/>), and gives another free seat if this one is not.
    /// </summary>
    public sealed class Hello
    {
        public const int MaxBytes = 32 + PlayerName.MaxBytes;

        public uint Version { get; set; } = Protocol.Version;
        public ulong Fingerprint { get; set; }
        public TeamId Team { get; set; } = TeamId.Team1;
        public int Pick { get; set; }
        /// <summary>The seat's token from an earlier welcome, or 0.</summary>
        public ulong Token { get; set; }
        /// <summary>
        /// Says which client session this is (random per session): coming back, the welcome tells it whether the
        /// seat's input frames are its own, or another session's with the same token played the seat meanwhile.
        /// </summary>
        public uint Session { get; set; }
        /// <summary>The private match to join, a <see cref="RoomCode"/>; 0 opens a new one. Nothing to a server of one match.</summary>
        public uint Room { get; set; }
        /// <summary>Who shall play the seats left over in a room this opens.</summary>
        public BotTier Bots { get; set; } = BotTier.Medium;
        /// <summary>A room this opens is for practice (<see cref="PracticeGround"/>): dummies in the seats left over, no bots.</summary>
        public bool Practice { get; set; }
        /// <summary>What the player is called; "" for none, as a bot.</summary>
        public string Name { get; set; } = "";

        public bool Write(BitWriter w)
        {
            w.WriteBits((uint)MessageType.Hello, 8);
            w.WriteVarUInt(Version);
            Handshake.Write64(w, Fingerprint);
            w.WriteRanged((int)Team, 1, 2);
            w.WriteRanged(Pick, 0, MatchFactory.MaxTeamSize - 1);
            w.WriteBool(Token != 0);
            if (Token != 0) Handshake.Write64(w, Token);
            w.WriteBits(Session, 32);
            w.WriteRanged((int)Room, 0, (int)RoomCode.Last);
            w.WriteRanged((int)Bots, 0, (int)BotTier.Hard);
            w.WriteBool(Practice);
            PlayerName.Write(w, PlayerName.Clean(Name));
            return !w.Overflowed;
        }

        /// <summary>What is wrong with who sends it, whatever seat it asks for: another version or other content; or nothing.</summary>
        public RefusalReason Flaw(ulong fingerprint) =>
            Version != Protocol.Version ? RefusalReason.Version : Fingerprint != fingerprint ? RefusalReason.Content : RefusalReason.None;

        /// <summary>False on anything malformed; never throws.</summary>
        public bool TryRead(BitReader r)
        {
            if (r.ReadBits(8) != (uint)MessageType.Hello) return false;
            uint version = r.ReadVarUInt();
            ulong fingerprint = Handshake.Read64(r);
            int team = r.ReadRanged(1, 2);
            int pick = r.ReadRanged(0, MatchFactory.MaxTeamSize - 1);
            ulong token = r.ReadBool() ? Handshake.Read64(r) : 0;
            uint session = r.ReadBits(32);
            int room = r.ReadRanged(0, (int)RoomCode.Last);
            int bots = r.ReadRanged(0, (int)BotTier.Hard);
            bool practice = r.ReadBool();
            string? name = PlayerName.Read(r);
            if (name == null || !Handshake.Ends(r)) return false;
            Name = name;
            Practice = practice;
            Session = session;
            Room = (uint)room;
            Bots = (BotTier)bots;
            Version = version;
            Fingerprint = fingerprint;
            Team = (TeamId)team;
            Pick = pick;
            Token = token;
            return true;
        }
    }

    /// <summary>
    /// The server's yes: the seat, the Claimant it plays, the tick the match stands at, the seat's token (never 0:
    /// the hello that comes back to this seat must carry it), the seat's last input frame applied (0 on a first
    /// join), from which the client numbers its next frames, and whether those frames were this session's own.
    /// </summary>
    public sealed class Welcome
    {
        public const int MaxBytes = 32;

        public TeamId Team { get; set; } = TeamId.Team1;
        public int Pick { get; set; }
        public UnitId Claimant { get; set; }
        public uint Tick { get; set; }
        public ulong Token { get; set; }
        public ushort LastFrame { get; set; }
        /// <summary>The seat's frames up to <see cref="LastFrame"/> came from this same client session (it resumes).</summary>
        public bool Resumes { get; set; }

        public bool Write(BitWriter w)
        {
            if (Token == 0) throw new InvalidOperationException("a welcome gives the seat's token");
            w.WriteBits((uint)MessageType.Welcome, 8);
            w.WriteRanged((int)Team, 1, 2);
            w.WriteRanged(Pick, 0, MatchFactory.MaxTeamSize - 1);
            CommandCodec.WriteUnit(w, Claimant);
            w.WriteVarUInt(Tick);
            Handshake.Write64(w, Token);
            w.WriteBits(LastFrame, 16);
            w.WriteBool(Resumes);
            return !w.Overflowed;
        }

        public bool TryRead(BitReader r)
        {
            if (r.ReadBits(8) != (uint)MessageType.Welcome) return false;
            int team = r.ReadRanged(1, 2);
            int pick = r.ReadRanged(0, MatchFactory.MaxTeamSize - 1);
            UnitId claimant = CommandCodec.ReadUnit(r);
            uint tick = r.ReadVarUInt();
            ulong token = Handshake.Read64(r);
            ushort lastFrame = (ushort)r.ReadBits(16);
            bool resumes = r.ReadBool();
            if (claimant.IsNone || token == 0 || !Handshake.Ends(r)) return false;
            Team = (TeamId)team;
            Pick = pick;
            Claimant = claimant;
            Tick = tick;
            Token = token;
            LastFrame = lastFrame;
            Resumes = resumes;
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
            w.WriteRanged((int)Reason, 1, (int)RefusalReason.Closing);
            return !w.Overflowed;
        }

        public bool TryRead(BitReader r)
        {
            if (r.ReadBits(8) != (uint)MessageType.Refusal) return false;
            int reason = r.ReadRanged(1, (int)RefusalReason.Closing);
            if (!Handshake.Ends(r)) return false;
            Reason = (RefusalReason)reason;
            return true;
        }
    }

    internal static class Handshake
    {
        /// <summary>True if nothing went wrong and only the last byte's zero padding is left.</summary>
        internal static bool Ends(BitReader r) => !r.IsBad && r.BitsLeft < 8 && r.ReadBits(r.BitsLeft) == 0 && !r.IsBad;

        internal static void Write64(BitWriter w, ulong value)
        {
            w.WriteBits((uint)value, 32);
            w.WriteBits((uint)(value >> 32), 32);
        }

        internal static ulong Read64(BitReader r)
        {
            ulong low = r.ReadBits(32), high = r.ReadBits(32);
            return low | high << 32;
        }
    }
}
