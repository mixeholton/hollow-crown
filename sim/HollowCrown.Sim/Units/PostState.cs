using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>Ingram's passive: for every so many ticks he holds his ground, one watch, and each takes a share off what enemies do to him.</summary>
    public readonly struct Posting
    {
        public readonly int Most;
        public readonly long EveryTicks;
        /// <summary>What each watch takes off, as a share, and how far from where he took post he may stand, in metres.</summary>
        public readonly float Each, Within;

        public Posting(int most, long everyTicks, float each, float within) => (Most, EveryTicks, Each, Within) = (most, everyTicks, each, within);

        public bool IsAny => Most > 0;
    }

    /// <summary>Where Ingram stands watch and for how long already (<see cref="Abilities.PostSystem"/>). Hashed.</summary>
    public sealed class PostState
    {
        /// <summary>None for everyone but Ingram.</summary>
        public Posting Rule { get; internal set; }
        public Vec2 Place { get; private set; }
        public int Watches { get; private set; }
        /// <summary>Since when the next watch is being kept.</summary>
        public long Since { get; private set; }

        /// <summary>What of an enemy's blow gets through to him.</summary>
        public float Through => 1f - Watches * Rule.Each;

        /// <summary>Where he is at the end of a tick: too far from his post and he takes a new one, with nothing on it.</summary>
        internal void Step(Vec2 at, long tick)
        {
            if (Vec2.Distance(at, Place) > Rule.Within) Take(at, tick, 0);
            else if (Watches < Rule.Most && tick - Since >= Rule.EveryTicks) (Watches, Since) = (Watches + 1, tick);
        }

        internal void Take(Vec2 at, long tick, int watches) => (Place, Since, Watches) = (at, tick, System.Math.Min(watches, Rule.Most));

        internal void Clear()
        {
            Rule = default;
            Take(Vec2.Zero, 0, 0);
        }
    }
}
