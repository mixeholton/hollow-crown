using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Strikes Lambert's hours (<see cref="MarkHourEffect"/>): on its tick the marked unit is thrown back toward where
    /// it stood, as a knockback, so walls stop it. A unit that has died or slipped into a Levy is out of the clock's
    /// reach; so is one whose clockmaker has left the match (not one who has died).
    /// </summary>
    public sealed class HourSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "hours";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                HourState hour = unit.Hour;
                if (!hour.IsActive) continue;
                if (unit.IsDead || unit.Hidden.IsActive || !world.Units.TryGet(hour.Clockmaker, out Unit? clockmaker))
                {
                    hour.Clear();
                    continue;
                }
                if (world.Tick < hour.StrikesAt) continue;

                MarkHourEffect effect = hour.Effect!;
                int rank = hour.Rank;
                Vec2 back = hour.Place - unit.Position;
                hour.Clear();
                float distance = System.Math.Min(back.Length, effect.Most.At(rank));
                var ctx = new EffectContext(world, clockmaker, rank, unit.Position, unit);
                if (EffectTargets.Swallowed(ctx, unit)) continue;
                if (unit.Role != UnitRole.Structure) unit.Displacement.Start(DisplacementKind.Knockback, back, effect.Speed.At(rank), distance);
                for (int i = 0; i < effect.OnStrike.Length; i++) effect.OnStrike[i].Apply(ctx);
            }
        }
    }
}
