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
    /// time, and carry their gold and experience as kill bounties. The pits of the Gaoler and of the King's Hound are
    /// camps too, with the camp and timing the catalogue names for each. Runs in Cleanup, after deaths.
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
            AddPits(world, map, ObjectiveKind.Gaoler, GreatMonster.Gaoler, catalogue.Gaoler, catalogue, errors);
            AddPits(world, map, ObjectiveKind.Hound, GreatMonster.Hound, catalogue.Hound, catalogue, errors);
            if (errors.Count > 0) throw new ContentException(errors);
            world.Boons = new Boons(catalogue.Hound, catalogue.Gaoler, world.NewModifierSource());
        }

        private static void AddPits(World world, MapDefinition map, ObjectiveKind kind, GreatMonster monster, PitRules rules,
                                    MonsterCatalogue catalogue, List<string> errors)
        {
            int pit = 0;
            for (int i = 0; i < map.Objectives.Count; i++)
            {
                ObjectivePlacement o = map.Objectives[i];
                if (o.Kind != kind) continue;
                if (rules.Camps.Length == 0)
                {
                    errors.Add($"map has a {kind} pit but the monster catalogue names no kind of {kind}");
                    return;
                }
                var kinds = new CampDefinition[rules.Camps.Length];
                for (int k = 0; k < kinds.Length; k++) kinds[k] = catalogue.TryGetCamp(rules.Camps[k], out CampDefinition? camp) ? camp! : new CampDefinition();
                long first = System.Math.Max(1, SimInfo.SecondsToTicks(rules.FirstSpawnSeconds));
                var state = new CampState($"{(monster == GreatMonster.Gaoler ? "gaoler" : "hound")}.{pit++}", kinds, o.Position, o.Position.X > map.Centre.X,
                    first, SimInfo.SecondsToTicks(rules.RespawnSeconds), map.Symmetry == MapSymmetry.Reflection, monster, SimInfo.SecondsToTicks(rules.ElderFromSeconds));
                state.Await(first, world.Rng);
                world.Camps.Add(state);
            }
        }

        public void Tick(World world)
        {
            long tick = world.Tick;
            world.Boons?.Tick(world);
            for (int c = 0; c < world.Camps.Count; c++)
            {
                CampState camp = world.Camps[c];
                if (camp.NextSpawnTick > 0)
                {
                    if (tick >= camp.NextSpawnTick) Spawn(world, camp, c);
                    continue;
                }
                if (!AnyAlive(world, camp)) camp.Await(tick + System.Math.Max(1, camp.RespawnTicks), world.Rng);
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
            PitRules? elder = !camp.IsElder ? null : camp.Great == GreatMonster.Hound ? world.Boons!.Hound : world.Boons!.Gaoler;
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
                u.Stats.SetBase(StatId.MaxHealth, (d.MaxHealth + d.HealthPerMinute * minutes) * (elder?.ElderHealth ?? 1f));
                u.Stats.SetBase(StatId.Armor, d.Armor);
                u.Stats.SetBase(StatId.Resist, d.Resist);
                u.Stats.SetBase(StatId.AttackDamage, (d.AttackDamage + d.DamagePerMinute * minutes) * (elder?.ElderDamage ?? 1f));
                u.Stats.SetBase(StatId.AttackSpeed, d.AttackSpeed);
                u.Stats.SetBase(StatId.AttackRange, d.AttackRange);
                u.Stats.SetBase(StatId.MoveSpeed, d.MoveSpeed);
                u.AutoAttack.ProjectileSpeed = d.ProjectileSpeed;
                u.RestoreFullHealth();
                u.GoldBounty = d.Gold;
                u.ExperienceBounty = d.Experience;
                u.Brain.AssignMonster(index, camp.HomeOf(m), world.Tick);
                camp.Members[m] = u.Id;
            }
        }
    }
}
