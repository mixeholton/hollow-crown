using System;
using System.Globalization;
using HollowCrown.Sim;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>What can be done with a film, by a key or a click.</summary>
    public enum FilmKey { Pause, Back, Forward, Slower, Faster, Before, Next }

    /// <summary>
    /// The buttons under a <see cref="Film"/> and what stands beside them, before they are drawn: stopped or not, how fast,
    /// how far, whose shoulder it is, and what there is to say about it. Texts are made only when they change.
    /// </summary>
    public sealed class FilmDeck
    {
        /// <summary>How far one step goes, back or forward.</summary>
        public const int StepSeconds = 10;

        private readonly GameContent _content;
        private long _second = -1;
        private int _seat = -1;
        private string _time = "", _who = "", _note = "";
        private long _noted = long.MinValue;

        public FilmDeck(GameContent content, Film film)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            Film = film ?? throw new ArgumentNullException(nameof(film));
        }

        public Film Film { get; }
        /// <summary>From 0 to 1: the moment shown, or waited for.</summary>
        public float Share => Part(Film.Shown);
        /// <summary>From 0 to 1: how much of it one can go to at once.</summary>
        public float Ready => Part(Film.Tape.Ready);
        /// <summary>Among all seats, the first side's first.</summary>
        public int Seat => (Film.Session.Team == TeamId.Team1 ? 0 : Film.TeamSize) + Film.Session.Pick;
        public string Rate => Film.IsPaused ? "Stopped" : Film.Rate.ToString("0.#", CultureInfo.InvariantCulture) + " x";

        /// <summary>The moment, and how long the match was.</summary>
        public string Time
        {
            get
            {
                long second = Film.Shown / SimInfo.TicksPerSecond;
                if (second != _second) (_second, _time) = (second, HudText.Clock(second) + " of " + HudText.Clock(Film.Tape.Replay.EndTick / SimInfo.TicksPerSecond));
                return _time;
            }
        }

        /// <summary>Whom one looks at.</summary>
        public string Who
        {
            get
            {
                if (Seat != _seat) (_seat, _who) = (Seat, MatchesPage.NameOf(_content, Film.Tape.Claimant(Film.Session.Team, Film.Session.Pick).Archetype));
                return _who;
            }
        }

        /// <summary>What there is to say, or nothing.</summary>
        public string Note
        {
            get
            {
                long strays = Film.Tape.StraysAt, about = Film.IsWaiting ? long.MaxValue : strays >= 0 && Film.Shown >= strays ? strays : -1;
                if (about != _noted)
                    (_noted, _note) = (about, about == long.MaxValue ? "One moment: it is not played that far yet"
                        : about < 0 ? "" : "The game has changed since: from about " + HudText.Clock(strays / SimInfo.TicksPerSecond) + " on it did not go like this");
                return _note;
            }
        }

        public void Press(FilmKey key)
        {
            const int step = StepSeconds * SimInfo.TicksPerSecond;
            switch (key)
            {
                case FilmKey.Pause: Film.Pause(!Film.IsPaused); break;
                case FilmKey.Back: Film.Go(Film.Shown - step); break;
                case FilmKey.Forward: Film.Go(Film.Shown + step); break;
                case FilmKey.Slower: Film.Faster(-1); break;
                case FilmKey.Faster: Film.Faster(1); break;
                case FilmKey.Before: Sit(Seat - 1); break;
                case FilmKey.Next: Sit(Seat + 1); break;
                default: throw new ArgumentOutOfRangeException(nameof(key));
            }
        }

        /// <summary>To the seat of this number, round past the last.</summary>
        public void Sit(int seat)
        {
            int size = Film.TeamSize;
            seat = (seat + 2 * size) % (2 * size);
            if (seat != Seat) Film.Watch(seat < size ? TeamId.Team1 : TeamId.Team2, seat % size);
        }

        /// <summary>To this part of the match, from 0 to 1.</summary>
        public void Go(float share) => Film.Go((long)(share * (double)Film.Tape.End));

        private float Part(long tick) => (float)tick / Film.Tape.End;
    }
}
