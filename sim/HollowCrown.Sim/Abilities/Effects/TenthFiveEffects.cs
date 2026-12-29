using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary><c>{ "type": "Load" }</c>. All of Fitch's tubes are full at once.</summary>
    public sealed class LoadEffect : IEffect
    {
        public void Apply(in EffectContext ctx) => ctx.Caster.Load.Refill();

        public static LoadEffect Read(ObjectReader r) => new LoadEffect();
    }

    /// <summary><c>{ "type": "Fireworks", "duration": 6 }</c>. So long Fitch need not load, and every shot bursts as his last does.</summary>
    public sealed class FireworksEffect : IEffect
    {
        public RankedValue Duration { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            LoadState load = ctx.Caster.Load;
            if (load.Rule == null) return;
            load.Refill();
            load.FreeLasts = SimInfo.SecondsToTicks(Duration.At(ctx.Rank));
            load.FreeUntil = ctx.World.Tick + load.FreeLasts;
        }

        public static FireworksEffect Read(ObjectReader r)
        {
            var effect = new FireworksEffect { Duration = r.RequireRanked("duration") };
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            return effect;
        }
    }

    /// <summary><c>{ "type": "Music", "duration": 6 }</c>. So long whatever Florian begins is on the beat.</summary>
    public sealed class MusicEffect : IEffect
    {
        public RankedValue Duration { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            BeatState beat = ctx.Caster.Beat;
            if (beat.Rule == null) return;
            beat.MusicLasts = SimInfo.SecondsToTicks(Duration.At(ctx.Rank));
            beat.MusicUntil = ctx.World.Tick + beat.MusicLasts;
        }

        public static MusicEffect Read(ObjectReader r)
        {
            var effect = new MusicEffect { Duration = r.RequireRanked("duration") };
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            return effect;
        }
    }
}
