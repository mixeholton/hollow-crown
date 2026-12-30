using System;
using System.Collections.Generic;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Economy
{
    /// <summary>
    /// Gold, experience, levels and regeneration. For each unit killed this tick (before the death system handles it):
    /// the killer gets the gold bounty if it is a Claimant, and the killer's living Claimants within
    /// <see cref="Progression.ExperienceShareRange"/> of the body, plus a Claimant killer anywhere, split the
    /// experience bounty equally; a siege bounty (the Gaoler) goes to the killer's team, whoever the killer is. A kill
    /// with no killer pays nothing; a Levy denied by its own side (<see cref="Denying"/>) pays little gold, and the other side
    /// a part of the experience.
    /// <para>A Claimant with a seat has no bounty: its fall pays by the rules (<see cref="EconomyRules.KillGold"/>) and
    /// by the score's judgement, so the gold goes to whoever the kill feed names, a Levy's blow or not. Its experience
    /// goes to that Claimant's team, or with no one named to the team of whatever struck the blow.</para>
    /// Regalia that grows does so here (<see cref="RegaliaGrowth"/>), by the same killers and assists; and whoever holds a
    /// piece of the hunt gets more for a monster (<see cref="Hunting"/>).
    /// Living units regenerate health and resource from their regen stats every tick.
    /// </summary>
    public sealed class EconomySystem : ISimSystem
    {
        private const float StepSeconds = (float)SimInfo.SecondsPerTick;

        private readonly EconomyRules? _rules;
        private List<Unit>? _sharers;

        /// <param name="rules">What a Claimant's fall pays; nothing if none.</param>
        public EconomySystem(EconomyRules? rules = null) => _rules = rules;

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "economy";

        public void Tick(World world)
        {
            if (_sharers == null) _sharers = new List<Unit>(world.Units.Capacity);

            foreach (Unit unit in world.Units)
            {
                if (unit.IsOther)
                {
                    if (!unit.IsAway && Shown(world, unit)) world.Score.Show(unit);
                    continue; // paid, mended and grown in the first body
                }
                if (unit.Role == UnitRole.Claimant)
                {
                    RegaliaGrowth.Tick(unit, world.Tick);
                    Draughts.Tick(unit, world.Tick);
                    Brawn.Tick(unit);
                    if (unit.Regalia.Trades is { Count: > 0 } trades && world.Shop?.CanShop(unit) != true) trades.Forget();
                    if (Shown(world, unit)) world.Score.Show(unit);
                }
                unit.Fester.Pass(world.Tick);
                if (unit.IsDead)
                {
                    if (!unit.DeathProcessed) PayForKill(world, unit);
                    continue;
                }
                Regenerate(unit);
                if (unit.Role == UnitRole.Claimant) Healing.Tick(unit, world.Tick);
            }
        }

        private static bool Shown(World world, Unit unit) => world.CanSee(unit.Team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1, unit);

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
            world.Units.TryGet(victim.Killer, out Unit? killer);
            if (_rules != null && victim.Seat >= 0)
            {
                Unit? credited = PayForClaimant(world, victim, _rules);
                if (credited != null) killer = credited;
                if (killer != null) ShareExperience(world, victim, killer.Team, killer, _rules.KillExperiencePerLevel * victim.Stats.Level);
                return;
            }
            if (killer == null) return;
            int gold = GoldFor(killer, victim);
            if (gold > 0) world.Tally.Pay(killer, gold);
            if (killer.Team == victim.Team)
            {
                TeamId other = victim.Team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1;
                ShareExperience(world, victim, other, null, victim.ExperienceBounty * Denying.ExperienceShare);
                return;
            }
            if (gold > 0)
            {
                world.Tally.LastHit(killer);
                if (victim.Role == UnitRole.Expendable) RegaliaGrowth.Count(killer, GrowsWith.Blows);
            }
            if (victim.Brain.Kind == BrainKind.Monster)
            {
                Jungle.CampState camp = world.Camps[victim.Brain.Group];
                if (camp.Great != Jungle.GreatMonster.None) world.Boons?.Give(world, camp, killer.Team);
                else Restore(world, killer, camp.Definition.Kind(victim.Archetype));
            }
            ShareExperience(world, victim, killer.Team, killer, victim.ExperienceBounty);
            if (!Hunting.EndsCamp(world, victim)) return;
            foreach (Unit unit in world.Units)
                if (Shares(unit, victim, killer.Team, killer)) RegaliaGrowth.Count(unit, GrowsWith.Camps);
        }

        /// <summary>A hart gives whoever strikes it down some health and resource back.</summary>
        private static void Restore(World world, Unit killer, Jungle.MonsterDefinition? fallen)
        {
            if (fallen == null || killer.Role != UnitRole.Claimant || killer.IsDead) return;
            world.Combat.Heal(null, killer, killer.MaxHealth * fallen.Mends);
            killer.AddResource(killer.Stats.Get(StatId.MaxResource) * fallen.Fills);
        }

        /// <summary>
        /// What <paramref name="killer"/> is paid for the last blow on one without a seat, and what players are told of it: the
        /// bounty, more of it for whoever hunts, little for a Levy of its own side.
        /// </summary>
        public static int GoldFor(Unit killer, Unit victim)
        {
            if (killer.Role != UnitRole.Claimant || victim.GoldBounty <= 0) return 0;
            float share = killer.Team == victim.Team ? victim.Brain.Kind == BrainKind.Levy ? Denying.GoldShare : 0f :
                victim.Brain.Kind == BrainKind.Monster ? 1f + Hunting.Bounty(killer) : 1f;
            return (int)MathF.Round(victim.GoldBounty * share);
        }

        /// <summary>Pays the kill and the assists as the score will count them this tick; returns who got the kill.</summary>
        private static Unit? PayForClaimant(World world, Unit victim, EconomyRules rules)
        {
            MatchScore score = world.Score;
            Fall fall = score.Judge(victim, world.Tick);
            if (fall.Killer == MatchScore.NoSeat || !world.Units.TryGet(score.UnitAt(fall.Killer), out Unit? killer)) return null;
            world.Tally.Pay(killer, rules.KillGold);
            RegaliaGrowth.Count(killer, GrowsWith.Falls);

            int helpers = 0;
            for (int s = 0; s < score.SeatCount; s++)
                if ((fall.Assists & (1 << s)) != 0) helpers++;
            for (int s = 0; s < score.SeatCount; s++)
                if ((fall.Assists & (1 << s)) != 0 && world.Units.TryGet(score.UnitAt(s), out Unit? helper))
                {
                    world.Tally.Pay(helper, rules.AssistGold / helpers);
                    RegaliaGrowth.Count(helper, GrowsWith.Falls);
                }
            return killer;
        }

        /// <summary>Splits <paramref name="experience"/> among <paramref name="team"/>'s living Claimants near the body, and <paramref name="killer"/> anywhere.</summary>
        private void ShareExperience(World world, Unit victim, TeamId team, Unit? killer, float experience)
        {
            if (!(experience > 0f)) return;
            List<Unit> sharers = _sharers!;
            sharers.Clear();
            foreach (Unit unit in world.Units) if (Shares(unit, victim, team, killer)) sharers.Add(unit);
            if (sharers.Count == 0) return;

            float share = experience / sharers.Count;
            bool hunted = victim.Brain.Kind == BrainKind.Monster;
            for (int i = 0; i < sharers.Count; i++) GrantExperience(sharers[i], hunted ? share * (1f + Hunting.Bounty(sharers[i])) : share);
        }

        /// <summary>A living Claimant of the team near the body, or the killer wherever it is.</summary>
        private static bool Shares(Unit unit, Unit victim, TeamId team, Unit? killer) =>
            unit.IsPerson && !unit.IsDead && unit.Team == team && (unit == killer?.Whole || unit.IsNear(victim.Position, Progression.ExperienceShareRange));

        private static void LevelUp(Unit unit)
        {
            float oldMaxHealth = unit.Stats.Get(StatId.MaxHealth);
            float oldMaxResource = unit.Stats.Get(StatId.MaxResource);
            unit.Stats.Level++;
            unit.SkillPoints++;
            Spells.SpellCatalogue.Grow(unit);
            // Growth fills in: levelling up never lowers the share of health or resource a unit has.
            unit.Fill(unit.Stats.Get(StatId.MaxHealth) - oldMaxHealth);
            unit.AddResource(System.Math.Max(0f, unit.Stats.Get(StatId.MaxResource) - oldMaxResource));
        }

        private static void Regenerate(Unit unit)
        {
            unit.Mend(unit.Stats.Get(StatId.HealthRegen) * StepSeconds);
            float resourceRegen = unit.Stats.Get(StatId.ResourceRegen);
            if (resourceRegen > 0f) unit.AddResource(resourceRegen * StepSeconds);
        }
    }
}
