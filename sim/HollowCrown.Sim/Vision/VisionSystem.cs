using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Vision
{
    /// <summary>
    /// Rebuilds fog of war every <see cref="UpdateTicks"/> ticks (10 Hz) from every living unit's sight range, then
    /// stores on each unit which teams can see it (<see cref="Unit.VisibleMask"/>). Between updates the masks stand,
    /// so a unit that walks into the open is seen at most 0.1 s late. Without <see cref="World.Vision"/> it does
    /// nothing and everyone sees everything.
    /// </summary>
    public sealed class VisionSystem : ISimSystem
    {
        public const int UpdateTicks = 3;

        public SimPhase Phase => SimPhase.Vision;
        public string Name => "vision";

        public void Tick(World world)
        {
            world.Lanterns.Expire(world.Tick); // every tick, fog or no fog, so lantern slots free up on time
            VisionGrid? grid = world.Vision;
            if (grid == null || world.Tick % UpdateTicks != 1 % UpdateTicks) return;

            long tick = world.Tick;
            VisionSources lanterns = world.Lanterns;
            grid.BeginUpdate();
            foreach (Areas.GroundArea area in world.Areas)
                if (area.IsDark && tick < area.EndTick) grid.Shroud(area.Center, area.Radius, area.Slot);
            for (int i = 0; i < world.Terrain.Capacity; i++)
                if (world.Terrain.IsActive(i) && world.Terrain.IsCloth(i) && tick < world.Terrain.ExpiresAt(i)) grid.Curtain(world.Terrain.End(i, false), world.Terrain.End(i, true));
            foreach (Unit unit in world.Units)
            {
                if (unit.IsDead || !(unit.SightRange > 0f)) continue;
                float sight = unit.SightRange * (1f - unit.Statuses.Strongest(StatusKind.Nearsight, tick)); // Vesper's darkness
                if (sight > 0f) grid.Reveal(unit.Team, unit.Position, sight);
            }
            for (int i = 0; i < lanterns.Capacity; i++)
                if (lanterns.IsActive(i)) grid.Reveal(lanterns.TeamAt(i), lanterns.CentreAt(i), lanterns.RadiusAt(i));

            Objectives.CrownState? crown = world.Crown;
            UnitId carrier = crown != null && crown.Status == Objectives.CrownStatus.Carried ? crown.Carrier : UnitId.None;
            foreach (Unit unit in world.Units)
            {
                if (unit.Id == carrier)
                {
                    unit.VisibleMask = Unit.VisibleToTeam1 | Unit.VisibleToTeam2; // the Crowned one hides from nobody
                    Watch(unit, tick);
                    continue;
                }
                if (unit.Hidden.IsActive)
                {
                    unit.VisibleMask = unit.Team == TeamId.Team1 ? Unit.VisibleToTeam1 : Unit.VisibleToTeam2; // inside a Levy
                    Watch(unit, tick);
                    continue;
                }
                byte mask = 0;
                if (unit.Team == TeamId.Team1 || (grid.Sees(TeamId.Team1, unit.Position) && Finds(world, TeamId.Team1, unit))) mask |= Unit.VisibleToTeam1;
                if (unit.Team == TeamId.Team2 || (grid.Sees(TeamId.Team2, unit.Position) && Finds(world, TeamId.Team2, unit))) mask |= Unit.VisibleToTeam2;
                unit.VisibleMask = mask;
                Watch(unit, tick);
            }
        }

        /// <summary>
        /// Whether a team that sees the ground a unit is on makes it out: a hidden device only with a living Claimant
        /// near it, or in the light of a lantern or a candle of its own.
        /// </summary>
        private static bool Finds(World world, TeamId team, Unit unit)
        {
            float near = unit.Summon.Kind == Summons.SummonKind.Snare ? Summons.SnareSystem.HiddenBeyond : unit.Device.Definition?.HiddenBeyond ?? 0f;
            if (!(near > 0f)) return true;
            VisionSources lanterns = world.Lanterns;
            for (int i = 0; i < lanterns.Capacity; i++)
                if (lanterns.IsActive(i) && lanterns.TeamAt(i) == team && Within(lanterns.CentreAt(i), unit.Position, lanterns.RadiusAt(i))) return true;
            foreach (Unit other in world.Units)
            {
                if (other.Team != team || other.IsDead) continue;
                float reach = other.Role == UnitRole.Claimant ? near : other.Device.Definition?.Lights == true ? other.SightRange : 0f;
                if (reach > 0f && Within(other.Position, unit.Position, reach)) return true;
            }
            return false;
        }

        private static bool Within(Core.Vec2 a, Core.Vec2 b, float distance) => Core.Vec2.DistanceSquared(a, b) <= distance * distance;

        /// <summary>Since when the other team has had its eyes on a Claimant (<see cref="Unit.SeenSinceTick"/>).</summary>
        private static void Watch(Unit unit, long tick)
        {
            if (unit.Role != UnitRole.Claimant) return;
            byte others = unit.Team == TeamId.Team1 ? Unit.VisibleToTeam2 : Unit.VisibleToTeam1;
            if ((unit.VisibleMask & others) == 0) unit.SeenSinceTick = 0;
            else if (unit.SeenSinceTick == 0) unit.SeenSinceTick = tick;
        }
    }
}
