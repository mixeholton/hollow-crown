using System.Collections.Generic;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Structures
{
    /// <summary>A team's knight: where it stands, whether it does, and when it gets up again. Hashed.</summary>
    public sealed class KnightState
    {
        public readonly TeamId Team;
        /// <summary>Where it stands when nobody comes: in the gate, between the Bulwarks that guard the Throne.</summary>
        public readonly Vec2 Home;
        public UnitId Unit { get; internal set; } = UnitId.None;
        /// <summary>When it gets up; 0 while it stands.</summary>
        public long NextSpawnTick { get; internal set; }

        public KnightState(TeamId team, Vec2 home) => (Team, Home) = (team, home);

        public static bool IsUp(World world, KnightState knight) => world.Units.TryGet(knight.Unit, out Unit? u) && !u.IsDead;
    }

    /// <summary>
    /// The Empty Harness (docs/BLUEPRINT.md §13): a suit of armour that guards its team's Throne, which nobody can hurt
    /// while it stands (<see cref="StructureRulesSystem"/>; it cannot be hurt itself until one of the team's lanes is open).
    /// It strikes at whoever comes within <see cref="Watch"/> of its post: first at one who struck it or hurt a Claimant of
    /// its team near by, then at Levies, then at Claimants. It lets go of whoever is further than <see cref="Leash"/> from
    /// there, walks back and mends itself when nobody has struck it for a while. Fallen, it gets up again after a long time.
    /// It grows with every minute, wounded or not.
    /// </summary>
    public sealed class KnightSystem : ISimSystem
    {
        /// <summary>Its id in content/structures/structures.json; a match without one has no knights.</summary>
        public const string Id = "guard.empty_harness";
        public const float Watch = 8f, Leash = 10f, HomeReach = 0.4f;
        /// <summary>How far before the line between the two guards it stands, on the Throne's side.</summary>
        public const float Behind = 2.5f;
        public const float MendsAfterSeconds = 6f, MendsPerSecond = 0.05f;
        private const int RankOffender = 0, RankExpendable = 1, RankClaimant = 2, RankNone = int.MaxValue;

        private readonly StructureDefinition? _knight;
        private List<Unit>? _nearby;

        public KnightSystem(StructureCatalogue catalogue) => catalogue.TryGet(Id, out _knight);

        public SimPhase Phase => SimPhase.Ai;
        public string Name => "knights";

        /// <summary>Puts a knight before each Throne that has guards; after the structures, before anybody else.</summary>
        public static void Setup(World world, MapDefinition map, StructureCatalogue catalogue)
        {
            if (!catalogue.TryGet(Id, out StructureDefinition? knight)) return;
            foreach (StructurePlacement throne in map.Structures)
            {
                if (throne.Kind != StructureKind.Throne || !TryHome(map, throne, out Vec2 home)) continue;
                var state = new KnightState(throne.Team, home);
                world.Knights.Add(state);
                Spawn(world, state, knight!);
            }
            StructureRulesSystem.UpdateProtection(world);
        }

        /// <summary>The post of the knight before <paramref name="throne"/>; false for one without guards, which has none.</summary>
        public static bool TryHome(MapDefinition map, StructurePlacement throne, out Vec2 home)
        {
            Vec2 guards = Vec2.Zero;
            int count = 0;
            foreach (StructurePlacement s in map.Structures)
                if (s.Kind == StructureKind.Bulwark && s.Lane.Length == 0 && s.Team == throne.Team) (guards, count) = (guards + s.Position, count + 1);
            Vec2 gate = count == 0 ? throne.Position : guards * (1f / count);
            home = gate + (throne.Position - gate).Normalized * Behind;
            return count > 0;
        }

        public void Tick(World world)
        {
            if (_knight == null) return;
            for (int i = 0; i < world.Knights.Count; i++)
            {
                KnightState state = world.Knights[i];
                if (KnightState.IsUp(world, state))
                {
                    world.Units.TryGet(state.Unit, out Unit? unit);
                    Grow(world, unit!, _knight);
                    Guard(world, unit!, state);
                }
                else if (state.NextSpawnTick == 0) state.NextSpawnTick = world.Tick + SimInfo.SecondsToTicks(_knight.RespawnSeconds);
                else if (world.Tick >= state.NextSpawnTick && world.Units.Count < world.Units.Capacity) Spawn(world, state, _knight);
            }
        }

        private static void Spawn(World world, KnightState state, StructureDefinition d)
        {
            Unit u = world.Units.Spawn(state.Team, state.Home, d.Radius);
            u.Role = UnitRole.Expendable;
            u.Archetype = d.Id;
            float minutes = Minutes(world);
            u.Stats.SetBase(StatId.MaxHealth, d.MaxHealth + d.HealthPerMinute * minutes);
            u.Stats.SetBase(StatId.Armor, d.Armor);
            u.Stats.SetBase(StatId.Resist, d.Resist);
            u.Stats.SetBase(StatId.AttackDamage, d.AttackDamage + d.DamagePerMinute * minutes);
            u.Stats.SetBase(StatId.AttackSpeed, d.AttackSpeed);
            u.Stats.SetBase(StatId.AttackRange, d.AttackRange);
            u.Stats.SetBase(StatId.MoveSpeed, d.MoveSpeed);
            u.RestoreFullHealth();
            u.GoldBounty = d.Gold;
            u.ExperienceBounty = d.Experience;
            u.SightRange = d.Sight;
            u.Brain.AssignKnight(state.Home);
            u.IsInvulnerable = true; // until the rules look at it, at this tick's end
            state.Unit = u.Id;
            state.NextSpawnTick = 0;
        }

        private static float Minutes(World world) => world.Tick / (SimInfo.TicksPerSecond * 60);

        private static void Grow(World world, Unit unit, StructureDefinition d)
        {
            if (world.Tick % (SimInfo.TicksPerSecond * 60) != 0) return;
            float before = unit.Stats.Get(StatId.MaxHealth);
            unit.Stats.SetBase(StatId.MaxHealth, d.MaxHealth + d.HealthPerMinute * Minutes(world));
            unit.Stats.SetBase(StatId.AttackDamage, d.AttackDamage + d.DamagePerMinute * Minutes(world));
            unit.Fill(unit.Stats.Get(StatId.MaxHealth) - before);
        }

        private void Guard(World world, Unit unit, KnightState state)
        {
            Unit? target = null;
            if (unit.Order.Type == OrderType.Attack && world.Units.TryGet(unit.Order.Target, out Unit? t) && Targeting.IsHostile(world, unit, t) &&
                Vec2.Distance(t.Position, state.Home) <= Leash) target = t;
            if (target == null || world.Tick >= unit.Brain.NextScanTick)
            {
                unit.Brain.NextScanTick = world.Tick + LevySystem.ScanTicks;
                target = Find(world, unit, state, target == null ? RankNone : Rank(world, unit, target)) ?? target;
            }
            if (target != null)
            {
                if (unit.Order.Type != OrderType.Attack || unit.Order.Target != target.Id) unit.Order = UnitOrder.AttackUnit(target.Id);
                return;
            }
            if (world.Tick - unit.LastAttackedAtTick > SimInfo.SecondsToTicks(MendsAfterSeconds))
                unit.Mend(unit.Stats.Get(StatId.MaxHealth) * MendsPerSecond * (float)SimInfo.SecondsPerTick);
            if (Vec2.Distance(unit.Position, state.Home) <= HomeReach) unit.Order = UnitOrder.None;
            else if (unit.Order.Type != OrderType.Move || unit.Order.Point != state.Home) unit.Order = UnitOrder.MoveTo(state.Home);
        }

        /// <summary>The best enemy near its post of a rank before <paramref name="below"/>; null if there is none.</summary>
        private Unit? Find(World world, Unit unit, KnightState state, int below)
        {
            List<Unit> nearby = _nearby ??= new List<Unit>(world.Units.Capacity);
            world.Spatial.QueryCircle(state.Home, Watch, nearby);
            Unit? best = null;
            int bestRank = below;
            float bestDistance = float.MinValue; // one of the same rank as the one it has is not enough
            for (int i = 0; i < nearby.Count; i++)
            {
                Unit other = nearby[i];
                if (!Targeting.IsHostile(world, unit, other) || other.Role == UnitRole.Structure) continue;
                int rank = Rank(world, unit, other);
                float distance = unit.EdgeDistanceTo(other);
                if (best == null ? rank >= bestRank : !Targeting.Beats(rank, distance, other, bestRank, bestDistance, best)) continue;
                (best, bestRank, bestDistance) = (other, rank, distance);
            }
            return best;
        }

        private static int Rank(World world, Unit unit, Unit enemy)
        {
            if (enemy.Role != UnitRole.Claimant) return RankExpendable;
            bool struckIt = unit.LastAttacker == enemy.Id && world.Tick - unit.LastAttackedAtTick <= Targeting.CallForHelpTicks;
            return struckIt || Targeting.HasHurtAnAllyNearby(world, unit, enemy, Watch) ? RankOffender : RankClaimant;
        }
    }
}
