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
            VisionGrid? grid = world.Vision;
            if (grid == null || world.Tick % UpdateTicks != 1 % UpdateTicks) return;

            grid.BeginUpdate();
            foreach (Unit unit in world.Units)
                if (!unit.IsDead && unit.SightRange > 0f) grid.Reveal(unit.Team, unit.Position, unit.SightRange);

            Objectives.CrownState? crown = world.Crown;
            UnitId carrier = crown != null && crown.Status == Objectives.CrownStatus.Carried ? crown.Carrier : UnitId.None;
            foreach (Unit unit in world.Units)
            {
                if (unit.Id == carrier)
                {
                    unit.VisibleMask = Unit.VisibleToTeam1 | Unit.VisibleToTeam2; // the Crowned one hides from nobody
                    continue;
                }
                if (unit.Hidden.IsActive)
                {
                    unit.VisibleMask = unit.Team == TeamId.Team1 ? Unit.VisibleToTeam1 : Unit.VisibleToTeam2; // inside a Levy
                    continue;
                }
                byte mask = 0;
                if (unit.Team == TeamId.Team1 || grid.Sees(TeamId.Team1, unit.Position)) mask |= Unit.VisibleToTeam1;
                if (unit.Team == TeamId.Team2 || grid.Sees(TeamId.Team2, unit.Position)) mask |= Unit.VisibleToTeam2;
                unit.VisibleMask = mask;
            }
        }
    }
}
