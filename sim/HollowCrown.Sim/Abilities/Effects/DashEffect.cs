using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>How far a dash goes when the aimed point is closer than its distance.</summary>
    public enum DashMode : byte
    {
        /// <summary>Stop on the aimed point (or touching the aimed unit), never further than the distance.</summary>
        UpToPoint,
        /// <summary>Always travel the whole distance toward the aim.</summary>
        Full,
    }

    /// <summary>
    /// <c>{ "type": "Dash", "distance": 4, "speed": 20, "mode": "UpToPoint" }</c>. Moves the caster toward the aimed
    /// point or unit over time. Refused while the caster is knocked back, rooted, stunned or knocked up.
    /// </summary>
    public sealed class DashEffect : IFootEffect
    {
        public bool MovesCaster => true;
        public RankedValue Distance { get; private set; }
        public RankedValue Speed { get; private set; }
        public DashMode Mode { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            Unit caster = ctx.Caster;
            if (!caster.CanMove(ctx.World.Tick)) return; // rooted, stunned or knocked up
            Vec2 aim = ctx.Target != null ? ctx.Target.Position : ctx.Point;
            Vec2 toAim = aim - caster.Position;
            float aimDistance = toAim.Length;
            if (ctx.Target != null) aimDistance -= caster.Radius + ctx.Target.Radius;

            Vec2 direction = toAim.LengthSquared > 0f ? toAim * (1f / toAim.Length) : caster.Facing;
            float distance = Distance.At(ctx.Rank);
            if (Mode == DashMode.UpToPoint && aimDistance < distance) distance = aimDistance;
            if (distance <= 0f) return;

            if (caster.Displacement.Start(DisplacementKind.Dash, direction, Speed.At(ctx.Rank), distance))
                caster.Facing = direction;
        }

        public static DashEffect Read(ObjectReader r)
        {
            var effect = new DashEffect
            {
                Distance = r.RequireRanked("distance"),
                Speed = r.RequireRanked("speed"),
                Mode = r.OptionalEnum("mode", DashMode.UpToPoint),
            };
            if (effect.Distance.Min <= 0f) r.Error("distance must be positive");
            if (effect.Speed.Min <= 0f) r.Error("speed must be positive");
            return effect;
        }
    }
}
