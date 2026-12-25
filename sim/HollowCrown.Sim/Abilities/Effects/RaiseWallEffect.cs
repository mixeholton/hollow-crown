using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "RaiseWall", "length": 6, "thickness": 1, "duration": 4 }</c>. Raises a wall of real terrain
    /// centred on the aimed point and running across the line from the caster to it (see
    /// <see cref="Terrain.TerrainWalls"/>). Units caught inside are pushed out by movement.
    /// With <c>"cloth": true</c> it is a curtain: anyone walks through it, nobody sees through it, and it stops only the
    /// other side's skillshots.
    /// </summary>
    public sealed class RaiseWallEffect : IEffect
    {
        public RankedValue Length { get; private set; }
        public RankedValue Thickness { get; private set; }
        public RankedValue Duration { get; private set; }
        public bool Cloth { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            Vec2 aim = ctx.Point - ctx.Caster.Position;
            Vec2 facing = aim.LengthSquared > 1e-6f ? aim * (1f / aim.Length) : ctx.Caster.Facing;
            long expires = ctx.World.Tick + System.Math.Max(1, SimInfo.SecondsToTicks(Duration.At(ctx.Rank)));
            ctx.World.Terrain.Raise(ctx.World.Navigation, ctx.Point, facing, Length.At(ctx.Rank), Thickness.At(ctx.Rank), expires, ctx.Caster.Team, Cloth);
        }

        public static RaiseWallEffect Read(ObjectReader r)
        {
            var effect = new RaiseWallEffect
            {
                Length = r.RequireRanked("length"),
                Thickness = r.RequireRanked("thickness"),
                Duration = r.RequireRanked("duration"),
                Cloth = r.OptionalBool("cloth", false),
            };
            if (effect.Length.Min <= 0f || effect.Thickness.Min <= 0f || effect.Duration.Min <= 0f)
                r.Error("length, thickness and duration must be positive");
            return effect;
        }
    }
}
