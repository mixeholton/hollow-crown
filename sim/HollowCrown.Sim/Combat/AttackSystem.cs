using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// Auto-attacks: when a unit with an attack order is in range and off cooldown it winds up; when the wind-up
    /// ends a melee unit hits and a ranged unit launches a projectile. A dashing, knocked-back, stunned or knocked-up unit cannot attack
    /// and loses its wind-up. Walking into range is done by the movement
    /// system; flight is done by <see cref="ProjectileSystem"/>. A Claimant's blow begins a little past its reach and
    /// lands further past it (<see cref="AutoAttack.Lunge"/>, <see cref="AutoAttack.Leash"/>): running alone saves nobody from it.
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
                    CallOff(unit);
                    continue;
                }

                if (!world.Units.TryGet(unit.Order.Target, out Unit? target) || target.Health <= 0f || target.IsDead ||
                    !world.CanSee(unit.Team, target))
                {
                    CallOff(unit);
                    // An attack ends with its target; an attack-move walks on to its point.
                    unit.Order = unit.Order.Type == OrderType.AttackMove ? UnitOrder.AttackMoveTo(unit.Order.Point) : UnitOrder.None;
                    continue;
                }

                if (!InRange(unit, target, unit.Role != UnitRole.Claimant ? 0f : timer.IsWindingUp ? AutoAttack.Leash : AutoAttack.Lunge))
                {
                    CallOff(unit);
                    continue;
                }

                if (!timer.IsWindingUp)
                {
                    if (timer.CooldownLeft > Epsilon || unit.Load.IsLoading(world.Tick)) continue;
                    StartAttack(unit, target, world.Tick);
                }

                timer.WindupLeft -= StepSeconds;
                if (timer.WindupLeft <= Epsilon)
                {
                    timer.WindupLeft = 0f;
                    LandAttack(world, unit, target);
                }
            }
        }

        /// <summary>Ends a wind-up without a blow, if there is one.</summary>
        private static void CallOff(Unit unit)
        {
            if (!unit.AutoAttack.IsWindingUp) return;
            unit.AutoAttack.CancelWindup();
            if (unit.Act.Kind == UnitActKind.Attack) unit.Act = default; // not a cast begun since
        }

        /// <summary>Melee hits instantly; ranged launches a homing projectile with damage fixed now.</summary>
        private static void LandAttack(World world, Unit unit, Unit target)
        {
            bool bursts = unit.Load.Shoot(world.Tick);
            if (unit.Statuses.Has(StatusKind.Blind, world.Tick)) return; // it struck beside it
            float damage = unit.Stats.Get(StatId.AttackDamage) * unit.LongShot.Multiplier(unit.EdgeDistanceTo(target)) * unit.Blade.Strike(world.Tick) * Opening(world, unit, target) * (unit.CoatUntil > 0 ? 1f : unit.BlowShare);
            float projectileSpeed = unit.AutoAttack.ProjectileSpeed;
            if (projectileSpeed > 0f)
                world.Projectiles.SpawnHoming(unit, target, projectileSpeed, DamageType.Physical, damage, unit.Spring.Springs(world.Tick), bursts);
            else
                Hit(world, unit, target, damage, bursts);
        }

        /// <summary>What Hugh's way, Nell's snares and Osmund's whip make of the moment: how many times the damage.</summary>
        private static float Opening(World world, Unit unit, Unit target)
        {
            if (target.Role == UnitRole.Structure || target.Role == UnitRole.Device) return 1f;
            float more = unit.Roll.Rule.PerMetre * unit.Roll.Spend(world.Tick);
            if (unit.Snares != null && !target.CanMove(world.Tick)) more += unit.Snares.Held;
            if (unit.Backs > 0f && TurnsItsBack(unit, target)) more += unit.Backs;
            if (unit.Whole.Gang.IsAny) more += unit.Whole.Gang.Each * unit.Others(target);
            return 1f + more;
        }

        /// <summary>It looks away from him, by no more than 60 degrees to either side.</summary>
        public static bool TurnsItsBack(Unit unit, Unit target)
        {
            Vec2 way = target.Position - unit.Position;
            return target.Facing.X * way.X + target.Facing.Y * way.Y > 0.5f * way.Length;
        }

        /// <summary>
        /// An auto-attack landing (melee at the end of its wind-up, ranged when its projectile arrives). Besides the
        /// damage, an attacker with Ilse's Tether passive threads a tether to the enemy it hit (not to a Levy it denies; death cuts tethers).
        /// </summary>
        internal static void Hit(World world, Unit? source, Unit target, float damage, bool bursts = false)
        {
            if (target.Role == UnitRole.Device)
            {
                if (target.Summon.Kind == Summons.SummonKind.Doll) world.Combat.Deal(source, target, DamageType.Physical, damage);
                else world.Combat.Deal(source, target, DamageType.True, 1f); // so many blows, whoever strikes them
                return;
            }
            if (source != null && source.Role == UnitRole.Claimant) damage += target.ClaimantAttackBonus;
            if (bursts && source?.Load.Rule is Loading load) Burst(world, source, target, load.Last);
            // A creature's bite is its owner's doing: theirs the gold, and theirs the quarrel.
            string ability = "";
            if (source != null && source.Summon.IsActive && world.Units.TryGet(source.Summon.Owner, out Unit? owner)) (source, ability) = (owner, source.Summon.Ability);
            else owner = null;
            world.Combat.Deal(source, target, DamageType.Physical, damage, ability);
            if (owner != null) return;
            if (source != null && source.TetherLimit > 0 && source.Team != target.Team)
                target.AddTether(source, world.Tick);
            if (source?.Blows.Rota != null && source.Team != target.Team && target.Role != UnitRole.Structure) LandBlow(world, source, target);
            if (source == null || source.Team == target.Team || target.Role == UnitRole.Structure) return;
            source.Heat.Add(1, world.Tick);
            if (source.Round.Sooner > 0 && source.Round.Visit(target.Id, world.Tick)) Hasten(source, source.Round.Sooner);
            target.Debt.Lend(source, damage * source.Usury.Share, world.Tick);
            if (source.Talons != null && Summons.SummonSystem.HawkOf(world, source)?.Summon.Quarry == target.Id) Strike(world, source, target, source.Talons);
        }

        /// <summary>Fitch's last shot goes off round whom it strikes, whether they live or not.</summary>
        private static void Burst(World world, Unit source, Unit target, AbilityDefinition last)
        {
            var ctx = new EffectContext(world, source, BlowRota.RankAt(last, source.Stats.Level), target.Position, target, isBlow: true);
            for (int i = 0; i < last.Effects.Count; i++) last.Effects[i].Apply(ctx);
        }

        /// <summary>Its basic abilities are ready so much sooner.</summary>
        private static void Hasten(Unit unit, long ticks)
        {
            for (int slot = 0; slot < AbilitySlots.Ultimate; slot++) unit.Abilities[slot].ReadyAtTick -= ticks;
        }

        /// <summary>What comes with a blow, on one it has not brought down.</summary>
        private static void Strike(World world, Unit source, Unit target, AbilityDefinition blow)
        {
            var ctx = new EffectContext(world, source, BlowRota.RankAt(blow, source.Stats.Level), target.Position, target, isBlow: true);
            for (int i = 0; i < blow.Effects.Count && target.Health > 0f; i++) blow.Effects[i].Apply(ctx);
        }

        /// <summary>The next blow of the attacker's rota, or all of them, on one it has struck and not brought down.</summary>
        private static void LandBlow(World world, Unit source, Unit target)
        {
            AbilityDefinition?[] blows = source.Blows.Rota!.Blows;
            int due = source.Blows.Take(target.Id, world.Tick);
            bool all = world.Tick < source.Blows.AllUntil;
            for (int b = 0; b < blows.Length; b++)
            {
                AbilityDefinition? blow = blows[b];
                if (blow == null || (b != due && !all)) continue;
                Strike(world, source, target, blow);
            }
        }

        /// <summary>Edge-to-edge distance is within the attacker's AttackRange stat.</summary>
        public static bool InRange(Unit attacker, Unit target) => InRange(attacker, target, 0f);

        private static bool InRange(Unit attacker, Unit target, float past) =>
            attacker.EdgeDistanceTo(target) <= attacker.Stats.Get(StatId.AttackRange) + past + Epsilon;

        private static void StartAttack(Unit unit, Unit target, long tick)
        {
            float attackSpeed = unit.Stats.Get(StatId.AttackSpeed);
            float period = attackSpeed > 0f ? 1f / attackSpeed : float.PositiveInfinity;
            if (float.IsInfinity(period)) return;

            unit.AutoAttack.CooldownLeft = period;
            unit.AutoAttack.WindupLeft = Math.Max(StepSeconds, period * unit.AutoAttack.WindupFraction);
            // This tick already counts towards the wind-up, so the blow falls one tick sooner than its length.
            unit.Act = UnitAct.Attack(tick, (long)Math.Ceiling((unit.AutoAttack.WindupLeft - Epsilon) / StepSeconds) - 1);

            Vec2 toTarget = target.Position - unit.Position;
            if (toTarget.LengthSquared > 0f) unit.Facing = toTarget.Normalized;
        }
    }
}
