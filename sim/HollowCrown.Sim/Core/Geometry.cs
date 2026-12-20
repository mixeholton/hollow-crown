using System;

namespace HollowCrown.Sim.Core
{
    /// <summary>Plane geometry on <see cref="Vec2"/> used by maps, pathing and vision. Allocation-free.</summary>
    public static class Geometry
    {
        /// <summary>Twice the signed area: positive for counter-clockwise points.</summary>
        public static float SignedArea2(Vec2[] polygon)
        {
            float sum = 0f;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                sum += polygon[j].X * polygon[i].Y - polygon[i].X * polygon[j].Y;
            return sum;
        }

        /// <summary>Even-odd rule. Points exactly on an edge may count either way.</summary>
        public static bool Contains(Vec2[] polygon, Vec2 p)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                Vec2 a = polygon[i], b = polygon[j];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>Cross product of (b − a) and (c − a): positive when c is left of a→b.</summary>
        public static float Cross(Vec2 a, Vec2 b, Vec2 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

        /// <summary>True if segments p1–p2 and q1–q2 share any point (touching counts).</summary>
        public static bool SegmentsIntersect(Vec2 p1, Vec2 p2, Vec2 q1, Vec2 q2)
        {
            float d1 = Cross(q1, q2, p1), d2 = Cross(q1, q2, p2), d3 = Cross(p1, p2, q1), d4 = Cross(p1, p2, q2);
            if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0))) return true;
            return (d1 == 0 && OnSegment(q1, q2, p1)) || (d2 == 0 && OnSegment(q1, q2, p2)) ||
                   (d3 == 0 && OnSegment(p1, p2, q1)) || (d4 == 0 && OnSegment(p1, p2, q2));
        }

        private static bool OnSegment(Vec2 a, Vec2 b, Vec2 p) =>
            Math.Min(a.X, b.X) <= p.X && p.X <= Math.Max(a.X, b.X) && Math.Min(a.Y, b.Y) <= p.Y && p.Y <= Math.Max(a.Y, b.Y);

        /// <summary>True if no two non-adjacent edges touch and no edge has zero length.</summary>
        public static bool IsSimple(Vec2[] polygon)
        {
            int n = polygon.Length;
            if (n < 3) return false;
            for (int i = 0; i < n; i++)
            {
                Vec2 a1 = polygon[i], a2 = polygon[(i + 1) % n];
                if (a1 == a2) return false;
                for (int j = i + 1; j < n; j++)
                {
                    if (j == i || (j + 1) % n == i || (i + 1) % n == j) continue; // neighbours share a vertex
                    if (SegmentsIntersect(a1, a2, polygon[j], polygon[(j + 1) % n])) return false;
                }
            }
            return true;
        }

        /// <summary>True if the segment a–b touches any edge of the polygon.</summary>
        public static bool SegmentCrossesPolygon(Vec2 a, Vec2 b, Vec2[] polygon)
        {
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                if (SegmentsIntersect(a, b, polygon[j], polygon[i])) return true;
            return false;
        }

        /// <summary>
        /// Where the segment from <paramref name="start"/> along unit vector <paramref name="dir"/> for
        /// <paramref name="length"/> first enters the convex polygon (either winding): the distance along it, 0 if it
        /// starts inside. Returns false if it never touches the polygon.
        /// </summary>
        public static bool SegmentEntersConvex(Vec2 start, Vec2 dir, float length, Vec2[] convex, out float along)
        {
            float enter = 0f, exit = length;
            float winding = SignedArea2(convex) >= 0f ? 1f : -1f;
            for (int i = 0; i < convex.Length; i++)
            {
                Vec2 a = convex[i], b = convex[(i + 1) % convex.Length];
                // Outward normal of edge a→b for a counter-clockwise polygon is (dy, -dx).
                var normal = new Vec2((b.Y - a.Y) * winding, -(b.X - a.X) * winding);
                float distance = normal.X * (start.X - a.X) + normal.Y * (start.Y - a.Y); // > 0: outside this edge
                float rate = normal.X * dir.X + normal.Y * dir.Y;
                if (rate == 0f)
                {
                    if (distance > 0f)
                    {
                        along = 0f;
                        return false; // parallel and outside
                    }
                    continue;
                }
                float t = -distance / rate;
                if (rate < 0f) enter = Math.Max(enter, t);
                else exit = Math.Min(exit, t);
                if (enter > exit)
                {
                    along = 0f;
                    return false;
                }
            }
            along = enter;
            return true;
        }

        /// <summary>
        /// Where the segment from <paramref name="start"/> along unit vector <paramref name="dir"/> for
        /// <paramref name="length"/> first touches the simple polygon (convex or not, either winding): the distance
        /// along it, 0 if it starts inside. Returns false if it never touches the polygon.
        /// </summary>
        public static bool SegmentFirstHitPolygon(Vec2 start, Vec2 dir, float length, Vec2[] polygon, out float along)
        {
            along = 0f;
            if (Contains(polygon, start)) return true;
            Vec2 r = dir * length;
            float best = float.MaxValue;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                Vec2 q = polygon[j];
                Vec2 s = polygon[i] - q;
                float denominator = r.X * s.Y - r.Y * s.X;
                if (denominator == 0f) continue; // parallel: the neighbouring edges catch a touch
                Vec2 qp = q - start;
                float t = (qp.X * s.Y - qp.Y * s.X) / denominator; // along the segment, 0..1
                float u = (qp.X * r.Y - qp.Y * r.X) / denominator; // along the edge, 0..1
                if (t >= 0f && t <= 1f && u >= 0f && u <= 1f && t < best) best = t;
            }
            if (best == float.MaxValue) return false;
            along = best * length;
            return true;
        }

        /// <summary>Distance from p to the segment a–b.</summary>
        public static float DistanceToSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            Vec2 ab = b - a;
            float lengthSquared = ab.LengthSquared;
            if (lengthSquared <= 0f) return Vec2.Distance(p, a);
            float t = ((p.X - a.X) * ab.X + (p.Y - a.Y) * ab.Y) / lengthSquared;
            t = t < 0f ? 0f : (t > 1f ? 1f : t);
            return Vec2.Distance(p, a + ab * t);
        }

        /// <summary>Distance from p to the nearest point of a polyline.</summary>
        public static float DistanceToPolyline(Vec2 p, Vec2[] line)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < line.Length; i++) best = Math.Min(best, DistanceToSegment(p, line[i], line[i + 1]));
            return best;
        }
    }
}
