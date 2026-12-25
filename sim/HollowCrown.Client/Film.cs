using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// A recorded match to look at: a <see cref="Tape"/> run past a <see cref="ClientSession"/> as a server would send it,
    /// so that everything that draws a match draws this one too. One looks over the shoulder of one Claimant and sees what
    /// its side saw. It can be stopped, run slower or faster, and gone to any moment of. After each jump, and for another
    /// Claimant, there is a new <see cref="Session"/>: what was drawn before it says nothing about what comes.
    /// </summary>
    public sealed class Film
    {
        /// <summary>How many times as fast as it was played.</summary>
        public static readonly float[] Rates = { 0.5f, 1f, 2f, 4f, 8f };

        /// <summary>A frame that took longer than this counts as this long: a hitch is not made up for.</summary>
        public const double LongestFrame = 0.25;

        /// <summary>Hears what the session says and does nothing about it.</summary>
        private sealed class Nobody : IClientTransport
        {
            public void Send(byte[] data, int count, bool reliable) { }
        }

        private readonly byte[] _buffer = new byte[Tape.MaxMessage];
        private double _due;
        private long _goal = -1;
        private int _rate = 1;

        public Film(Tape tape, TeamId team = TeamId.Team1, int pick = 0)
        {
            Tape = tape ?? throw new ArgumentNullException(nameof(tape));
            Session = Watch(team, pick);
        }

        public Tape Tape { get; }
        /// <summary>What to draw; another one after each jump and each <see cref="Watch"/>.</summary>
        public ClientSession Session { get; private set; }
        /// <summary>Seconds shown so far, however far apart in the match: what goes on in the picture goes by this and not by the clock.</summary>
        public double Now { get; private set; }
        /// <summary>The moment shown.</summary>
        public long Tick { get; private set; }
        public int TeamSize => Tape.Replay.Team1.Length;
        public bool IsPaused { get; private set; }
        public float Rate => Rates[_rate];
        public bool IsAtEnd => Tick >= Tape.End;
        /// <summary>Asked for a moment that is not on the tape yet: it shows what it showed until then.</summary>
        public bool IsWaiting => _goal >= 0;
        /// <summary>The moment shown, or the one it waits for.</summary>
        public long Shown => _goal >= 0 ? Math.Min(_goal, Tape.End) : Tick;

        /// <summary>Looks over another one's shoulder, at the same moment.</summary>
        public ClientSession Watch(TeamId team, int pick)
        {
            if (team != TeamId.Team1 && team != TeamId.Team2) throw new ArgumentOutOfRangeException(nameof(team));
            if (pick < 0 || pick >= TeamSize) throw new ArgumentOutOfRangeException(nameof(pick));
            var session = new ClientSession(Tape.Wire, new Nobody(), team, pick);
            session.OnConnected();
            var writer = new BitWriter(_buffer);
            new Welcome { Team = team, Pick = pick, Claimant = Tape.Claimant(team, pick).Id, Tick = (uint)Tick, Token = 1 }.Write(writer);
            session.OnReceived(_buffer, writer.ByteCount);
            Session = session;
            long from = Tick;
            while (from > 1 && !Tape.IsWhole(from)) from--;
            for (long tick = Math.Max(1, from); tick <= Tick; tick++) Show(tick);
            return session;
        }

        public void Pause(bool paused) => IsPaused = paused;

        /// <summary>So many steps faster, or slower; false when there is none left.</summary>
        public bool Faster(int by)
        {
            int rate = Math.Max(0, Math.Min(Rates.Length - 1, _rate + by));
            if (rate == _rate) return false;
            _rate = rate;
            return true;
        }

        /// <summary>To the moment after <paramref name="tick"/>, or the nearest there is: at once if it is on the tape, else as soon as it is.</summary>
        public void Go(long tick)
        {
            _goal = Math.Max(1, tick);
            Arrive();
        }

        private void Arrive()
        {
            long goal = Shown;
            if (goal > Tape.Ready) return;
            _goal = -1;
            if (goal == Tick) return;
            (Tick, _due) = (goal, 0);
            Watch(Session.Team, Session.Pick);
        }

        /// <summary>A frame <paramref name="seconds"/> after the last.</summary>
        public void Advance(double seconds)
        {
            if (IsWaiting)
            {
                Arrive();
                return;
            }
            if (IsPaused && !IsAtEnd) return;
            seconds = Math.Max(0, Math.Min(LongestFrame, seconds)) * (IsAtEnd ? 1 : Rate); // at the end what is on its way still comes
            if (!IsAtEnd && Tick >= Tape.Ready) return; // the tape is not that far
            Now += seconds;
            _due += seconds * SimInfo.TicksPerSecond;
            for (; _due >= 1; _due--)
                if (Tick < Tape.Ready) Show(++Tick);
        }

        private void Show(long tick) => Session.OnReceived(_buffer, Tape.Read(Session.Team, tick, _buffer));
    }
}
