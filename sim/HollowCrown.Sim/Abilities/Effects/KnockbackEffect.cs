using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>Where a knockback pushes away from.</summary>
    public enum KnockbackOrigin : byte
    {
        /// <summary>Away from the caster.</summary>
        Caster,
        /// <summary>Away from the aimed point (the centre of a blast).</summary>
        Point,
    }

    /// <summary>
    /// <c>{ "type": "Knockback", "distance": 3, "speed": 15, "from": "Caster", "area": { … }, "affects": "Enemies" }</c>.
    /// Pushes each affected unit straight away from the origin over time, interrupting any dash. A unit standing
    /// exactly on the origin is pushed the way the caster faces.
    /// </summary>
    public sealed class KnockbackEffect : IAreaEffect
    {
        public RankedValue Distance { get; private set; }
        public RankedValue Speed { get; private set; }
        public KnockbackOrigin From { get; private set; }
        public Area Area { get; private set; }
        public Affects Affects { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            Vec2 origin = From == KnockbackOrigin.Caster ? ctx.Caster.Position : ctx.Point;
            float distance = Distance.At(ctx.Rank);
            float speed = Speed.At(ctx.Rank);
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects, targets);
            foreach (Unit target in targets)
            {
                if (target == ctx.Caster) continue; // nobody knocks themselves away from themselves
                Vec2 away = target.Position - origin;
                Vec2 direction = away.LengthSquared > 0f ? away * (1f / away.Length) : ctx.Caster.Facing;
                target.Displacement.Start(DisplacementKind.Knockback, direction, speed, distance);
                ctx.World.Score.Acted(ctx.Caster, target, ctx.World.Tick);
            }
        }

        public static KnockbackEffect Read(ObjectReader r)
        {
            var effect = new KnockbackEffect
            {
                Distance = r.RequireRanked("distance"),
                Speed = r.RequireRanked("speed"),
                From = r.OptionalEnum("from", KnockbackOrigin.Caster),
                Area = Area.Read(r),
                Affects = r.OptionalEnum("affects", Affects.Enemies),
            };
            if (effect.Distance.Min <= 0f) r.Error("distance must be positive");
            if (effect.Speed.Min <= 0f) r.Error("speed must be positive");
            return effect;
        }
    }
}
