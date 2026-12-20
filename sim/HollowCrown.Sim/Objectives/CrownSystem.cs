using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Objectives
{
    /// <summary>
    /// The Hollow Crown (docs/BLUEPRINT.md §13). It appears on the dais at its spawn time. A Claimant with a Claim
    /// order who stands within claim range, free to act, channels; after the channel time unhurt it becomes the
    /// Crowned one (slower, always visible to the enemy). Taking enemy or monster damage, being stunned, silenced,
    /// knocked up or displaced, or getting another order breaks the channel and drops the order. While the crown is
    /// worn, the wearer's team has the crown aura (see <see cref="UpdateAura"/>). When the Crowned one
    /// dies or leaves the match, the crown falls where they were. Runs in Economy, after kills are paid and before
    /// vision, so a carrier killed this tick drops the crown this tick.
    /// </summary>
    public sealed class CrownSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "crown";

        /// <summary>Puts the crown on the map's dais. Throws if the map has no Crown objective.</summary>
        public static void Setup(World world, MapDefinition map, CrownRules rules)
        {
            for (int i = 0; i < map.Objectives.Count; i++)
            {
                if (map.Objectives[i].Kind != ObjectiveKind.Crown) continue;
                world.Crown = new CrownState(rules, map.Objectives[i].Position, world.NewModifierSource(), world.NewModifierSource());
                return;
            }
            throw new Data.ContentException(new[] { $"map '{map.Id}' has no Crown objective" });
        }

        public void Tick(World world)
        {
            CrownState? crown = world.Crown;
            if (crown == null) return;
            long tick = world.Tick;

            if (crown.Status == CrownStatus.Absent && tick >= crown.SpawnTick) crown.Status = CrownStatus.OnGround;
            if (crown.Status == CrownStatus.Carried) CheckCarrier(world, crown);

            float rangeSquared = crown.Rules.ClaimRange * crown.Rules.ClaimRange;
            foreach (Unit unit in world.Units)
            {
                if (unit.Order.Type != OrderType.Claim)
                {
                    unit.ClaimStartTick = 0;
                    continue;
                }
                if (crown.Status != CrownStatus.OnGround || unit.IsDead || unit.Role != UnitRole.Claimant)
                {
                    Interrupt(unit);
                    continue;
                }
                if (Core.Vec2.DistanceSquared(unit.Position, crown.Position) > rangeSquared)
                {
                    unit.ClaimStartTick = 0; // still walking there
                    continue;
                }
                if (!unit.CanCast(tick) || unit.Displacement.IsActive)
                {
                    Interrupt(unit);
                    continue;
                }
                if (unit.ClaimStartTick == 0) unit.ClaimStartTick = tick;
                if (unit.LastAttackedAtTick >= unit.ClaimStartTick)
                {
                    Interrupt(unit);
                    continue;
                }
                if (tick - unit.ClaimStartTick + 1 >= crown.ChannelTicks) Crown(crown, unit);
            }

            foreach (Unit unit in world.Units) UpdateAura(crown, unit);
        }

        /// <summary>
        /// The Crowned team's aura: every living allied Claimant hits harder and every allied Levy walks faster, map
        /// wide, while the crown is worn. Added once and removed once (tracked by <see cref="Unit.HasCrownAura"/>).
        /// </summary>
        private static void UpdateAura(CrownState crown, Unit unit)
        {
            bool levy = unit.Brain.Kind == BrainKind.Levy;
            bool wanted = crown.Status == CrownStatus.Carried && unit.Team == crown.Holder && !unit.IsDead &&
                (unit.Role == UnitRole.Claimant || levy);
            if (wanted == unit.HasCrownAura) return;
            if (!wanted)
            {
                unit.Stats.RemoveSource(crown.AuraSource);
                unit.HasCrownAura = false;
                return;
            }
            CrownRules rules = crown.Rules;
            if (levy)
            {
                unit.Stats.AddModifier(new StatModifier(StatId.MoveSpeed, ModifierKind.PercentAdd, rules.AuraLevyMoveSpeed, crown.AuraSource));
            }
            else
            {
                unit.Stats.AddModifier(new StatModifier(StatId.AttackDamage, ModifierKind.PercentAdd, rules.AuraClaimantPower, crown.AuraSource));
                unit.Stats.AddModifier(new StatModifier(StatId.AbilityPower, ModifierKind.PercentAdd, rules.AuraClaimantPower, crown.AuraSource));
            }
            unit.HasCrownAura = true;
        }

        private static void Interrupt(Unit unit)
        {
            unit.Order = UnitOrder.None;
            unit.ClaimStartTick = 0;
        }

        private static void Crown(CrownState crown, Unit unit)
        {
            Interrupt(unit);
            crown.Status = CrownStatus.Carried;
            crown.Carrier = unit.Id;
            crown.Holder = unit.Team;
            crown.Position = unit.Position;
            if (crown.Rules.CarrierMoveSpeed != 0f)
                unit.Stats.AddModifier(new StatModifier(StatId.MoveSpeed, ModifierKind.PercentAdd, crown.Rules.CarrierMoveSpeed, crown.Source));
        }

        private static void CheckCarrier(World world, CrownState crown)
        {
            if (world.Units.TryGet(crown.Carrier, out Unit? carrier))
            {
                if (!carrier.IsDead)
                {
                    crown.Position = carrier.Position;
                    return;
                }
                carrier.Stats.RemoveSource(crown.Source);
                crown.Position = carrier.Position;
            }
            crown.Status = CrownStatus.OnGround;
            crown.Carrier = UnitId.None;
            crown.Holder = TeamId.Neutral;
        }
    }
}
