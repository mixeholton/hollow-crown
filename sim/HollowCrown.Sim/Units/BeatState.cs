using HollowCrown.Sim.Abilities;

namespace HollowCrown.Sim.Units
{
    /// <summary>Florian's passive: the beat he dances to, and what an ability begun on it is worth. Shared, immutable content.</summary>
    public sealed class Measure
    {
        /// <summary>From one beat to the next, and how far beside one still is on it.</summary>
        public readonly long Ticks, Within;
        /// <summary>So many in step, one after the other, are a flourish.</summary>
        public readonly int Row;
        /// <summary>The share of its cooldown that a basic ability in step is ready sooner by.</summary>
        public readonly float Sooner;
        public readonly AbilityDefinition Step, Flourish;

        public Measure(long ticks, long within, int row, float sooner, AbilityDefinition step, AbilityDefinition flourish) =>
            (Ticks, Within, Row, Sooner, Step, Flourish) = (ticks, within, row, sooner, step, flourish);

        /// <summary>The beat goes by the match's clock and never stops, so whoever hears it hears the same one.</summary>
        public bool IsOn(long tick)
        {
            long past = tick % Ticks;
            return past <= Within || Ticks - past <= Within;
        }
    }

    /// <summary>How Florian keeps to his beat. Hashed.</summary>
    public sealed class BeatState
    {
        /// <summary>After so many beats without an ability the row is broken.</summary>
        private const int Patience = 4;

        /// <summary>Null for everyone but Florian.</summary>
        public Measure? Rule { get; internal set; }
        /// <summary>How many in step he has danced one after the other.</summary>
        public int Row { get; private set; }
        public long LastAt { get; private set; }
        /// <summary>From this tick on the next is the first of a new row.</summary>
        public long ForgottenAt => LastAt + Patience * (Rule?.Ticks ?? 0) + 1;
        public bool IsForgotten(long tick) => tick >= ForgottenAt;
        /// <summary>The ability he has begun was begun on the beat.</summary>
        public bool InStep { get; private set; }
        /// <summary>Before this tick everything is on the beat (<see cref="MusicEffect"/>).</summary>
        public long MusicUntil { get; internal set; }
        /// <summary>How long that was from the start. Only told, so not hashed.</summary>
        public long MusicLasts { get; internal set; }

        /// <summary>An ability begins; one that is no dancing (a spell, a trap) is never in step.</summary>
        internal void Begin(bool counts, long tick) => InStep = counts && Rule != null && (tick < MusicUntil || Rule.IsOn(tick));

        /// <summary>It has gone off. True if that makes a flourish.</summary>
        internal bool Land(long tick)
        {
            if (!InStep)
            {
                Row = 0;
                return false;
            }
            if (IsForgotten(tick)) Row = 0;
            LastAt = tick;
            Row++;
            if (Row < Rule!.Row) return false;
            Row = 0;
            return true;
        }

        /// <summary>On death.</summary>
        internal void Rest() => (Row, LastAt, InStep, MusicUntil) = (0, 0, false, 0);

        internal void Clear()
        {
            Rule = null;
            Rest();
        }
    }
}
