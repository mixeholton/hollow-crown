using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Execute", "otherwise": [ … ] }</c> (Unit targeting). If the aimed unit's Sentence from the
    /// caster is above its health, the caster kills it outright (true damage equal to its health, through shields);
    /// otherwise the <see cref="Otherwise"/> effects land as a normal cast.
    /// </summary>
    public sealed class ExecuteEffect : IEffect
    {
        public IEffect[] Otherwise { get; private set; } = System.Array.Empty<IEffect>();

        public static bool CanExecute(Unit headsman, Unit victim) =>
            !victim.IsDead && victim.SentencedBy == headsman.Id && victim.Sentence > victim.Health;

        public void Apply(in EffectContext ctx)
        {
            Unit? victim = ctx.Target;
            if (victim == null || EffectTargets.Swallowed(ctx, victim)) return;
            if (CanExecute(ctx.Caster, victim))
            {
                victim.Shields.Clear();
                ctx.World.Combat.Deal(ctx.Caster, victim, DamageType.True, victim.Health);
                return;
            }
            for (int i = 0; i < Otherwise.Length; i++) Otherwise[i].Apply(ctx);
        }

        public static ExecuteEffect Read(ObjectReader r, EffectRegistry registry) =>
            new ExecuteEffect { Otherwise = registry.ParseList(r, "otherwise") };
    }
}
