using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Plough", "length": 6, "width": 1.4, "duration": 4, "every": 0.5, "count": 1, "apart": 0, "onTread": [...] }</c>.
    /// Dunstan breaks the ground from where he stands toward the aim, in one furrow or in several side by side: whoever sets foot
    /// in one, friend or enemy, gets what the list says of them, once every so many seconds however many furrows cross there.
    /// A furrow is a row of ground areas (<see cref="Areas.GroundArea"/>).
    /// </summary>
    public sealed class PloughEffect : IEffect
    {
        /// <summary>How often a furrow looks who is in it.</summary>
        public const long PulseTicks = 3;

        public RankedValue Length { get; private set; }
        public float Width { get; private set; }
        public RankedValue Duration { get; private set; }
        public int Count { get; private set; }
        public float Apart { get; private set; }
        public TreadEffect Tread { get; private set; } = null!;
        public string Ability { get; private set; } = "";

        private IEffect[] _pulse = Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            Vec2 from = ctx.Caster.Position, way = (ctx.Point - from).Normalized;
            if (way == Vec2.Zero) way = ctx.Caster.Facing;
            Vec2 beside = new Vec2(-way.Y, way.X);
            float radius = Width * 0.5f, length = Length.At(ctx.Rank);
            int steps = Math.Max(1, (int)Math.Ceiling((length - Width) / (Width * 0.7f)));
            for (int f = 0; f < Count; f++)
            {
                Vec2 start = from + beside * (Apart * (f - (Count - 1) * 0.5f));
                for (int i = 0; i <= steps; i++)
                    ctx.World.Areas.Spawn(ctx.Caster, start + way * (radius + (length - Width) * i / steps), radius, Affects.All, ctx.Rank, ctx.World.Tick,
                        0, PulseTicks, SimInfo.SecondsToTicks(Duration.At(ctx.Rank)), _pulse, ability: Ability);
            }
        }

        public static PloughEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new PloughEffect
            {
                Length = r.RequireRanked("length"),
                Width = r.RequireFloat("width"),
                Duration = r.RequireRanked("duration"),
                Count = r.OptionalInt("count", 1),
                Apart = r.OptionalFloat("apart", 0f),
                Tread = TreadEffect.Read(r, registry),
                Ability = EffectOwner.AbilityOf(r.Path),
            };
            effect._pulse = new IEffect[] { effect.Tread };
            if (!(effect.Width > 0f) || effect.Length.Min <= effect.Width) r.Error("width must be positive and length more than it");
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            if (effect.Count < 1 || (effect.Count > 1 && !(effect.Apart > 0f))) r.Error("count must be from 1, and several must be apart");
            return effect;
        }
    }

    /// <summary>What a furrow does to whoever is in it.</summary>
    public sealed class TreadEffect : IEffect
    {
        public float Every { get; private set; }
        public IEffect[] OnTread { get; private set; } = Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            Unit? foot = ctx.Target;
            if (foot == null || foot.Role == UnitRole.Structure || !foot.Furrow.Tread(ctx.Caster.Id, ctx.World.Tick, SimInfo.SecondsToTicks(Every))) return;
            for (int i = 0; i < OnTread.Length; i++) OnTread[i].Apply(ctx);
        }

        internal static TreadEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new TreadEffect { Every = r.RequireFloat("every"), OnTread = registry.ParseList(r, "onTread") };
            if (!(effect.Every > 0f)) r.Error("every must be positive");
            return effect;
        }
    }

    /// <summary><c>{ "type": "Bog", "area": {…}, "on": [...] }</c>. What befalls only those enemies in the area who stand in a furrow of his.</summary>
    public sealed class BogEffect : IAreaEffect
    {
        public Area Area { get; private set; }
        public IEffect[] On { get; private set; } = Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            World world = ctx.World;
            List<Unit> stuck = world.StruckBuffer; // the effects themselves use the other buffer
            EffectTargets.Collect(ctx, Area, Affects.Enemies, stuck);
            for (int u = 0; u < stuck.Count; u++)
            {
                if (!stuck[u].Furrow.IsIn(ctx.Caster.Id, world.Tick)) continue;
                var one = new EffectContext(world, ctx.Caster, ctx.Rank, stuck[u].Position, stuck[u]);
                for (int i = 0; i < On.Length; i++) On[i].Apply(one);
            }
        }

        public static BogEffect Read(ObjectReader r, EffectRegistry registry) => new BogEffect { Area = Area.Read(r), On = registry.ParseList(r, "on") };
    }
}
