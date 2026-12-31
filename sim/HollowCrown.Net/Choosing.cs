using System;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>A seat while its player chooses.</summary>
    public struct ChoosingSeat
    {
        /// <summary>A person sits here; a seat nobody holds gets a bot.</summary>
        public bool Held;
        /// <summary>The wire archetype of the Claimant chosen, or 0.</summary>
        public int Claimant;
        /// <summary>Has said that this is who it will be.</summary>
        public bool Ready;
    }

    /// <summary>
    /// The server's word before the match is made: who sits where, whom they have chosen, and the seconds left. All of
    /// it each time something changes; it is small, and a client that comes late needs nothing else.
    /// </summary>
    public sealed class Choosing
    {
        public const int MaxBytes = 64;
        /// <summary>No more seconds than this on a clock.</summary>
        public const int MostSeconds = 3600;

        private readonly ChoosingSeat[] _seats = new ChoosingSeat[2 * MatchFactory.MaxTeamSize];

        public int TeamSize { get; private set; } = 1;
        /// <summary>Seconds until the match is made as things stand; −1 while no clock runs.</summary>
        public int Seconds { get; set; } = -1;
        /// <summary>The private match this is, a <see cref="RoomCode"/> to tell one's friends; 0: none.</summary>
        public uint Room { get; set; }
        /// <summary>How strong the bots are that take the seats nobody holds; null where there are none, or nobody has said.</summary>
        public BotTier? Bots { get; set; }
        /// <summary>The seat of whoever this is told: not always the one asked for.</summary>
        public TeamId Team { get; set; } = TeamId.Team1;
        public int Pick { get; set; }

        public ref ChoosingSeat this[TeamId team, int pick]
        {
            get
            {
                if (pick < 0 || pick >= TeamSize) throw new ArgumentOutOfRangeException(nameof(pick));
                return ref _seats[(team == TeamId.Team1 ? 0 : TeamSize) + pick];
            }
        }

        /// <summary>Everybody up and gone.</summary>
        public void Reset(int teamSize)
        {
            if (teamSize < 1 || teamSize > MatchFactory.MaxTeamSize) throw new ArgumentOutOfRangeException(nameof(teamSize));
            TeamSize = teamSize;
            Seconds = -1;
            Array.Clear(_seats, 0, _seats.Length);
        }

        public bool Write(BitWriter w)
        {
            w.WriteBits((uint)MessageType.Choosing, 8);
            w.WriteRanged(TeamSize, 1, MatchFactory.MaxTeamSize);
            w.WriteRanged(Seconds, -1, MostSeconds);
            w.WriteRanged((int)Room, 0, (int)RoomCode.Last);
            w.WriteRanged(Bots is BotTier tier ? (int)tier : -1, -1, (int)BotTier.Hard);
            w.WriteRanged((int)Team, 1, 2);
            w.WriteRanged(Pick, 0, TeamSize - 1);
            for (int i = 0; i < 2 * TeamSize; i++)
            {
                w.WriteBool(_seats[i].Held);
                w.WriteBool(_seats[i].Ready);
                w.WriteVarUInt((uint)_seats[i].Claimant);
            }
            return !w.Overflowed;
        }

        /// <summary>False on anything malformed, a number no archetype has included, and then nothing here has changed; never throws.</summary>
        public bool TryRead(BitReader r, WireContent wire)
        {
            if (r.ReadBits(8) != (uint)MessageType.Choosing) return false;
            int size = r.ReadRanged(1, MatchFactory.MaxTeamSize);
            int seconds = r.ReadRanged(-1, MostSeconds);
            int room = r.ReadRanged(0, (int)RoomCode.Last);
            int bots = r.ReadRanged(-1, (int)BotTier.Hard), team = r.ReadRanged(1, 2);
            if (r.IsBad) return false;
            int pick = r.ReadRanged(0, size - 1);
            Span<ChoosingSeat> read = stackalloc ChoosingSeat[2 * MatchFactory.MaxTeamSize];
            for (int i = 0; i < 2 * size; i++)
            {
                bool held = r.ReadBool(), ready = r.ReadBool();
                uint claimant = r.ReadVarUInt();
                if (r.IsBad || claimant >= (uint)wire.ArchetypeCount) return false;
                read[i] = new ChoosingSeat { Held = held, Ready = ready, Claimant = (int)claimant };
            }
            if (!Handshake.Ends(r)) return false;
            Reset(size);
            Seconds = seconds;
            Bots = bots < 0 ? (BotTier?)null : (BotTier)bots;
            (Room, Team, Pick) = ((uint)room, (TeamId)team, pick);
            read.CopyTo(_seats);
            return true;
        }
    }

    /// <summary>Whom a client wants to play, and whether that is its last word.</summary>
    public sealed class Choice
    {
        public const int MaxBytes = 8;

        /// <summary>The wire archetype of a Claimant.</summary>
        public int Claimant { get; set; }
        public bool Ready { get; set; }

        public bool Write(BitWriter w)
        {
            w.WriteBits((uint)MessageType.Choice, 8);
            w.WriteVarUInt((uint)Claimant);
            w.WriteBool(Ready);
            return !w.Overflowed;
        }

        public bool TryRead(BitReader r, WireContent wire)
        {
            if (r.ReadBits(8) != (uint)MessageType.Choice) return false;
            uint claimant = r.ReadVarUInt();
            bool ready = r.ReadBool();
            if (!Handshake.Ends(r) || claimant >= (uint)wire.ArchetypeCount) return false;
            Claimant = (int)claimant;
            Ready = ready;
            return true;
        }
    }

    /// <summary>The free seat a client wants instead of its own; the answer is the next <see cref="Choosing"/>.</summary>
    public sealed class SeatWish
    {
        public const int MaxBytes = 2;

        public TeamId Team { get; set; } = TeamId.Team1;
        public int Pick { get; set; }

        public bool Write(BitWriter w)
        {
            w.WriteBits((uint)MessageType.SeatWish, 8);
            w.WriteRanged((int)Team, 1, 2);
            w.WriteRanged(Pick, 0, MatchFactory.MaxTeamSize - 1);
            return !w.Overflowed;
        }

        public bool TryRead(BitReader r)
        {
            if (r.ReadBits(8) != (uint)MessageType.SeatWish) return false;
            int team = r.ReadRanged(1, 2);
            int pick = r.ReadRanged(0, MatchFactory.MaxTeamSize - 1);
            if (!Handshake.Ends(r)) return false;
            Team = (TeamId)team;
            Pick = pick;
            return true;
        }
    }
}
