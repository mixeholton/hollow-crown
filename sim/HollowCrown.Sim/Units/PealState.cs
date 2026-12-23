namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Tobias's cracked bell (his passive, docs/BLUEPRINT.md §13): a share of every enemy blow he takes, shielded or
    /// not, is stored in it, up to a share of his max health, until a <see cref="Abilities.TollEffect"/> lets it out
    /// or it dies away (<see cref="Abilities.PealSystem"/>). Ratio 0: no bell. Hashed.
    /// </summary>
    public sealed class PealState
    {
        /// <summary>Share of a blow that is stored; 0 for everyone else.</summary>
        public float Ratio { get; internal set; }
        /// <summary>The most it holds, as a share of max health.</summary>
        public float Cap { get; internal set; }
        public float Stored { get; internal set; }
        /// <summary>When a blow last rang it; it starts to die away <see cref="Abilities.PealSystem.FadeDelaySeconds"/> later.</summary>
        public long RungAtTick { get; internal set; }

        /// <summary>Full, but for a rounding error.</summary>
        public bool IsFull(float maxHealth) => Ratio > 0f && Stored >= Cap * maxHealth * 0.999f;

        internal void Ring(float blow, float maxHealth, long tick)
        {
            Stored = System.Math.Min(Cap * maxHealth, Stored + blow * Ratio);
            RungAtTick = tick;
        }

        internal void Silence()
        {
            Stored = 0f;
            RungAtTick = 0;
        }

        internal void Clear()
        {
            Ratio = 0f;
            Cap = 0f;
            Silence();
        }
    }
}
