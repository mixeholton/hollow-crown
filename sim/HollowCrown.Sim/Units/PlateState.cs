using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Hob's plates of fired clay (his passive, docs/BLUEPRINT.md §13). Each swallows whole what one enemy's abilities do to
    /// him in <see cref="SwallowTicks"/>, great or small, and is gone. One is fired anew every so often. Hashed.
    /// </summary>
    public sealed class PlateState
    {
        /// <summary>What belongs to one ability (a blow, its slow, its stun) lands within this.</summary>
        public const long SwallowTicks = SimInfo.TicksPerSecond / 2;

        /// <summary>The most he wears; 0 for everyone else.</summary>
        public int Most { get; internal set; }
        /// <summary>Ticks from a plate lost to a plate fired.</summary>
        public long Every { get; internal set; }
        public int Count { get; internal set; }
        /// <summary>When the next is fired; 0 while none is missing.</summary>
        public long NextAt { get; private set; }
        /// <summary>Whose abilities the last plate is still swallowing, and until when.</summary>
        public UnitId BrokenBy { get; private set; }
        public long BrokenUntil { get; private set; }

        /// <summary>Whether what this enemy's ability does to him now is lost in a plate; breaks one if it must.</summary>
        internal bool Swallows(Unit caster, long tick)
        {
            if (tick < BrokenUntil && caster.Id == BrokenBy) return true;
            if (Count == 0) return false;
            Count--;
            (BrokenBy, BrokenUntil) = (caster.Id, tick + SwallowTicks);
            if (NextAt == 0) NextAt = tick + Every;
            return true;
        }

        internal void Fire(long tick)
        {
            if (Count >= Most) NextAt = 0;
            else if (NextAt == 0) NextAt = tick + Every;
            else if (tick >= NextAt)
            {
                Count++;
                NextAt = Count < Most ? tick + Every : 0;
            }
        }

        /// <summary>All of them, as at the start of a life.</summary>
        internal void Refill()
        {
            Count = Most;
            NextAt = 0;
            BrokenBy = UnitId.None;
            BrokenUntil = 0;
        }

        internal void Clear()
        {
            Most = 0;
            Every = 0;
            Refill();
        }
    }
}
