using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "SpawnProjectile", "speed": 20, "range": 10, "width": 1, "maxHits": 1, "affects": "Enemies",
    /// "onHit": [ { "type": "Damage", … } ] }</c>. A skillshot: flies from the caster toward the aimed point (or the
    /// way the caster faces) and runs <c>onHit</c> on each unit it touches, with that unit as the target.
    /// </summary>
    public sealed class SpawnProjectileEffect : IEffect
    {
        public RankedValue Speed { get; private set; }
        public RankedValue Range { get; private set; }
        public RankedValue Width { get; private set; }
        public int MaxHits { get; private set; }
        public Affects Affects { get; private set; }
        public IEffect[] OnHit { get; private set; } = System.Array.Empty<IEffect>();
        /// <summary>The ability this effect belongs to, given to the projectile so clients know what to draw.</summary>
        public string Ability { get; private set; } = "";

        public void Apply(in EffectContext ctx)
        {
            Vec2 toPoint = ctx.Point - ctx.Caster.Position;
            Vec2 direction = toPoint.LengthSquared > 0f ? toPoint.Normalized : ctx.Caster.Facing;
            ctx.World.Projectiles.SpawnLine(ctx.Caster, direction, Speed.At(ctx.Rank), Range.At(ctx.Rank),
                Width.At(ctx.Rank), MaxHits, Affects, ctx.Rank, OnHit, Ability);
        }

        public static SpawnProjectileEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new SpawnProjectileEffect
            {
                Speed = r.RequireRanked("speed"),
                Range = r.RequireRanked("range"),
                Width = r.RequireRanked("width"),
                MaxHits = r.OptionalInt("maxHits", 1),
                Affects = r.OptionalEnum("affects", Affects.Enemies),
                OnHit = registry.ParseList(r, "onHit"),
                Ability = EffectOwner.AbilityOf(r.Path),
            };
            if (effect.Speed.Min <= 0f) r.Error("speed must be positive");
            if (effect.Range.Min <= 0f) r.Error("range must be positive");
            if (effect.Width.Min < 0f) r.Error("width cannot be negative");
            if (effect.MaxHits < 1 || effect.MaxHits > Combat.Projectile.MaxHits)
                r.Error($"maxHits must be between 1 and {Combat.Projectile.MaxHits}");
            if (effect.OnHit.Length == 0) r.Error("onHit needs at least one effect");
            return effect;
        }
    }
}
