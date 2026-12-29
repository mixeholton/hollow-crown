using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Areas
{
    /// <summary>
    /// A circle on the ground that pulses its effects on the units inside at a fixed interval until it expires
    /// (burning ground, a healing grove, a slowing bog). Owned and recycled by <see cref="AreaPool"/>.
    /// </summary>
    public sealed class GroundArea
    {
        public bool IsAlive { get; internal set; }
        public UnitId Source { get; internal set; }
        /// <summary>What the other side knew its source by when it was laid (<see cref="Unit.Guise"/>): only told, so not hashed.</summary>
        public UnitId Guise { get; internal set; }
        public TeamId Team { get; internal set; }
        public Vec2 Center { get; internal set; }
        public float Radius { get; internal set; }
        public Affects Affects { get; internal set; }
        public int Rank { get; internal set; }
        /// <summary>Tick of the next pulse.</summary>
        public long NextPulseTick { get; internal set; }
        /// <summary>Ticks between pulses, at least 1.</summary>
        public long IntervalTicks { get; internal set; }
        /// <summary>First tick on which the area no longer exists.</summary>
        public long EndTick { get; internal set; }
        /// <summary>Effects run on each unit inside at every pulse (shared, immutable ability data).</summary>
        public IEffect[] OnPulse { get; internal set; } = System.Array.Empty<IEffect>();
        /// <summary>Quill's glyph kind (a hash of its name), or 0 for a plain area (docs/BLUEPRINT.md §13).</summary>
        public int GlyphKind { get; internal set; }
        /// <summary>The ability that placed it. For clients to draw it: not hashed.</summary>
        public string Ability { get; internal set; } = "";
        /// <summary>
        /// Sorrel's seeds: while above 0, any enemy body within this radius of the centre destroys the area before
        /// its next pulse (a seed pulses once, when it blooms, and then ends).
        /// </summary>
        public float TrampleRadius { get; internal set; }

        /// <summary>
        /// Blaise's standard: it pulses only while his side's Claimants inside are at least as many as the enemy's,
        /// and is torn down at the first pulse that finds an enemy Claimant there and none of his own.
        /// </summary>
        public bool IsContested { get; internal set; }

        /// <summary>Soot: nobody outside sees into it (<see cref="Vision.VisionGrid.Shroud"/>).</summary>
        public bool IsDark { get; internal set; }

        internal GroundArea(int slot) => Slot = slot;

        /// <summary>Its place in the pool, fixed for life: a client's handle for "the same area" from tick to tick.</summary>
        public int Slot { get; }
    }
}
