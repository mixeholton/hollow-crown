using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Structures
{
    /// <summary>
    /// Puts a map's Bulwarks and Thrones into a world at match start, with stats from the catalogue
    /// ("bulwark.tier{n}", "throne"). With navigation, each structure's footprint (its body plus the grid's
    /// clearance, as a square) is shut so units walk around it; <see cref="StructureRulesSystem"/> opens it again
    /// when the structure falls.
    /// </summary>
    public static class StructureSetup
    {
        public static void SpawnAll(World world, MapDefinition map, StructureCatalogue catalogue)
        {
            for (int i = 0; i < map.Structures.Count; i++)
            {
                StructurePlacement p = map.Structures[i];
                bool throne = p.Kind == StructureKind.Throne;
                StructureDefinition d = catalogue.Get(throne ? "throne" : $"bulwark.tier{p.Tier}");

                Unit u = world.Units.Spawn(p.Team, p.Position, d.Radius);
                u.Role = UnitRole.Structure;
                u.Archetype = d.Id;
                u.Stats.SetBase(StatId.MaxHealth, d.MaxHealth);
                u.Stats.SetBase(StatId.Armor, d.Armor);
                u.Stats.SetBase(StatId.Resist, d.Resist);
                u.Stats.SetBase(StatId.AttackDamage, d.AttackDamage);
                u.Stats.SetBase(StatId.AttackSpeed, d.AttackSpeed);
                u.Stats.SetBase(StatId.AttackRange, d.AttackRange);
                u.AutoAttack.ProjectileSpeed = d.ProjectileSpeed;
                u.RestoreFullHealth();
                u.GoldBounty = d.Gold;
                u.SightRange = d.Sight;

                BrainKind kind = throne ? BrainKind.Throne : (d.Attacks ? BrainKind.Bulwark : BrainKind.None);
                u.Brain.AssignStructure(kind, throne ? null : map.FindLane(p.Lane), p.Tier, d.AttackDamage, d.DamagePerMinute);
                if (world.Navigation != null)
                {
                    world.Navigation.SetBlocked(Footprint(world.Navigation, u, new Vec2[4]), true);
                    u.Brain.FootprintBlocked = true;
                }
            }
            StructureRulesSystem.UpdateProtection(world);
        }

        /// <summary>
        /// The square of grid cells a structure shuts (its body grown by the grid's clearance), written into
        /// <paramref name="corners"/> (length 4) so the rules system can reuse one buffer.
        /// </summary>
        public static Vec2[] Footprint(NavGrid nav, Unit structure, Vec2[] corners) =>
            Footprint(nav, structure.Position, structure.Radius, corners);

        /// <summary>The same square for a structure of <paramref name="radius"/> at <paramref name="c"/>: what a client
        /// shuts in its own copy of the grid.</summary>
        public static Vec2[] Footprint(NavGrid nav, Vec2 c, float radius, Vec2[] corners)
        {
            float h = radius + nav.Clearance;
            corners[0] = new Vec2(c.X - h, c.Y - h);
            corners[1] = new Vec2(c.X + h, c.Y - h);
            corners[2] = new Vec2(c.X + h, c.Y + h);
            corners[3] = new Vec2(c.X - h, c.Y + h);
            return corners;
        }
    }
}
