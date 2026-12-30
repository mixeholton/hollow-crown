using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Structures
{
    /// <summary>
    /// Keeps structures honest (docs/BLUEPRINT.md §13): Bulwarks fall in order, outermost first, so a Bulwark is
    /// invulnerable while a lower-tier Bulwark of its team still stands on its lane. Those on no lane guard the Throne:
    /// they and the knight (<see cref="KnightSystem"/>) are invulnerable until one of the team's lanes has lost every Bulwark,
    /// and the Throne is until then and while one of them or the knight stands. A fallen structure's footprint opens again for walking.
    /// When a Throne falls the match ends: the other team wins, or it is a draw if both fell on the same tick.
    /// Runs in Cleanup, after the tick's deaths.
    /// </summary>
    public sealed class StructureRulesSystem : ISimSystem
    {
        private readonly Core.Vec2[] _footprint = new Core.Vec2[4];

        public SimPhase Phase => SimPhase.Cleanup;
        public string Name => "structure rules";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                if (!unit.IsDead || !unit.Brain.FootprintBlocked || world.Navigation == null) continue;
                world.Navigation.SetBlocked(StructureSetup.Footprint(world.Navigation, unit, _footprint), false);
                unit.Brain.FootprintBlocked = false;
            }
            UpdateProtection(world);
            CheckForWinner(world);
        }

        private static void CheckForWinner(World world)
        {
            bool team1Fell = false, team2Fell = false;
            foreach (Unit unit in world.Units)
            {
                if (unit.Brain.Kind != BrainKind.Throne || !unit.IsDead) continue;
                if (unit.Team == TeamId.Team1) team1Fell = true;
                else if (unit.Team == TeamId.Team2) team2Fell = true;
            }
            if (team1Fell && team2Fell) world.End(MatchResult.Draw);
            else if (team1Fell) world.End(MatchResult.Team2Won);
            else if (team2Fell) world.End(MatchResult.Team1Won);
        }

        public static void UpdateProtection(World world)
        {
            foreach (Unit unit in world.Units)
            {
                BrainKind kind = unit.Brain.Kind;
                if (unit.IsDead) continue;
                if (kind == BrainKind.Knight) unit.IsInvulnerable = !HasBrokenLane(world, unit.Team);
                if (unit.Role != UnitRole.Structure) continue;
                if (kind == BrainKind.Bulwark && unit.Brain.Lane != null) unit.IsInvulnerable = HasStandingOuterBulwark(world, unit);
                else if (kind == BrainKind.Bulwark) unit.IsInvulnerable = !HasBrokenLane(world, unit.Team);
                else if (kind == BrainKind.Throne) unit.IsInvulnerable = !HasBrokenLane(world, unit.Team) || HasGuard(world, unit.Team);
            }
        }

        private static bool HasStandingOuterBulwark(World world, Unit bulwark)
        {
            foreach (Unit other in world.Units)
            {
                if (other.Brain.Kind != BrainKind.Bulwark || other.IsDead || other.Team != bulwark.Team) continue;
                if (other.Brain.LaneHash == bulwark.Brain.LaneHash && other.Brain.Tier < bulwark.Brain.Tier) return true;
            }
            return false;
        }

        private static bool HasGuard(World world, TeamId team)
        {
            foreach (Unit unit in world.Units)
                if (unit.Team == team && !unit.IsDead && (unit.Brain.Kind == BrainKind.Knight || (unit.Brain.Kind == BrainKind.Bulwark && unit.Brain.Lane == null))) return true;
            return false;
        }

        /// <summary>True if some lane that has Bulwarks of <paramref name="team"/> has none of them standing.</summary>
        private static bool HasBrokenLane(World world, TeamId team)
        {
            foreach (Unit lane in world.Units)
            {
                if (lane.Brain.Kind != BrainKind.Bulwark || lane.Team != team) continue;
                bool anyStanding = false;
                foreach (Unit other in world.Units)
                    if (other.Brain.Kind == BrainKind.Bulwark && other.Team == team && !other.IsDead && other.Brain.LaneHash == lane.Brain.LaneHash)
                    {
                        anyStanding = true;
                        break;
                    }
                if (!anyStanding) return true;
            }
            return false;
        }
    }
}
