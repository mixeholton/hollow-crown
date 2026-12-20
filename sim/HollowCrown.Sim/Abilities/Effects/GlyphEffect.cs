using System.Collections.Generic;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Glyph", "kind": "fire", "radius": 2, "duration": 3, "interval": 0.5, "onPulse": [ … ],
    /// "combos": [ { "with": "binding", "effects": [ … ] } ] }</c> (Quill, docs/BLUEPRINT.md §13). Writes a glyph:
    /// a ground area like SpawnArea, tagged with its kind. If it is written overlapping one of the caster's own
    /// glyphs of a kind it has a combo with, neither glyph stays: the older one is erased and the combo's effects
    /// are cast at the midpoint of the two (a self-cast there: give them a circle area). The oldest-slot match wins.
    /// </summary>
    public sealed class GlyphEffect : IEffect
    {
        public string Kind { get; private set; } = "";
        public int KindHash { get; private set; }
        public RankedValue Radius { get; private set; }
        public RankedValue Duration { get; private set; }
        public RankedValue Interval { get; private set; }
        public Affects Affects { get; private set; }
        public IEffect[] OnPulse { get; private set; } = System.Array.Empty<IEffect>();
        /// <summary>The ability this effect belongs to, given to the glyph so clients know what to draw.</summary>
        public string Ability { get; private set; } = "";
        public int[] ComboWith { get; private set; } = System.Array.Empty<int>();
        public IEffect[][] ComboEffects { get; private set; } = System.Array.Empty<IEffect[]>();

        public void Apply(in EffectContext ctx)
        {
            int rank = ctx.Rank;
            float radius = Radius.At(rank);
            AreaPool areas = ctx.World.Areas;
            foreach (GroundArea old in areas)
            {
                if (old.GlyphKind == 0 || old.GlyphKind == KindHash || old.Source != ctx.Caster.Id) continue;
                int combo = System.Array.IndexOf(ComboWith, old.GlyphKind);
                if (combo < 0) continue;
                float reach = radius + old.Radius;
                if (Vec2.DistanceSquared(old.Center, ctx.Point) >= reach * reach) continue;

                Vec2 midpoint = (old.Center + ctx.Point) * 0.5f;
                areas.Despawn(old);
                var comboCtx = new EffectContext(ctx.World, ctx.Caster, rank, midpoint, null);
                IEffect[] effects = ComboEffects[combo];
                for (int i = 0; i < effects.Length; i++) effects[i].Apply(comboCtx);
                return;
            }

            areas.Spawn(ctx.Caster, ctx.Point, radius, Affects, rank, ctx.World.Tick, 0,
                SimInfo.SecondsToTicks(Interval.At(rank)), SimInfo.SecondsToTicks(Duration.At(rank)), OnPulse, KindHash, ability: Ability);
        }

        public static GlyphEffect Read(ObjectReader r, EffectRegistry registry)
        {
            string kind = r.RequireString("kind");
            var effect = new GlyphEffect
            {
                Kind = kind,
                KindHash = kind.Length == 0 ? 0 : Fnv1a.Hash(kind) | 1, // never 0, which means "not a glyph"
                Radius = r.RequireRanked("radius"),
                Duration = r.RequireRanked("duration"),
                Interval = r.RequireRanked("interval"),
                Affects = r.OptionalEnum("affects", Affects.Enemies),
                OnPulse = registry.ParseList(r, "onPulse"),
                Ability = EffectOwner.AbilityOf(r.Path),
            };
            if (kind.Length == 0) r.Error("kind must name the glyph");
            if (effect.Radius.Min <= 0f || effect.Duration.Min <= 0f) r.Error("radius and duration must be positive");
            if (effect.Interval.Min < (float)SimInfo.SecondsPerTick * 0.5f) r.Error("interval must be at least one tick");

            var with = new List<int>();
            var effects = new List<IEffect[]>();
            IReadOnlyList<JsonValue> combos = r.Has("combos") ? r.RequireArray("combos") : System.Array.Empty<JsonValue>();
            for (int i = 0; i < combos.Count; i++)
            {
                ObjectReader c = r.Child(combos[i], $"{r.Path}.combos[{i}]");
                string other = c.RequireString("with");
                if (other == kind) c.Error("a glyph cannot combine with its own kind");
                with.Add(Fnv1a.Hash(other) | 1);
                effects.Add(registry.ParseList(c, "effects"));
                c.ReportUnknownProperties();
            }
            effect.ComboWith = with.ToArray();
            effect.ComboEffects = effects.ToArray();
            return effect;
        }
    }
}
