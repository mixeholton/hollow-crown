using System;
using HollowCrown.Sim.Core;

namespace HollowCrown.Net
{
    /// <summary>
    /// The protocol's precision (docs/BLUEPRINT.md §3): map coordinates to 1 cm, facing to 8 bits (1.4°), health and
    /// resource as whole numbers rounded up (a unit with 0.3 health shows 1, never a living 0).
    /// </summary>
    public static class Quantize
    {
        /// <summary>Coordinates on the wire cover [−100, 300] m in 1 cm steps (16 bits): any map up to 300 m, and
        /// aim points well outside it. Anything beyond is clamped.</summary>
        public const float CoordinateMin = -100f, CoordinateMax = 300f;
        /// <summary>Steps per metre. A whole number, so every step is an exact decimal: 0 m comes back as 0, not 2 µm off.</summary>
        public const int CoordinateScale = 100;
        public const int AngleBits = 8;
        /// <summary>Health, resource and gold on the wire: 0 to 2^20 − 1, rounded up and clamped.</summary>
        public const int MaxWhole = (1 << 20) - 1;

        /// <summary>Steps of 1/<paramref name="scale"/> from <paramref name="min"/> to <paramref name="max"/>.</summary>
        public static int Steps(float min, float max, int scale)
        {
            if (scale <= 0 || !(max > min)) throw new ArgumentOutOfRangeException(nameof(scale));
            return (int)(Math.Round((double)max * scale) - Math.Round((double)min * scale));
        }

        /// <summary>The step index nearest <paramref name="value"/>, clamped to [0, steps]; NaN goes to 0.</summary>
        public static int ToSteps(float value, float min, int scale, int steps)
        {
            // .NET 9+ turns (int)NaN into 0 anyway; Mono and IL2CPP give int.MinValue, so say it outright.
            if (float.IsNaN(value)) return 0;
            double k = Math.Round((double)value * scale) - Math.Round((double)min * scale);
            return k <= 0 ? 0 : k >= steps ? steps : (int)k;
        }

        /// <summary>Step <paramref name="k"/> as the float nearest its exact decimal value.</summary>
        public static float FromSteps(int k, float min, int scale) =>
            (float)((k + Math.Round((double)min * scale)) / scale);

        /// <summary>What a coordinate reads as after a trip over the wire.</summary>
        public static float Coordinate(float value) =>
            FromSteps(ToSteps(value, CoordinateMin, CoordinateScale, Steps(CoordinateMin, CoordinateMax, CoordinateScale)), CoordinateMin, CoordinateScale);

        public static Vec2 Point(Vec2 p) => new Vec2(Coordinate(p.X), Coordinate(p.Y));

        /// <summary>A facing as one of 256 directions, 0 along +x, counter-clockwise.</summary>
        public static int ToAngle(Vec2 facing)
        {
            if (!facing.IsFinite || facing.LengthSquared == 0f) return 0; // explicit for Unity's runtimes, as in ToSteps
            double turns = Math.Atan2(facing.Y, facing.X) / (2 * Math.PI);
            int k = (int)Math.Round(turns * (1 << AngleBits));
            return k & ((1 << AngleBits) - 1);
        }

        public static Vec2 FromAngle(int angle)
        {
            double radians = (angle & ((1 << AngleBits) - 1)) * (2 * Math.PI / (1 << AngleBits));
            return new Vec2((float)Math.Cos(radians), (float)Math.Sin(radians));
        }

        /// <summary>A non-negative amount as a whole number, rounded up and clamped to <see cref="MaxWhole"/>.</summary>
        public static int ToWhole(float amount)
        {
            if (!(amount > 0f)) return 0; // NaN and negatives
            double up = Math.Ceiling(amount);
            return up >= MaxWhole ? MaxWhole : (int)up;
        }
    }
}
