using System.Collections.Generic;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Jungle
{
    /// <summary>
    /// Spawns and respawns jungle camps (docs/BLUEPRINT.md §13). A camp first spawns at its map time; once every
    /// member is dead it comes back after its respawn time. Monsters are neutral, grow with whole minutes of match
    /// time, and carry their gold and experience as kill bounties. The map's Gaoler pits are camps too, using the
    /// catalogue's Gaoler camp and timing. Runs in Cleanup, after deaths.
    /// </summary>
    public sealed class CampSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Cleanup;
        public string Name => "camps";

        /// <summary>Creates the world's camp states from the map. Throws if a camp names an unknown camp kind.</summary>
        public static void Setup(World world, MapDefinition map, MonsterCatalogue catalogue)
        {
            var errors = new List<string>();
            bool reflected = map.Symmetry == MapSymmetry.Reflection;
            for (int i = 0; i < map.Camps.Count; i++)
            {
                CampPlacement p = map.Camps[i];
                if (!catalogue.TryGetCamp(p.Monster, out CampDefinition? camp))
                {
                    errors.Add($"map camp '{p.Id}': unknown camp kind '{p.Monster}'");
                    continue;
                }
                bool mirrored = p.Position.X > map.Centre.X;
                world.Camps.Add(new CampState(p.Id, camp!, p.Position, mirrored,
                    System.Math.Max(1, SimInfo.SecondsToTicks(p.FirstSpawnSeconds)), SimInfo.SecondsToTicks(p.RespawnSeconds), reflected));
            }
            int pit = 0;
            for (int i = 0; i < map.Objectives.Count; i++)
            {
                ObjectivePlacement o = map.Objectives[i];
                if (o.Kind != ObjectiveKind.Gaoler) continue;
                GaolerRules rules = catalogue.Gaoler;
                if (!catalogue.TryGetCamp(rules.Camp, out CampDefinition? gaoler))
                {
                    errors.Add($"map has a Gaoler pit but the monster catalogue names no Gaoler camp (found '{rules.Camp}')");
                    break;
                }
                world.Camps.Add(new CampState($"gaoler.{pit++}", gaoler!, o.Position, o.Position.X > map.Centre.X,
                    System.Math.Max(1, SimInfo.SecondsToTicks(rules.FirstSpawnSeconds)), SimInfo.SecondsToTicks(rules.RespawnSeconds), reflected));
            }
            if (errors.Count > 0) throw new ContentException(errors);
        }

        public void Tick(World world)
        {
            long tick = world.Tick;
            for (int c = 0; c < world.Camps.Count; c++)
            {
                CampState camp = world.Camps[c];
                if (camp.NextSpawnTick > 0)
                {
                    if (tick >= camp.NextSpawnTick) Spawn(world, camp, c);
                    continue;
                }
                if (!AnyAlive(world, camp)) camp.NextSpawnTick = tick + System.Math.Max(1, camp.RespawnTicks);
            }
        }

        public static bool AnyAlive(World world, CampState camp)
        {
            for (int m = 0; m < camp.Members.Length; m++)
                if (world.Units.TryGet(camp.Members[m], out Unit? u) && !u.IsDead) return true;
            return false;
        }

        private static void Spawn(World world, CampState camp, int index)
        {
            camp.NextSpawnTick = 0;
            int minutes = (int)(world.Tick / (SimInfo.TicksPerSecond * 60));
            for (int m = 0; m < camp.Members.Length; m++)
            {
                if (world.Units.Count >= world.Units.Capacity)
                {
                    camp.Members[m] = UnitId.None;
                    continue;
                }
                MonsterDefinition d = camp.Definition.Members[m].Monster;
                Unit u = world.Units.Spawn(TeamId.Neutral, camp.HomeOf(m), d.Radius);
                u.Role = UnitRole.Expendable;
                u.Archetype = d.Id;
                u.Stats.SetBase(StatId.MaxHealth, d.MaxHealth + d.HealthPerMinute * minutes);
                u.Stats.SetBase(StatId.Armor, d.Armor);
                u.Stats.SetBase(StatId.Resist, d.Resist);
                u.Stats.SetBase(StatId.AttackDamage, d.AttackDamage + d.DamagePerMinute * minutes);
                u.Stats.SetBase(StatId.AttackSpeed, d.AttackSpeed);
                u.Stats.SetBase(StatId.AttackRange, d.AttackRange);
                u.Stats.SetBase(StatId.MoveSpeed, d.MoveSpeed);
                u.AutoAttack.ProjectileSpeed = d.ProjectileSpeed;
                u.RestoreFullHealth();
                u.GoldBounty = d.Gold;
                u.ExperienceBounty = d.Experience;
                u.SiegeBountyTicks = SimInfo.SecondsToTicks(d.SiegeSeconds);
                u.Brain.AssignMonster(index, camp.HomeOf(m), world.Tick);
                camp.Members[m] = u.Id;
            }
        }
    }
}
