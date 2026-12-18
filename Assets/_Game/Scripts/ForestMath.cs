using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>One tree of the forest: feet on the map (pixels), size, mirroring and colour.</summary>
    public struct ForestSpot
    {
        public float X, Row, Scale, Red, Green, Blue;
        public bool Flip;
    }

    /// <summary>The forest and the zoom of the camera (no Unity code).</summary>
    public static class ForestMath
    {
        public const float MinScale = 0.85f;
        public const float MaxScale = 1.15f;

        /// <summary>The same small differences for tree number index every time the game starts.</summary>
        public static ForestSpot Variation(int index, float x, float row)
        {
            float a = Noise(index, 1), b = Noise(index, 2), c = Noise(index, 3);
            return new ForestSpot
            {
                X = x, Row = row,
                Scale = MinScale + (MaxScale - MinScale) * a,
                Flip = Noise(index, 4) > 0.5f,
                Red = 0.86f + 0.14f * b,
                Green = 0.92f + 0.08f * c,
                Blue = 0.86f + 0.14f * Noise(index, 5)
            };
        }

        static float Noise(int index, int salt)
        {
            double v = Math.Sin(index * 127.1 + salt * 311.7) * 43758.5453;
            return (float)(v - Math.Floor(v));
        }

        // The visible part of tree.png: width / height, and where the foot of the trunk is (from the left).
        public const float TreeAspect = 1173f / 1140f, TreeFoot = 0.467f;

        /// <summary>The leftmost point of the crown of a tree (map pixels); height = of a tree at scale 1.</summary>
        public static float CrownLeft(ForestSpot tree, float height) =>
            tree.X - height * tree.Scale * TreeAspect * (tree.Flip ? 1f - TreeFoot : TreeFoot);

        /// <summary>
        /// How far all trees move left (negative: right) so that the leftmost crown begins at edge. They all
        /// move by the same way, so the distances between them stay.
        /// </summary>
        public static float ShiftToEdge(IList<ForestSpot> trees, float height, float edge)
        {
            if (trees.Count == 0) return 0f;
            float left = float.MaxValue;
            foreach (ForestSpot tree in trees) left = Math.Min(left, CrownLeft(tree, height));
            return left - edge;
        }

        /// <summary>The foot of a tree, moved left if it is closer to the water (column bankX) than margin.</summary>
        public static float AwayFromWater(float x, float bankX, float margin) => Math.Min(x, bankX - Math.Max(0f, margin));

        /// <summary>The working tree: the one nearest to the house (-1 if there is none).</summary>
        public static int Nearest(IList<ForestSpot> trees, float x, float row)
        {
            int best = -1;
            double distance = double.MaxValue;
            for (int i = 0; i < trees.Count; i++)
            {
                double dx = trees[i].X - x, dy = trees[i].Row - row;
                double d = dx * dx + dy * dy;
                if (d >= distance) continue;
                distance = d;
                best = i;
            }
            return best;
        }
    }

    /// <summary>A point on the map in world units (x to the right, y up).</summary>
    public struct MapXY
    {
        public float X, Y;

        public MapXY(float x, float y)
        {
            X = x;
            Y = y;
        }
    }

    /// <summary>Plane geometry of the landscape (no Unity code; world units, y up). The areas of the map are convex polygons.</summary>
    public static class MapGeometry
    {
        const float Tolerance = 1e-4f;

        /// <summary>True if the point is inside the convex polygon or on its edge (the corners in either order).</summary>
        public static bool InConvex(IList<MapXY> polygon, float x, float y)
        {
            int n = polygon == null ? 0 : polygon.Count;
            if (n < 3) return false;
            bool positive = false, negative = false;
            for (int i = 0; i < n; i++)
            {
                MapXY a = polygon[i], b = polygon[(i + 1) % n];
                double cross = (b.X - (double)a.X) * (y - (double)a.Y) - (b.Y - (double)a.Y) * (x - (double)a.X);
                double length = Math.Sqrt((b.X - (double)a.X) * (b.X - (double)a.X) + (b.Y - (double)a.Y) * (b.Y - (double)a.Y));
                if (length <= 0.0) continue;
                double distance = cross / length; // signed distance from the edge
                if (distance > Tolerance) positive = true;
                else if (distance < -Tolerance) negative = true;
            }
            return !(positive && negative);
        }

        public static bool InTriangle(MapXY a, MapXY b, MapXY c, float x, float y) => InConvex(new[] { a, b, c }, x, y);

        /// <summary>The whole rectangle (left, bottom, right, top) is inside the convex polygon.</summary>
        public static bool RectInConvex(IList<MapXY> polygon, float left, float bottom, float right, float top) =>
            InConvex(polygon, left, bottom) && InConvex(polygon, right, bottom) && InConvex(polygon, left, top) && InConvex(polygon, right, top);

        public static float DistanceToSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            double dx = bx - (double)ax, dy = by - (double)ay;
            double length2 = dx * dx + dy * dy;
            double t = length2 <= 0.0 ? 0.0 : Math.Max(0.0, Math.Min(1.0, ((px - (double)ax) * dx + (py - (double)ay) * dy) / length2));
            double ex = ax + t * dx - px, ey = ay + t * dy - py;
            return (float)Math.Sqrt(ex * ex + ey * ey);
        }

        /// <summary>The area (width times height) that two rectangles (left, bottom, right, top) share; 0 if they only touch.</summary>
        public static float Shared(float[] a, float[] b)
        {
            float w = Math.Min(a[2], b[2]) - Math.Max(a[0], b[0]), h = Math.Min(a[3], b[3]) - Math.Max(a[1], b[1]);
            return w > 0f && h > 0f ? w * h : 0f;
        }

        public static float Area(float[] r) => Math.Max(0f, r[2] - r[0]) * Math.Max(0f, r[3] - r[1]);

        /// <summary>True if the segment a-b passes through the rectangle (left, bottom, right, top), or ends inside it.</summary>
        public static bool SegmentHitsRect(float ax, float ay, float bx, float by, float left, float bottom, float right, float top)
        {
            double t0 = 0.0, t1 = 1.0, dx = bx - (double)ax, dy = by - (double)ay;
            double[] p = { -dx, dx, -dy, dy };
            double[] q = { ax - (double)left, right - (double)ax, ay - (double)bottom, top - (double)ay };
            for (int i = 0; i < 4; i++)
            {
                if (p[i] == 0.0)
                {
                    if (q[i] < 0.0) return false;
                    continue;
                }
                double t = q[i] / p[i];
                if (p[i] < 0.0) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
            }
            return true;
        }
    }

    /// <summary>A piece of road (or a point, when both ends are the same) that no tree may come near.</summary>
    public struct AvoidSegment
    {
        public float AX, AY, BX, BY, Clearance;

        public AvoidSegment(float ax, float ay, float bx, float by, float clearance)
        {
            AX = ax;
            AY = ay;
            BX = bx;
            BY = by;
            Clearance = clearance;
        }
    }

    /// <summary>A place that no tree foot may stand in (left, bottom, right, top): the room in front of a sign, where a crown would hide it.</summary>
    public struct AvoidBox
    {
        public float Left, Bottom, Right, Top;

        public AvoidBox(float left, float bottom, float right, float top)
        {
            Left = left;
            Bottom = bottom;
            Right = right;
            Top = top;
        }
    }

    /// <summary>One tree that the scatter made: the foot (world units) and the size.</summary>
    public struct ScatterTree
    {
        public float X, Y, Scale;
    }

    /// <summary>The settings of the scatter (WorldConfig: forest...).</summary>
    public sealed class ScatterRules
    {
        public int Seed = 18, Count = 40;
        /// <summary>The feet of two trees are at least this far apart (world units).</summary>
        public float MinSpacing = 1.2f;
        public float MinScale = 0.8f, MaxScale = 1.2f;
        /// <summary>The height of a tree of scale 1 (world units).</summary>
        public float TreeHeight = 2.6f;
        /// <summary>The whole tree stays under this (the top edge of the world) and right of LeftLimit (its left edge).</summary>
        public float TopLimit = float.MaxValue, LeftLimit = float.MinValue;
        /// <summary>The number of the first tree of the scatter in the forest (its mirroring and colour come from its number).</summary>
        public int FirstIndex;
        public int Attempts = 20000;
    }

    /// <summary>
    /// More trees for the forest (no Unity code): random places in an area, the same every time (the seed), not too close to each other, to the old trees, to roads or to the room
    /// in front of the signs, with the whole tree inside the world.
    /// </summary>
    public static class ForestScatter
    {
        /// <summary>A small repeatable random number generator (xorshift), 0 up to 1.</summary>
        public sealed class Random01
        {
            uint state;

            public Random01(int seed)
            {
                state = unchecked((uint)seed * 2654435761u + 0x9E3779B9u);
                if (state == 0u) state = 1u;
                for (int i = 0; i < 4; i++) Next();
            }

            public float Next()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (state & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>Why a place is not allowed for a tree (null = allowed).</summary>
        public static string Reject(ScatterRules rules, IList<MapXY> area, IList<MapXY> others, IList<AvoidSegment> roads, IList<AvoidBox> rooms,
                                    float x, float y, float scale, bool flip)
        {
            if (!MapGeometry.InConvex(area, x, y)) return "outside the area";
            float height = rules.TreeHeight * scale;
            if (y + height > rules.TopLimit) return "the crown leaves the world at the top";
            float left = x - height * ForestMath.TreeAspect * (flip ? 1f - ForestMath.TreeFoot : ForestMath.TreeFoot);
            if (left < rules.LeftLimit) return "the crown leaves the world at the left";
            foreach (MapXY o in others)
                if ((o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y) < rules.MinSpacing * rules.MinSpacing) return "too close to another tree";
            foreach (AvoidSegment s in roads)
                if (MapGeometry.DistanceToSegment(x, y, s.AX, s.AY, s.BX, s.BY) < s.Clearance) return "on a road";
            foreach (AvoidBox b in rooms)
                if (x >= b.Left && x <= b.Right && y >= b.Bottom && y <= b.Top) return "in front of a sign";
            return null;
        }

        /// <summary>
        /// Up to rules.Count trees (fewer if the area is full). others: the feet of the trees that already stand (world units). The trees are made one after the other, so the
        /// first ones do not change when the count grows.
        /// </summary>
        public static List<ScatterTree> Generate(ScatterRules rules, IList<MapXY> area, IList<MapXY> others, IList<AvoidSegment> roads, IList<AvoidBox> rooms)
        {
            var result = new List<ScatterTree>();
            if (area == null || area.Count < 3 || rules.Count <= 0) return result;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (MapXY p in area)
            {
                minX = Math.Min(minX, p.X);
                maxX = Math.Max(maxX, p.X);
                minY = Math.Min(minY, p.Y);
                maxY = Math.Max(maxY, p.Y);
            }
            var feet = new List<MapXY>(others ?? new MapXY[0]);
            var random = new Random01(rules.Seed);
            for (int attempt = 0; attempt < rules.Attempts && result.Count < rules.Count; attempt++)
            {
                float x = minX + (maxX - minX) * random.Next(), y = minY + (maxY - minY) * random.Next();
                float scale = rules.MinScale + (rules.MaxScale - rules.MinScale) * random.Next();
                bool flip = ForestMath.Variation(rules.FirstIndex + result.Count, 0f, 0f).Flip;
                if (Reject(rules, area, feet, roads ?? new AvoidSegment[0], rooms ?? new AvoidBox[0], x, y, scale, flip) != null) continue;
                result.Add(new ScatterTree { X = x, Y = y, Scale = scale });
                feet.Add(new MapXY(x, y));
            }
            return result;
        }
    }

    public static class ZoomMath
    {
        /// <summary>
        /// The smallest zoom at which the view is not larger than the world. halfWidth and halfHeight are half
        /// of the view at zoom 1, in world units.
        /// </summary>
        public static float Fit(float halfWidth, float halfHeight, float worldWidth, float worldHeight)
        {
            if (!(worldWidth > 0f) || !(worldHeight > 0f)) return 0f;
            return Math.Max(2f * halfWidth / worldWidth, 2f * halfHeight / worldHeight);
        }

        /// <summary>How far out the camera may go on this screen.</summary>
        public static float Smallest(float minZoom, float halfWidth, float halfHeight, float worldWidth, float worldHeight)
        {
            return Math.Max(minZoom, Fit(halfWidth, halfHeight, worldWidth, worldHeight));
        }

        /// <summary>
        /// The zoom at which the whole world is in view (both its width and its height; on a screen of another shape there is a bit of empty space beside or over it).
        /// </summary>
        public static float WholeWorld(float halfWidth, float halfHeight, float worldWidth, float worldHeight)
        {
            if (!(worldWidth > 0f) || !(worldHeight > 0f)) return 0f;
            return Math.Min(2f * halfWidth / worldWidth, 2f * halfHeight / worldHeight);
        }

        /// <summary>How far out the camera may go: the whole world, but not farther than floor.</summary>
        public static float Farthest(float floor, float halfWidth, float halfHeight, float worldWidth, float worldHeight)
        {
            return Math.Max(floor, WholeWorld(halfWidth, halfHeight, worldWidth, worldHeight));
        }

        public static float Clamp(float zoom, float min, float max)
        {
            if (float.IsNaN(zoom)) return min;
            return Math.Max(min, Math.Min(Math.Max(min, max), zoom));
        }

        /// <summary>
        /// The camera middle after zooming from one zoom to another, so that the world point under the fingers
        /// (focus) stays where it is on the screen. One axis.
        /// </summary>
        public static float Around(float camera, float focus, float oldZoom, float newZoom)
        {
            return newZoom <= 0f ? camera : focus + (camera - focus) * oldZoom / newZoom;
        }

        /// <summary>The zoom eases to its target (by ratio, so zooming in and out feel the same).</summary>
        public static float Ease(float zoom, float target, float speed, float dt)
        {
            if (zoom <= 0f || target <= 0f) return target;
            double part = 1.0 - Math.Exp(-Math.Max(0f, speed) * Math.Max(0f, dt));
            float next = (float)(zoom * Math.Pow(target / zoom, part));
            return Math.Abs(next - target) < 0.001f ? target : next;
        }
    }
}
