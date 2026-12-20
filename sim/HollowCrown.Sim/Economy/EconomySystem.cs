using System.Collections.Generic;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Economy
{
    /// <summary>
    /// Gold, experience, levels and regeneration. For each unit killed this tick (before the death system handles it):
    /// the killer gets the gold bounty if it is a Claimant, and the killer's living Claimants within
    /// <see cref="Progression.ExperienceShareRange"/> of the body, plus a Claimant killer anywhere, split the
    /// experience bounty equally; a siege bounty (the Gaoler) goes to the killer's team, whoever the killer is. A kill
    /// with no killer pays nothing. Living units regenerate health and resource
    /// from their regen stats every tick.
    /// </summary>
    public sealed class EconomySystem : ISimSystem
    {
        private const float StepSeconds = (float)SimInfo.SecondsPerTick;

        private List<Unit>? _sharers;

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "economy";

        public void Tick(World world)
        {
            if (_sharers == null) _sharers = new List<Unit>(world.Units.Capacity);

            foreach (Unit unit in world.Units)
            {
                if (unit.IsDead)
                {
                    if (!unit.DeathProcessed) PayForKill(world, unit);
                    continue;
                }
                Regenerate(unit);
            }
        }

        /// <summary>Adds experience and applies any level-ups it earns. Claimants and anyone else alike.</summary>
        public static void GrantExperience(Unit unit, float amount)
        {
            if (!(amount > 0f) || float.IsInfinity(amount)) return;
            unit.Experience += amount;
            int target = Progression.LevelFor(unit.Experience);
            while (unit.Stats.Level < target) LevelUp(unit);
        }

        private void PayForKill(World world, Unit victim)
        {
            if (!world.Units.TryGet(victim.Killer, out Unit? killer)) return;

            if (killer.Role == UnitRole.Claimant && victim.GoldBounty > 0) killer.Gold += victim.GoldBounty;
            if (victim.SiegeBountyTicks > 0) world.GrantSiege(killer.Team, victim.SiegeBountyTicks);
            if (!(victim.ExperienceBounty > 0f)) return;

            List<Unit> sharers = _sharers!;
            sharers.Clear();
            float rangeSquared = Progression.ExperienceShareRange * Progression.ExperienceShareRange;
            foreach (Unit unit in world.Units)
            {
                if (unit.Role != UnitRole.Claimant || unit.IsDead || unit.Team != killer.Team) continue;
                if (unit == killer || Core.Vec2.DistanceSquared(unit.Position, victim.Position) <= rangeSquared) sharers.Add(unit);
            }
            if (sharers.Count == 0) return;

            float share = victim.ExperienceBounty / sharers.Count;
            for (int i = 0; i < sharers.Count; i++) GrantExperience(sharers[i], share);
        }

        private static void LevelUp(Unit unit)
        {
            float oldMaxHealth = unit.Stats.Get(StatId.MaxHealth);
            float oldMaxResource = unit.Stats.Get(StatId.MaxResource);
            unit.Stats.Level++;
            unit.SkillPoints++;
            // Growth fills in: levelling up never lowers the share of health or resource a unit has.
            unit.Health += System.Math.Max(0f, unit.Stats.Get(StatId.MaxHealth) - oldMaxHealth);
            unit.AddResource(System.Math.Max(0f, unit.Stats.Get(StatId.MaxResource) - oldMaxResource));
        }

        private static void Regenerate(Unit unit)
        {
            float healthRegen = unit.Stats.Get(StatId.HealthRegen);
            if (healthRegen > 0f && unit.Health > 0f)
            {
                float max = unit.Stats.Get(StatId.MaxHealth);
                float health = unit.Health + healthRegen * StepSeconds;
                unit.Health = health > max ? max : health;
            }
            float resourceRegen = unit.Stats.Get(StatId.ResourceRegen);
            if (resourceRegen > 0f) unit.AddResource(resourceRegen * StepSeconds);
        }
    }
}
