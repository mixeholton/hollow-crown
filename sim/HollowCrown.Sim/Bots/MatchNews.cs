using HollowCrown.Sim.Core;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// What every player knows without seeing it, from the timers and announcements on screen (docs/BLUEPRINT.md
    /// §6.1): when and where the Hollow Crown appears, whether it lies on the ground, and who wears it (the Crowned
    /// one is seen by both teams, so its position is public too). The same for both teams; copied, never referenced.
    /// </summary>
    public sealed class MatchNews
    {
        public bool HasCrown { get; private set; }
        public CrownStatus CrownStatus { get; private set; }
        public long CrownSpawnTick { get; private set; } = long.MaxValue;
        /// <summary>The dais before it appears, where it lies, or the carrier's position while worn.</summary>
        public Vec2 CrownPosition { get; private set; }
        public TeamId CrownHolder { get; private set; } = TeamId.Neutral;
        public UnitId CrownCarrier { get; private set; } = UnitId.None;

        internal void Update(World world)
        {
            CrownState? crown = world.Crown;
            HasCrown = crown != null;
            if (crown == null) return;
            CrownStatus = crown.Status;
            CrownSpawnTick = crown.SpawnTick;
            CrownHolder = crown.Holder;
            CrownCarrier = crown.Status == CrownStatus.Carried ? crown.Carrier : UnitId.None;
            CrownPosition = crown.Position;
            if (crown.Status == CrownStatus.Carried && world.Units.TryGet(crown.Carrier, out Unit? carrier))
                CrownPosition = carrier.Position;
        }
    }
}
