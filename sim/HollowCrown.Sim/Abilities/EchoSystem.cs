using HollowCrown.Sim.Core;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Mags's magpie says her abilities after her (<see cref="EchoState"/>), from where it sits: at the same spot she aimed at, or
    /// round itself for what goes round her. On her shoulder it does so from where she stands. Struck often enough it is chased
    /// off, and for a while there is no echo.
    /// </summary>
    public sealed class EchoSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Casting;
        public string Name => "echoes";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                EchoState echo = unit.Echo;
                if (!echo.Rule.IsAny) continue;
                Unit? bird = Look(world, unit, echo);
                if (unit.IsDead) continue;
                for (int slot = 0; slot < EchoState.Room; slot++)
                {
                    EchoState.Heard heard = echo.At(slot);
                    if (heard.At == 0 || world.Tick < heard.At) continue;
                    echo.Said(slot);
                    if (world.Tick >= echo.ScaredUntil) Say(world, unit, bird ?? unit, heard, echo.Rule.Share);
                }
            }
        }

        /// <summary>The bird where it sits; null when it is on her shoulder, or gone.</summary>
        private static Unit? Look(World world, Unit mags, EchoState echo)
        {
            if (echo.Bird.IsNone) return null;
            if (!world.Units.TryGet(echo.Bird, out Unit? bird) || bird.IsDead || bird.Health <= 0f)
            {
                if (world.Tick < echo.BirdUntil) echo.ScaredUntil = world.Tick + echo.Rule.ScaredTicks;
                echo.Back();
                return null;
            }
            if (!mags.IsDead && Vec2.Distance(bird.Position, mags.Position) <= echo.Rule.Leash) return bird;
            world.Units.Despawn(bird.Id);
            echo.Back();
            return null;
        }

        private static void Say(World world, Unit mags, Unit from, in EchoState.Heard heard, float share)
        {
            AbilityDefinition ability = heard.Ability!;
            Vec2 point = ability.Targeting.Type == TargetingType.Self ? from.Position : heard.Point;
            if (from != mags || !mags.Casting.IsActive)
            {
                world.Casts.Begin(from, ability, heard.Rank, point, null, world.Tick, 0);
                world.Casts.GoOff(from, ability, point);
            }
            var ctx = new EffectContext(world, mags, heard.Rank, point, null, from: from, strength: share);
            for (int i = 0; i < ability.Effects.Count; i++) ability.Effects[i].Apply(ctx);
        }
    }
}
