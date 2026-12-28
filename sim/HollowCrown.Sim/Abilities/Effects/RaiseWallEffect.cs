using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "RaiseWall", "length": 6, "thickness": 1, "duration": 4 }</c>. Raises a wall of real terrain
    /// centred on the aimed point and running across the line from the caster to it (see
    /// <see cref="Terrain.TerrainWalls"/>). Units caught inside are pushed out by movement.
    /// With <c>"cloth": true</c> it is a curtain: anyone walks through it, nobody sees through it, and it stops only the
    /// other side's skillshots.
    /// With <c>"between": true</c> it lies along the line between the caster and its other body instead, no longer than the length.
    /// </summary>
    public sealed class RaiseWallEffect : IEffect
    {
        public RankedValue Length { get; private set; }
        public RankedValue Thickness { get; private set; }
        public RankedValue Duration { get; private set; }
        public bool Cloth { get; private set; }
        public bool Between { get; private set; }
        /// <summary>How much of the line between two bodies stays free at each end, in metres: they are not to be walled in.</summary>
        public const float FreeEnd = 1f;

        public void Apply(in EffectContext ctx)
        {
            Vec2 aim = ctx.Point - ctx.Caster.Position;
            Vec2 facing = aim.LengthSquared > 1e-6f ? aim * (1f / aim.Length) : ctx.Caster.Facing;
            long expires = ctx.World.Tick + System.Math.Max(1, SimInfo.SecondsToTicks(Duration.At(ctx.Rank)));
            Vec2 centre = ctx.Point;
            float length = Length.At(ctx.Rank);
            if (Between)
            {
                Unit? other = ctx.Caster.BodyAt(ctx.Caster.Body == 0 ? 1 : 0);
                if (other == null) return;
                Vec2 line = other.Position - ctx.Caster.Position;
                length = System.Math.Min(length, line.Length - 2f * FreeEnd);
                if (length <= 0f) return; // side by side: nothing lies between them
                centre = ctx.Caster.Position + line * 0.5f;
                Vec2 along = line.Normalized;
                facing = new Vec2(-along.Y, along.X);
            }
            ctx.World.Terrain.Raise(ctx.World.Navigation, centre, facing, length, Thickness.At(ctx.Rank), expires, ctx.Caster.Team, Cloth);
        }

        public static RaiseWallEffect Read(ObjectReader r)
        {
            var effect = new RaiseWallEffect
            {
                Length = r.RequireRanked("length"),
                Thickness = r.RequireRanked("thickness"),
                Duration = r.RequireRanked("duration"),
                Cloth = r.OptionalBool("cloth", false),
                Between = r.OptionalBool("between", false),
            };
            if (effect.Length.Min <= 0f || effect.Thickness.Min <= 0f || effect.Duration.Min <= 0f)
                r.Error("length, thickness and duration must be positive");
            return effect;
        }
    }
}
