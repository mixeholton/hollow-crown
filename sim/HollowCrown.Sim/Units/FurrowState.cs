namespace HollowCrown.Sim.Units
{
    /// <summary>When this unit last stood in one of Dunstan's furrows (<see cref="Abilities.TreadEffect"/>). Hashed.</summary>
    public sealed class FurrowState
    {
        /// <summary>Whose it was.</summary>
        public UnitId By { get; private set; }
        /// <summary>Tick on which it was last in it; 0: never.</summary>
        public long LastAt { get; private set; }
        /// <summary>Tick from which the ground does something to it again.</summary>
        public long NextAt { get; private set; }

        /// <summary>Whether it stands in one of this ploughman's now.</summary>
        public bool IsIn(UnitId ploughman, long tick) => LastAt > 0 && By == ploughman && tick - LastAt <= Abilities.PloughEffect.PulseTicks;

        /// <summary>It is in it at this tick; whether the ground does something to it.</summary>
        internal bool Tread(UnitId by, long tick, long every)
        {
            (By, LastAt) = (by, tick);
            if (tick < NextAt) return false;
            NextAt = tick + every;
            return true;
        }

        internal void Clear()
        {
            By = UnitId.None;
            LastAt = NextAt = 0;
        }
    }
}
