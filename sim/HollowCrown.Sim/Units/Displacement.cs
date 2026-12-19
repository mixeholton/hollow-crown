using System;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    public enum DisplacementKind : byte
    {
        None,
        /// <summary>The unit moves itself (a dash or leap). Ends early if a knockback hits.</summary>
        Dash,
        /// <summary>Someone else moves the unit. Always wins over a dash and replaces an older knockback.</summary>
        Knockback,
    }

    /// <summary>
    /// Forced movement over time along a straight line at a fixed speed. While it runs the unit ignores its own
    /// move orders (they resume afterwards) and cannot auto-attack. Stepped by the movement system.
    /// </summary>
    public sealed class Displacement
    {
        public DisplacementKind Kind { get; private set; }
        /// <summary>Unit-length travel direction.</summary>
        public Vec2 Direction { get; private set; }
        /// <summary>Metres per second.</summary>
        public float Speed { get; private set; }
        /// <summary>Metres still to travel.</summary>
        public float Remaining { get; private set; }

        public bool IsActive => Kind != DisplacementKind.None;

        /// <summary>
        /// Starts a displacement. A dash is refused while a knockback runs; a knockback always replaces what is
        /// running. Returns false if refused or if the values cannot move the unit.
        /// </summary>
        public bool Start(DisplacementKind kind, Vec2 direction, float speed, float distance)
        {
            if (kind == DisplacementKind.None) return false;
            if (!(speed > 0f) || !(distance > 0f) || float.IsInfinity(speed) || float.IsInfinity(distance)) return false;
            if (!direction.IsFinite || direction.LengthSquared <= 0f) return false;
            if (kind == DisplacementKind.Dash && Kind == DisplacementKind.Knockback) return false;

            Kind = kind;
            Direction = direction.Normalized;
            Speed = speed;
            Remaining = distance;
            return true;
        }

        /// <summary>Distance moved this tick; ends the displacement when nothing remains.</summary>
        internal Vec2 Step(float seconds)
        {
            if (Kind == DisplacementKind.None) return Vec2.Zero;
            float step = Math.Min(Speed * seconds, Remaining);
            Remaining -= step;
            Vec2 delta = Direction * step;
            if (Remaining <= 0f) Clear();
            return delta;
        }

        public void Clear()
        {
            Kind = DisplacementKind.None;
            Direction = Vec2.Zero;
            Speed = 0f;
            Remaining = 0f;
        }
    }
}
