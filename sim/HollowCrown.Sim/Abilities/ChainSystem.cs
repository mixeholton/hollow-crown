using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>Godwin's chains (<see cref="ChainEffect"/>): they jerk tight, break, and end with their time or with either life.</summary>
    public sealed class ChainSystem : ISimSystem
    {
        /// <summary>A jerk leaves this much of the chain hanging, in metres, and hauls at this speed.</summary>
        public const float Hang = 0.6f, Speed = 14f;

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "chains";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                ChainState chain = unit.Chain;
                if (!chain.IsOn) continue;
                if (unit.IsDead || world.Tick >= chain.Until || !world.Units.TryGet(chain.Keeper, out Unit? keeper) || keeper.IsDead)
                {
                    chain.Clear();
                    continue;
                }
                Vec2 way = keeper.Position - unit.Position;
                float distance = way.Length;
                if (distance > chain.Length + chain.Slack) chain.Clear();
                else if (distance > chain.Length && world.Tick >= chain.NextAt && !unit.Displacement.IsActive) Jerk(world, keeper, unit, way, distance);
            }
        }

        private static void Jerk(World world, Unit keeper, Unit unit, Vec2 way, float distance)
        {
            ChainState chain = unit.Chain;
            chain.NextAt = world.Tick + chain.EveryTicks;
            unit.Displacement.Start(DisplacementKind.Knockback, way, Speed, distance - chain.Length + Hang);
            var ctx = new EffectContext(world, keeper, chain.Rank, unit.Position, unit);
            IEffect[] effects = chain.OnJerk;
            for (int i = 0; i < effects.Length; i++) effects[i].Apply(ctx);
        }
    }
}
