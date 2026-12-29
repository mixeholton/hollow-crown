using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Shared rules for casting, used by the casting system (may it start?) and the movement system (where to walk).
    /// </summary>
    public static class CastRules
    {
        /// <summary>The share of its speed at which a unit walks on, or after its target, while it winds up what it <see cref="WalksOn"/> through.</summary>
        public const float WalkingPace = 0.6f;

        /// <summary>
        /// Whether a unit that was going somewhere goes on slowly while it winds this up. For what moves its caster and for
        /// the great abilities it stands.
        /// </summary>
        public static bool WalksOn(int slot, AbilityDefinition ability) => slot != AbilitySlots.Ultimate && !ability.NeedsFeet;

        /// <summary>
        /// Resolves where a cast is aimed. False if the aim is invalid (unit target gone, dead or of the wrong side).
        /// Self: the caster. Unit: the target. Point and Direction: the ordered point.
        /// </summary>
        public static bool TryResolveAim(World world, Unit caster, AbilityDefinition ability, Vec2 orderedPoint, UnitId orderedTarget,
            out Vec2 point, out Unit? target)
        {
            target = null;
            point = orderedPoint;
            switch (ability.Targeting.Type)
            {
                case TargetingType.Self:
                    point = caster.Position;
                    return true;
                case TargetingType.Unit:
                    if (!world.Units.TryGet(orderedTarget, out target) || target.IsDead || target.Health <= 0f || target.Role == UnitRole.Device) return false;
                    if (!world.CanSee(caster.Team, target)) return false; // lost in the fog: the cast fails
                    if (!PassesFilter(caster, target, ability.Targeting.Filter)) return false;
                    point = target.Position;
                    return true;
                default:
                    return true;
            }
        }

        /// <summary>
        /// How far short of range still counts as in range. Without it a caster a few micrometres short, far from the
        /// origin, could never close the gap: a step that small is lost to float precision and the cast hangs.
        /// </summary>
        public const float RangeTolerance = 1e-4f;

        /// <summary>True when the caster may cast from where it stands (within <see cref="RangeTolerance"/>).</summary>
        public static bool InRange(Unit caster, AbilityDefinition ability, Vec2 point, Unit? target) =>
            RangeGap(caster, ability, point, target) <= RangeTolerance;

        /// <summary>
        /// Metres the caster still has to walk before it may cast (0 or less: in range). Range is measured from the
        /// caster's centre to the point, or to the target's edge. Self and Direction abilities are always in range.
        /// </summary>
        public static float RangeGap(Unit caster, AbilityDefinition ability, Vec2 point, Unit? target)
        {
            switch (ability.Targeting.Type)
            {
                case TargetingType.Point:
                    return Vec2.Distance(caster.Position, point) - ability.Targeting.Range;
                case TargetingType.Unit:
                    return Vec2.Distance(caster.Position, point) - target!.Radius - ability.Targeting.Range;
                default:
                    return 0f;
            }
        }

        /// <summary>Cooldown in ticks after ability haste: seconds × 100 / (100 + haste). Negative haste counts as 0, any for a spell.</summary>
        public static long CooldownTicks(AbilityDefinition ability, int rank, UnitStats stats)
        {
            float haste = stats.Get(StatId.AbilityHaste);
            if (haste < 0f || ability.IsSpell) haste = 0f;
            return SimInfo.SecondsToTicks(ability.Cooldown.At(rank) * 100f / (100f + haste));
        }

        private static bool PassesFilter(Unit caster, Unit target, TargetFilter filter)
        {
            switch (filter)
            {
                case TargetFilter.Enemy: return target.Team != caster.Team;
                case TargetFilter.Ally: return target.Team == caster.Team;
                case TargetFilter.Rival: return target.Team != caster.Team && target.Role == UnitRole.Claimant;
                case TargetFilter.Beast: return target.Team != caster.Team && target.Role == UnitRole.Expendable;
                case TargetFilter.OwnLevy: return target.Team == caster.Team && target.Brain.Kind == BrainKind.Levy;
                case TargetFilter.Companion: return target.Team == caster.Team && target != caster;
                default: return true;
            }
        }
    }
}
