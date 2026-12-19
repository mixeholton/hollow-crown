using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// One thing on the map: Claimant, Levy, Bulwark, monster or Throne. There is deliberately one class
    /// for all of them; they differ by data and by the parts they carry (docs/BLUEPRINT.md §2.4).
    /// Instances are owned and recycled by <see cref="UnitPool"/>; never create or keep them elsewhere.
    /// </summary>
    public sealed class Unit
    {
        private static readonly Vec2 DefaultFacing = new Vec2(0f, 1f);

        public UnitId Id { get; private set; }
        public TeamId Team { get; private set; }
        public bool IsAlive { get; private set; }

        /// <summary>Centre on the map plane, in metres.</summary>
        public Vec2 Position { get; set; }

        /// <summary>Collision and selection radius, in metres.</summary>
        public float Radius { get; private set; }

        /// <summary>Direction the unit faces, length 1. Starts facing +Y.</summary>
        public Vec2 Facing { get; set; }

        /// <summary>Walking speed in metres per second; 0 for things that never move. Moves to Stats in M2.</summary>
        public float MoveSpeed { get; set; }

        /// <summary>What the unit is currently trying to do.</summary>
        public UnitOrder Order { get; set; }

        internal Unit() { }

        internal void Activate(UnitId id, TeamId team, Vec2 position, float radius)
        {
            Id = id;
            Team = team;
            Position = position;
            Radius = radius;
            Facing = DefaultFacing;
            MoveSpeed = 0f;
            Order = UnitOrder.None;
            IsAlive = true;
        }

        internal void Deactivate()
        {
            IsAlive = false;
            Team = TeamId.Neutral;
            Position = Vec2.Zero;
            Radius = 0f;
            Facing = DefaultFacing;
            MoveSpeed = 0f;
            Order = UnitOrder.None;
        }

        public override string ToString() => $"{Id} {Team} at {Position}";
    }
}
