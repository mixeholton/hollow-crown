using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// Auto-attacks: when a unit with an attack order is in range and off cooldown it winds up; when the wind-up
    /// ends a melee unit hits and a ranged unit launches a projectile. A dashing, knocked-back, stunned or knocked-up unit cannot attack
    /// and loses its wind-up. Walking into range is done by the movement
    /// system; flight is done by <see cref="ProjectileSystem"/>.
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
                AutoAttack timer = unit.AutoAttack;
                timer.CooldownLeft = Math.Max(0f, timer.CooldownLeft - StepSeconds);

                if (!unit.Order.IsAttack || unit.IsDead || unit.Displacement.IsActive || !unit.CanAttack(world.Tick))
                {
                    timer.CancelWindup();
                    continue;
                }

                if (!world.Units.TryGet(unit.Order.Target, out Unit? target) || target.Health <= 0f || target.IsDead ||
                    !world.CanSee(unit.Team, target))
                {
                    timer.CancelWindup();
                    // An attack ends with its target; an attack-move walks on to its point.
                    unit.Order = unit.Order.Type == OrderType.AttackMove ? UnitOrder.AttackMoveTo(unit.Order.Point) : UnitOrder.None;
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
                    LandAttack(world, unit, target);
                }
            }
        }

        /// <summary>Melee hits instantly; ranged launches a homing projectile with damage fixed now.</summary>
        private static void LandAttack(World world, Unit unit, Unit target)
        {
            float damage = unit.Stats.Get(StatId.AttackDamage);
            float projectileSpeed = unit.AutoAttack.ProjectileSpeed;
            if (projectileSpeed > 0f)
                world.Projectiles.SpawnHoming(unit, target, projectileSpeed, DamageType.Physical, damage);
            else
                Hit(world, unit, target, damage);
        }

        /// <summary>
        /// An auto-attack landing (melee at the end of its wind-up, ranged when its projectile arrives). Besides the
        /// damage, an attacker with Ilse's Tether passive threads a tether to the enemy it hit (auto-attacks only target enemies; death cuts tethers).
        /// </summary>
        internal static void Hit(World world, Unit? source, Unit target, float damage)
        {
            world.Combat.Deal(source, target, DamageType.Physical, damage);
            if (source != null && source.TetherLimit > 0)
                target.AddTether(source, world.Tick);
        }

        /// <summary>Edge-to-edge distance is within the attacker's AttackRange stat.</summary>
        public static bool InRange(Unit attacker, Unit target) =>
            attacker.EdgeDistanceTo(target) <= attacker.Stats.Get(StatId.AttackRange) + Epsilon;

        private static void StartAttack(Unit unit, Unit target)
        {
            float attackSpeed = unit.Stats.Get(StatId.AttackSpeed);
            float period = attackSpeed > 0f ? 1f / attackSpeed : float.PositiveInfinity;
            if (float.IsInfinity(period)) return;

            unit.AutoAttack.CooldownLeft = period;
            unit.AutoAttack.WindupLeft = Math.Max(StepSeconds, period * unit.AutoAttack.WindupFraction);

            Vec2 toTarget = target.Position - unit.Position;
            if (toTarget.LengthSquared > 0f) unit.Facing = toTarget.Normalized;
        }
    }
}
