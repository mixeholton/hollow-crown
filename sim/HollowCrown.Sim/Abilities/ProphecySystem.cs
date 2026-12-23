using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Settles what Ysolt foretold (<see cref="ForetellEffect"/>): true on the tick the harm is done, false on the
    /// tick the time runs out. A victim that dies takes its prophecy along; a seer who has left the match (not one
    /// who has died) ends it with nothing. Runs in Economy, after this tick's blows.
    /// </summary>
    public sealed class ProphecySystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "prophecies";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                ProphecyState told = unit.Prophecy;
                if (!told.IsActive) continue;
                if (unit.IsDead || !world.Units.TryGet(told.Seer, out Unit? seer))
                {
                    told.Clear();
                    continue;
                }
                bool cameTrue = told.Lost >= told.Owed;
                if (!cameTrue && world.Tick < told.ExpiresAt - 1) continue;

                IEffect[] effects = cameTrue ? told.Effect!.OnTrue : told.Effect!.OnFalse;
                var ctx = new EffectContext(world, seer, told.Rank, unit.Position, unit);
                told.Clear(); // before the stars answer: their own harm fulfils nothing
                for (int i = 0; i < effects.Length; i++) effects[i].Apply(ctx);
            }
        }
    }
}
