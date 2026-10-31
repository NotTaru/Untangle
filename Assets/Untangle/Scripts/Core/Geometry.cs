using System;

namespace Untangle.Core
{
    [Serializable]
    public struct Vec2
    {
        public float x, y;
        public Vec2(float x, float y) { this.x = x; this.y = y; }
        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.x + b.x, a.y + b.y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.x - b.x, a.y - b.y);
        public static Vec2 operator *(Vec2 a, float k) => new Vec2(a.x * k, a.y * k);
        public float Length => (float)Math.Sqrt(x * x + y * y);
        public static float Dist(Vec2 a, Vec2 b) => (a - b).Length;
        public override string ToString() => $"({x:0.#},{y:0.#})";
    }

    public static class Geo
    {
        const float Eps = 1e-4f;

        static float Cross(Vec2 a, Vec2 b, Vec2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        static int Sign(float v) => v > Eps ? 1 : (v < -Eps ? -1 : 0);

        /// Proper crossing: the segments cut each other in their middles.
        public static bool SegmentsCross(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
        {
            int d1 = Sign(Cross(a, b, c)), d2 = Sign(Cross(a, b, d));
            int d3 = Sign(Cross(c, d, a)), d4 = Sign(Cross(c, d, b));
            return d1 * d2 < 0 && d3 * d4 < 0;
        }

        public static bool TryIntersection(Vec2 a, Vec2 b, Vec2 c, Vec2 d, out Vec2 p)
        {
            float den = (a.x - b.x) * (c.y - d.y) - (a.y - b.y) * (c.x - d.x);
            p = default;
            if (Math.Abs(den) < Eps) return false;
            float t = ((a.x - c.x) * (c.y - d.y) - (a.y - c.y) * (c.x - d.x)) / den;
            p = new Vec2(a.x + t * (b.x - a.x), a.y + t * (b.y - a.y));
            return true;
        }

        /// Both segments on the same line and sharing more than a point.
        public static bool CollinearOverlap(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
        {
            if (Math.Abs(Cross(a, b, c)) > 1e-3f || Math.Abs(Cross(a, b, d)) > 1e-3f) return false;
            bool useX = Math.Abs(a.x - b.x) >= Math.Abs(a.y - b.y);
            float a0 = useX ? a.x : a.y, a1 = useX ? b.x : b.y;
            float c0 = useX ? c.x : c.y, c1 = useX ? d.x : d.y;
            float lo1 = Math.Min(a0, a1), hi1 = Math.Max(a0, a1);
            float lo2 = Math.Min(c0, c1), hi2 = Math.Max(c0, c1);
            return Math.Min(hi1, hi2) - Math.Max(lo1, lo2) > 1e-3f;
        }

        public static float DistPointSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            Vec2 ab = b - a;
            float len2 = ab.x * ab.x + ab.y * ab.y;
            if (len2 < Eps) return Vec2.Dist(p, a);
            float t = ((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / len2;
            t = Math.Max(0, Math.Min(1, t));
            return Vec2.Dist(p, a + ab * t);
        }
    }
}
