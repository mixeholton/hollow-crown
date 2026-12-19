using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// Flies homing projectiles toward their targets and deals their damage on arrival. A shot whose target is gone
    /// fizzles; a shot whose shooter died still lands. New shots start moving the tick after launch.
    /// </summary>
    public sealed class ProjectileSystem : ISimSystem
    {
        private const float StepSeconds = (float)SimInfo.SecondsPerTick;

        public SimPhase Phase => SimPhase.Projectiles;
        public string Name => "projectiles";

        public void Tick(World world)
        {
            foreach (Projectile p in world.Projectiles)
            {
                if (p.JustSpawned)
                {
                    p.JustSpawned = false;
                    continue;
                }

                if (!world.Units.TryGet(p.Target, out Unit? target) || target.Health <= 0f)
                {
                    world.Projectiles.Despawn(p);
                    continue;
                }

                Vec2 toTarget = target.Position - p.Position;
                float distance = toTarget.Length;
                float step = p.Speed * StepSeconds;

                if (distance - target.Radius <= step)
                {
                    world.Units.TryGet(p.Source, out Unit? source);
                    world.Combat.Deal(source, target, p.DamageType, p.Amount);
                    world.Projectiles.Despawn(p);
                    continue;
                }

                p.Position += toTarget * (step / distance);
            }
        }
    }
}
