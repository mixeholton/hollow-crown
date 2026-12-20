using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Carries hidden units with their hosts and lets them out (see <see cref="HideInLevyEffect"/>). Runs in
    /// Economy, after this tick's movement and damage: a host killed this tick exposes its passenger this tick.
    /// </summary>
    public sealed class HideSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "hiding";

        public void Tick(World world)
        {
            long tick = world.Tick;
            foreach (Unit unit in world.Units)
            {
                HiddenState hidden = unit.Hidden;
                if (!hidden.IsActive) continue;
                if (unit.IsDead)
                {
                    Leave(unit);
                    continue;
                }

                bool hostAlive = world.Units.TryGet(hidden.Host, out Unit? host) && !host.IsDead;
                if (hostAlive) unit.Position = host!.Position;
                if (hostAlive && unit.Order.Type == OrderType.None && tick < hidden.ExpiresAt - 1) continue;

                HideInLevyEffect effect = hidden.Effect!;
                int rank = hidden.Rank;
                Leave(unit);
                var ctx = new EffectContext(world, unit, rank, unit.Position, null);
                IEffect[] effects = hostAlive ? effect.OnBurst : effect.OnExposed;
                for (int i = 0; i < effects.Length; i++) effects[i].Apply(ctx);
            }
        }

        private static void Leave(Unit unit)
        {
            unit.Hidden.Clear();
            unit.IsInvulnerable = false;
        }
    }
}
