using System;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary><c>{ "type": "Note", "note": "Low" }</c>. Cecily plays one of her three notes (<see cref="ChordState"/>).</summary>
    public sealed class NoteEffect : IEffect
    {
        public OrganNote Note { get; private set; }

        public void Apply(in EffectContext ctx) => ctx.Caster.Chord.Play(Note);

        public static NoteEffect Read(ObjectReader r)
        {
            var effect = new NoteEffect { Note = r.RequireEnum<OrganNote>("note") };
            if (effect.Note == OrganNote.None) r.Error("note must be Low, Middle or High");
            return effect;
        }
    }

    /// <summary>
    /// <c>{ "type": "Chord", "low": [...], "middle": [...], "high": [...] }</c>. Cecily's great organ sounds the notes she has played:
    /// for each kind among them its list, and a value written as a list of three is that of one, two or three such notes, not of
    /// the ability's rank. Then she begins anew.
    /// </summary>
    public sealed class ChordEffect : IEffect
    {
        public IEffect[] Low { get; private set; } = Array.Empty<IEffect>();
        public IEffect[] Middle { get; private set; } = Array.Empty<IEffect>();
        public IEffect[] High { get; private set; } = Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            ChordState played = ctx.Caster.Chord;
            int low = played.Of(OrganNote.Low), middle = played.Of(OrganNote.Middle), high = played.Of(OrganNote.High);
            played.Clear();
            Sound(ctx, Low, low);
            Sound(ctx, Middle, middle);
            Sound(ctx, High, high);
        }

        private static void Sound(in EffectContext ctx, IEffect[] effects, int count)
        {
            if (count == 0) return;
            var chord = new EffectContext(ctx.World, ctx.Caster, count, ctx.Point, ctx.Target);
            for (int i = 0; i < effects.Length; i++) effects[i].Apply(chord);
        }

        public static ChordEffect Read(ObjectReader r, EffectRegistry registry) => new ChordEffect
        {
            Low = registry.ParseList(r, "low"),
            Middle = registry.ParseList(r, "middle"),
            High = registry.ParseList(r, "high"),
        };
    }
}
