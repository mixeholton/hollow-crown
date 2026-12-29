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
        public const int MaxCount = 9;

        public RankedValue Speed { get; private set; }
        public RankedValue Range { get; private set; }
        public RankedValue Width { get; private set; }
        public int MaxHits { get; private set; }
        /// <summary>How far it leaps on, at the nearest enemy, from a looking-glass of the caster's that it meets; 0: it does not.</summary>
        public RankedValue Leap { get; private set; }
        /// <summary>How many fly side by side, and how far each parts from the next, in metres for every metre flown.</summary>
        public int Count { get; private set; }
        public float Fan { get; private set; }
        /// <summary>At the end of its way it swings back to where the caster stands then, and may strike everyone once more.</summary>
        public bool Returns { get; private set; }
        public Affects Affects { get; private set; }
        public IEffect[] OnHit { get; private set; } = System.Array.Empty<IEffect>();
        /// <summary>The ability this effect belongs to, given to the projectile so clients know what to draw.</summary>
        public string Ability { get; private set; } = "";

        public void Apply(in EffectContext ctx)
        {
            Vec2 toPoint = ctx.Point - ctx.From.Position;
            Vec2 direction = toPoint.LengthSquared > 0f ? toPoint.Normalized : ctx.From.Facing;
            var across = new Vec2(-direction.Y, direction.X);
            for (int i = 0; i < Count; i++)
                ctx.World.Projectiles.SpawnLine(ctx.Caster, direction + across * ((i - (Count - 1) * 0.5f) * Fan), Speed.At(ctx.Rank), Range.At(ctx.Rank),
                    Width.At(ctx.Rank), MaxHits, Affects, ctx.Rank, OnHit, Ability, Leap.At(ctx.Rank), Returns, ctx.From.Position, ctx.Strength);
        }

        public static SpawnProjectileEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new SpawnProjectileEffect
            {
                Speed = r.RequireRanked("speed"),
                Range = r.RequireRanked("range"),
                Width = r.RequireRanked("width"),
                MaxHits = r.OptionalInt("maxHits", 1),
                Leap = r.OptionalRanked("leap", 0f),
                Count = r.OptionalInt("count", 1),
                Fan = r.OptionalFloat("fan", 0f),
                Returns = r.OptionalBool("returns", false),
                Affects = r.OptionalEnum("affects", Affects.Enemies),
                OnHit = registry.ParseList(r, "onHit"),
                Ability = EffectOwner.AbilityOf(r.Path),
            };
            if (effect.Speed.Min <= 0f) r.Error("speed must be positive");
            if (effect.Range.Min <= 0f) r.Error("range must be positive");
            if (effect.Leap.Min < 0f) r.Error("leap cannot be negative");
            if (effect.Width.Min < 0f) r.Error("width cannot be negative");
            if (effect.MaxHits < 1 || effect.MaxHits > Combat.Projectile.MaxHits)
                r.Error($"maxHits must be between 1 and {Combat.Projectile.MaxHits}");
            if (effect.Count < 1 || effect.Count > MaxCount) r.Error($"count must be between 1 and {MaxCount}");
            if (effect.Count > 1 != effect.Fan > 0f) r.Error("fan must be positive where count is above 1, and only there");
            if (effect.OnHit.Length == 0) r.Error("onHit needs at least one effect");
            return effect;
        }
    }
}
