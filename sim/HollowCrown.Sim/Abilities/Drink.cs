using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// What Gisela's strong ale does: whatever a tipsy unit aims at a place or a way goes off by <see cref="Lean"/>, first to one
    /// side and then to the other. What is cast at somebody, or about oneself, goes where it should.
    /// </summary>
    public static class Drink
    {
        /// <summary>The cosine and sine of 18 degrees: 2.5 m beside at 8 m.</summary>
        private const float Cos = 0.95106f, Sin = 0.30902f;
        public const int Lean = 18;

        public static Vec2 Aim(Unit unit, AbilityDefinition ability, Vec2 point, long tick)
        {
            if (ability.Targeting.Type != TargetingType.Point && ability.Targeting.Type != TargetingType.Direction) return point;
            if (!unit.Statuses.Has(StatusKind.Tipsy, tick)) return point;
            float sin = unit.LeansRight ? -Sin : Sin;
            unit.LeansRight = !unit.LeansRight;
            Vec2 way = point - unit.Position;
            return unit.Position + new Vec2(way.X * Cos - way.Y * sin, way.X * sin + way.Y * Cos);
        }
    }
}
