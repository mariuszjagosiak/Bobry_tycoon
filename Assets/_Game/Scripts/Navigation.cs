using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>A place on the map (pixels from the top left corner of the main map; y grows towards the viewer).</summary>
    public struct NavPoint
    {
        public float X, Y;

        public NavPoint(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float DistanceTo(NavPoint o) => (float)Math.Sqrt((X - o.X) * (double)(X - o.X) + (Y - o.Y) * (double)(Y - o.Y));
    }

    /// <summary>Something a beaver cannot walk through: a rectangle or an ellipse on the ground (map pixels).</summary>
    public class NavObstacle
    {
        public string Name;
        public float X, Y, HalfWidth, HalfHeight;
        public bool Ellipse;

        /// <summary>True if the point is inside the shape made bigger by margin.</summary>
        public bool Contains(float x, float y, float margin)
        {
            float w = HalfWidth + margin, h = HalfHeight + margin;
            if (w <= 0f || h <= 0f) return false;
            float dx = x - X, dy = y - Y;
            return Ellipse ? dx / w * (dx / w) + dy / h * (dy / h) < 1f : Math.Abs(dx) < w && Math.Abs(dy) < h;
        }
    }

    /// <summary>
    /// Where beavers can walk (no Unity code): everywhere but in the obstacles and in the water. A way is found
    /// on a grid around them, then pulled straight from corner to corner.
    /// </summary>
    public class NavMap
    {
        const float Step = 2f;     // how closely a straight piece is looked at (map pixels)
        const float Around = 400f; // how far from the two ends a way may go

        public readonly List<NavObstacle> Obstacles = new List<NavObstacle>();
        readonly List<float[]> decks = new List<float[]>(); // bridge decks: left, top, right, bottom
        readonly Func<float, float, bool> water;
        /// <summary>The ways keep this far from obstacles and water.</summary>
        public float Margin = 14f;
        public float Cell = 8f;

        public NavMap(Func<float, float, bool> isWater)
        {
            water = isWater;
        }

        /// <summary>A map whose ways keep waterGap pixels from the water (not only the margin of the obstacles).</summary>
        public static NavMap NearWater(Func<float, float, bool> isWater, float waterGap, float margin, float cell)
        {
            float wider = Math.Max(0f, waterGap - margin);
            return new NavMap((x, y) => isWater(x, y) || isWater(x + wider, y) || isWater(x - wider, y)) { Margin = margin, Cell = cell };
        }

        public void AddDeck(float left, float top, float right, float bottom) => decks.Add(new[] { left, top, right, bottom });

        bool OnDeck(float x, float y)
        {
            foreach (float[] d in decks)
            {
                if (x >= d[0] && x <= d[2] && y >= d[1] && y <= d[3]) return true;
            }
            return false;
        }

        /// <summary>What is wrong with standing here (null = nothing). No margin: the obstacle itself.</summary>
        public string Trouble(float x, float y)
        {
            foreach (NavObstacle o in Obstacles)
            {
                if (o.Contains(x, y, 0f)) return "inside " + o.Name;
            }
            return water != null && water(x, y) && !OnDeck(x, y) ? "in the water, off a bridge" : null;
        }

        /// <summary>True if a way may not go here (the margin counts).</summary>
        public bool Blocked(float x, float y)
        {
            foreach (NavObstacle o in Obstacles)
            {
                if (o.Contains(x, y, Margin)) return true;
            }
            if (water == null || OnDeck(x, y)) return false;
            return water(x, y) || water(x + Margin, y) || water(x - Margin, y);
        }

        /// <summary>
        /// Like Clear, but the first freeStart and the last freeEnd map pixels of the line are not looked at (a beaver that starts or ends beside a sign, a trunk or the door of a building
        /// stands in the margin of it).
        /// </summary>
        public bool ClearBetween(NavPoint a, NavPoint b, float freeStart, float freeEnd)
        {
            float length = a.DistanceTo(b);
            int steps = (int)Math.Ceiling(length / Step);
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0f : (float)i / steps;
                float along = length * t;
                if (along < freeStart || length - along < freeEnd) continue;
                if (Blocked(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t)) return false;
            }
            return true;
        }

        public bool Clear(NavPoint a, NavPoint b)
        {
            int steps = (int)Math.Ceiling(a.DistanceTo(b) / Step);
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0f : (float)i / steps;
                if (Blocked(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t)) return false;
            }
            return true;
        }

        /// <summary>The corners of a way from a to b, both included. Straight if nothing is between (or no way exists).</summary>
        public List<NavPoint> Path(NavPoint a, NavPoint b)
        {
            var straight = new List<NavPoint> { a, b };
            if (Clear(a, b)) return straight;

            float cell = Math.Max(2f, Cell);
            float left = Math.Min(a.X, b.X) - Around, top = Math.Min(a.Y, b.Y) - Around;
            int width = (int)((Math.Abs(a.X - b.X) + 2f * Around) / cell) + 1;
            int height = (int)((Math.Abs(a.Y - b.Y) + 2f * Around) / cell) + 1;
            var blocked = new sbyte[width * height]; // 0 = not looked at yet, 1 = free, -1 = blocked
            Func<int, bool> free = i =>
            {
                if (blocked[i] == 0) blocked[i] = Blocked(left + i % width * cell, top + i / width * cell) ? (sbyte)-1 : (sbyte)1;
                return blocked[i] > 0;
            };
            int start = NearestFree(a, left, top, cell, width, height, free);
            int goal = NearestFree(b, left, top, cell, width, height, free);
            if (start < 0 || goal < 0) return straight;

            // A*: the shortest way over neighbouring cells.
            var cost = new Dictionary<int, float> { { start, 0f } };
            var from = new Dictionary<int, int>();
            var open = new SortedSet<(float, int)> { (0f, start) };
            while (open.Count > 0)
            {
                (float, int) best = open.Min;
                open.Remove(best);
                int now = best.Item2;
                if (now == goal) break;
                int cx = now % width, cy = now / width;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = cx + dx, y = cy + dy;
                        if ((dx == 0 && dy == 0) || x < 0 || y < 0 || x >= width || y >= height) continue;
                        int next = y * width + x;
                        if (!free(next)) continue;
                        // Not across a corner: both straight neighbours of a diagonal step must be free too.
                        if (dx != 0 && dy != 0 && (!free(cy * width + x) || !free(y * width + cx))) continue;
                        float total = cost[now] + (dx != 0 && dy != 0 ? 1.4142f : 1f);
                        if (cost.TryGetValue(next, out float old) && old <= total) continue;
                        cost[next] = total;
                        from[next] = now;
                        float gx = x - goal % width, gy = y - goal / width;
                        open.Add((total + (float)Math.Sqrt(gx * gx + gy * gy), next));
                    }
                }
            }
            if (start != goal && !from.ContainsKey(goal)) return straight;

            var cells = new List<NavPoint>();
            for (int i = goal; ; i = from[i])
            {
                cells.Add(new NavPoint(left + i % width * cell, top + i / width * cell));
                if (i == start) break;
            }
            cells.Add(a);
            cells.Reverse();
            cells.Add(b);

            // Pulled straight: from every corner on to the farthest point that can be seen.
            var way = new List<NavPoint> { cells[0] };
            int at = 0;
            while (at < cells.Count - 1)
            {
                int far = cells.Count - 1;
                while (far > at + 1 && !Clear(cells[at], cells[far])) far--;
                way.Add(cells[far]);
                at = far;
            }
            return way;
        }

        int NearestFree(NavPoint p, float left, float top, float cell, int width, int height, Func<int, bool> free)
        {
            int px = (int)Math.Round((p.X - left) / cell), py = (int)Math.Round((p.Y - top) / cell);
            for (int ring = 0; ring < 30; ring++)
            {
                int found = -1;
                float distance = float.MaxValue;
                for (int y = py - ring; y <= py + ring; y++)
                {
                    for (int x = px - ring; x <= px + ring; x++)
                    {
                        if (Math.Max(Math.Abs(x - px), Math.Abs(y - py)) != ring) continue;
                        if (x < 0 || y < 0 || x >= width || y >= height || !free(y * width + x)) continue;
                        float d = p.DistanceTo(new NavPoint(left + x * cell, top + y * cell));
                        if (d < distance)
                        {
                            distance = d;
                            found = y * width + x;
                        }
                    }
                }
                if (found >= 0) return found;
            }
            return -1;
        }

        /// <summary>Out of the house: through the door to the point in front of it, then around everything to the goal.</summary>
        public List<NavPoint> Out(NavPoint door, NavPoint doorFront, NavPoint goal)
        {
            List<NavPoint> way = Path(doorFront, goal);
            way.Insert(0, door);
            return way;
        }

        /// <summary>Home: to the point in front of the door, then in.</summary>
        public List<NavPoint> Home(NavPoint from, NavPoint doorFront, NavPoint door)
        {
            List<NavPoint> way = Path(from, doorFront);
            way.Add(door);
            return way;
        }

        public static float Length(IList<NavPoint> way)
        {
            float sum = 0f;
            for (int i = 1; i < way.Count; i++) sum += way[i - 1].DistanceTo(way[i]);
            return sum;
        }

        /// <summary>The point this far along the way, and the direction (dx, dy) of the piece it is on.</summary>
        public static NavPoint Along(IList<NavPoint> way, float distance, out float dx, out float dy)
        {
            dx = dy = 0f;
            for (int i = 1; i < way.Count; i++)
            {
                NavPoint a = way[i - 1], b = way[i];
                float piece = a.DistanceTo(b);
                if (piece <= 0f) continue;
                dx = b.X - a.X;
                dy = b.Y - a.Y;
                if (distance <= piece)
                {
                    float t = Math.Max(0f, distance) / piece;
                    return new NavPoint(a.X + dx * t, a.Y + dy * t);
                }
                distance -= piece;
            }
            return way[way.Count - 1];
        }
    }

    /// <summary>
    /// Which way a walking beaver is drawn: from the side or from front/back. It does not change its mind for a
    /// small turn and not twice in a short time, so the picture does not flicker at corners.
    /// </summary>
    public struct WalkFacing
    {
        public const float Hold = 0.15f; // seconds a direction stays at least

        /// <summary>(Â±1, 0) = from the side, (0, Â±1) = back or front (y up); (0, 0) = not set yet.</summary>
        public float X, Y;
        float since;

        /// <summary>(dx, dy) = the piece of the way, y up. True if the direction changed.</summary>
        public bool Turn(float dx, float dy, float now, float hysteresis)
        {
            float ax = Math.Abs(dx), ay = Math.Abs(dy);
            if (ax + ay <= 0.0001f) return false;
            bool first = X == 0f && Y == 0f;
            bool side = first ? ax >= ay : X != 0f ? !(ay > ax * hysteresis) : ax > ay * hysteresis;
            float x = 0f, y = 0f;
            if (side)
            {
                // Left or right only changes when the way clearly goes that way.
                x = !first && X != 0f && ax < 0.2f * (ax + ay) ? X : dx >= 0f ? 1f : -1f;
            }
            else
            {
                y = !first && Y != 0f && ay < 0.2f * (ax + ay) ? Y : dy > 0f ? 1f : -1f;
            }
            if (x == X && y == Y) return false;
            if (!first && now - since < Hold) return false;
            X = x;
            Y = y;
            since = now;
            return true;
        }
    }
}
