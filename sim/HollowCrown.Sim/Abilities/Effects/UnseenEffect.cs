using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Unseen", "seconds": 1.5, "onUnseen": [ … ], "onSeen": [ … ] }</c>. Linnet's blow from the dark: if
    /// the other team does not see the caster, or has seen it for less than <see cref="Seconds"/> without a break,
    /// the <see cref="OnUnseen"/> effects land, otherwise <see cref="OnSeen"/>. Who sees whom is the fog's business
    /// (<see cref="Unit.SeenSinceTick"/>), so bushes, walls and lost lanterns all help. Without fog everybody is seen.
    /// </summary>
    public sealed class UnseenEffect : IEffect
    {
        public RankedValue Seconds { get; private set; }
        public IEffect[] OnUnseen { get; private set; } = System.Array.Empty<IEffect>();
        public IEffect[] OnSeen { get; private set; } = System.Array.Empty<IEffect>();

        public static bool IsUnseen(World world, Unit unit, float seconds) =>
            world.Vision != null && (unit.SeenSinceTick == 0 || world.Tick - unit.SeenSinceTick < SimInfo.SecondsToTicks(seconds));

        public void Apply(in EffectContext ctx)
        {
            IEffect[] effects = IsUnseen(ctx.World, ctx.Caster, Seconds.At(ctx.Rank)) ? OnUnseen : OnSeen;
            for (int i = 0; i < effects.Length; i++) effects[i].Apply(ctx);
        }

        public static UnseenEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new UnseenEffect
            {
                Seconds = r.RequireRanked("seconds"),
                OnUnseen = registry.ParseList(r, "onUnseen"),
                OnSeen = registry.ParseList(r, "onSeen"),
            };
            if (effect.Seconds.Min < 0f) r.Error("seconds cannot be negative");
            if (effect.OnUnseen.Length == 0) r.Error("needs onUnseen effects");
            return effect;
        }
    }
}
