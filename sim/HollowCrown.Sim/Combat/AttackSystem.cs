using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// Melee auto-attacks: when a unit with an attack order is in range and off cooldown it winds up, and the hit
    /// lands when the wind-up ends. Walking into range is done by the movement system.
    /// Ranged attacks (projectiles) come next.
    /// </summary>
    public sealed class AttackSystem : ISimSystem
    {
        private const float StepSeconds = (float)SimInfo.SecondsPerTick;
        // Absorbs float error so a 0.25 s wind-up lands on tick 8, not 9.
        private const float Epsilon = 1e-4f;

        public SimPhase Phase => SimPhase.Combat;
        public string Name => "attacks";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                AttackTimer timer = unit.AttackTimer;
                timer.CooldownLeft = Math.Max(0f, timer.CooldownLeft - StepSeconds);

                if (unit.Order.Type != OrderType.Attack)
                {
                    timer.CancelWindup();
                    continue;
                }

                if (!world.Units.TryGet(unit.Order.Target, out Unit? target) || target.Health <= 0f)
                {
                    timer.CancelWindup();
                    unit.Order = UnitOrder.None;
                    continue;
                }

                if (!InRange(unit, target))
                {
                    timer.CancelWindup();
                    continue;
                }

                if (!timer.IsWindingUp)
                {
                    if (timer.CooldownLeft > Epsilon) continue;
                    StartAttack(unit, target);
                }

                timer.WindupLeft -= StepSeconds;
                if (timer.WindupLeft <= Epsilon)
                {
                    timer.WindupLeft = 0f;
                    world.Combat.Deal(unit, target, DamageType.Physical, unit.Stats.Get(StatId.AttackDamage));
                }
            }
        }

        /// <summary>Edge-to-edge distance is within the attacker's AttackRange stat.</summary>
        public static bool InRange(Unit attacker, Unit target) =>
            attacker.EdgeDistanceTo(target) <= attacker.Stats.Get(StatId.AttackRange) + Epsilon;

        private static void StartAttack(Unit unit, Unit target)
        {
            float attackSpeed = unit.Stats.Get(StatId.AttackSpeed);
            float period = attackSpeed > 0f ? 1f / attackSpeed : float.PositiveInfinity;
            if (float.IsInfinity(period)) return;

            unit.AttackTimer.CooldownLeft = period;
            unit.AttackTimer.WindupLeft = Math.Max(StepSeconds, period * unit.AttackTimer.WindupFraction);

            Vec2 toTarget = target.Position - unit.Position;
            if (toTarget.LengthSquared > 0f) unit.Facing = toTarget.Normalized;
        }
    }
}
