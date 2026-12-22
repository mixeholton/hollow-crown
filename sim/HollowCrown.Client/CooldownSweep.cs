using System;
using HollowCrown.Sim.Core;

namespace HollowCrown.Client
{
    /// <summary>
    /// The dark part of an ability's button while it cools: what a clock hand going round once from twelve has still
    /// to pass. A shape on the unit square, x right and y down as a screen has them, as a fan round the middle.
    /// </summary>
    public static class CooldownSweep
    {
        /// <summary>The middle, where the hand is, four corners and twelve o'clock.</summary>
        public const int MaxPoints = 7;

        /// <summary>
        /// Fills <paramref name="points"/> clockwise from the middle for the share still to wait and says how many;
        /// 0 for nothing left. Consecutive points with the first make the triangles.
        /// </summary>
        public static int Fill(float share, Vec2[] points)
        {
            if (points == null || points.Length < MaxPoints) throw new ArgumentException($"room for {MaxPoints} points", nameof(points));
            if (!(share > 0f)) return 0;
            double hand = 1.0 - Math.Min(share, 1f); // in turns from twelve
            double x = Math.Sin(hand * 2 * Math.PI), y = -Math.Cos(hand * 2 * Math.PI);
            double reach = 0.5 / Math.Max(Math.Abs(x), Math.Abs(y)); // to the square's edge
            int n = 0;
            points[n++] = new Vec2(0.5f, 0.5f);
            points[n++] = new Vec2((float)(0.5 + x * reach), (float)(0.5 + y * reach));
            if (hand < 0.125) points[n++] = new Vec2(1f, 0f);
            if (hand < 0.375) points[n++] = new Vec2(1f, 1f);
            if (hand < 0.625) points[n++] = new Vec2(0f, 1f);
            if (hand < 0.875) points[n++] = new Vec2(0f, 0f);
            points[n++] = new Vec2(0.5f, 0f);
            return n;
        }
    }
}
