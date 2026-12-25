using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Lambert's mark (docs/BLUEPRINT.md §13): where this unit stood, and when it is thrown back there. One at a time,
    /// a new one replaces the old. Hashed.
    /// </summary>
    public sealed class HourState
    {
        public Abilities.MarkHourEffect? Effect { get; private set; }
        public bool IsActive => Effect != null;
        public UnitId Clockmaker { get; private set; }
        public int Rank { get; private set; }
        public long StrikesAt { get; private set; }
        public Vec2 Place { get; private set; }

        internal void Mark(UnitId clockmaker, Abilities.MarkHourEffect effect, int rank, long strikesAt, Vec2 place)
        {
            Clockmaker = clockmaker;
            Effect = effect;
            Rank = rank;
            StrikesAt = strikesAt;
            Place = place;
        }

        internal void Clear()
        {
            Clockmaker = UnitId.None;
            Effect = null;
            Rank = 0;
            StrikesAt = 0;
            Place = Vec2.Zero;
        }
    }
}
