using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>A node of the paths: x from the left and y from the TOP of the background picture (fractions), like LodgePlace.</summary>
    [Serializable]
    public class PathNode
    {
        public string id;
        public float x, y;
        public PathNode(string id, float x, float y) { this.id = id; this.x = x; this.y = y; }
    }

    /// <summary>A piece of path between two nodes. An end may also be "door:ID" or "work:ID" (the door and the work point of the place with this id, worked out from its box).</summary>
    [Serializable]
    public class PathEdge
    {
        public string a, b;
        public PathEdge(string a, string b) { this.a = a; this.b = b; }
    }

    /// <summary>A hand correction of the door or of the work point of one place (fractions of the background picture).</summary>
    [Serializable]
    public class PathSpot
    {
        public string id;
        public float x, y;
        public PathSpot(string id, float x, float y) { this.id = id; this.x = x; this.y = y; }
    }

    /// <summary>
    /// Everything the builder beavers of one screen need (GameBalance.lodgePaths): the graph of the paths, the corrections of doors and work points, the numbers.
    /// A new building or burrow: add its box (LodgePlace), an edge from its work point ("work:ID") to the nearest node of the path and, for a burrow, an edge from its door ("door:ID") to its work point.
    /// </summary>
    [Serializable]
    public class LodgePaths
    {
        public PathNode[] nodes = LodgePathDefaults.Nodes();
        public PathEdge[] edges = LodgePathDefaults.Edges();
        /// <summary>Doors that are not at the foot of the burrow (the middle of the bottom edge of its box).</summary>
        public PathSpot[] doors = new PathSpot[0];
        /// <summary>Work points that are not just under the building (centred, workPointGap below its foot).</summary>
        public PathSpot[] workPoints = LodgePathDefaults.WorkPoints();
        /// <summary>The node where a beaver stands when there is no burrow to come out of.</summary>
        public string gate = "gate";
        /// <summary>The work point is this far under the foot of the building, as a part of the height of the screen.</summary>
        public float workPointGap = 0.03f;
        /// <summary>The beaver fades in at the door and out in the door this long.</summary>
        public float fadeSeconds = 0.2f;
        /// <summary>A path may touch the box of an obstacle, but not go further than this (canvas units) into it.</summary>
        public float obstacleSlack = 1.5f;
        /// <summary>The lowest part of the screen where no beaver may be seen but on the path.</summary>
        public float bottomMargin = 0.08f;
    }

    /// <summary>The paths of the Great Lodge as they are drawn in the background (the sandy path), as fractions of the picture.</summary>
    public static class LodgePathDefaults
    {
        public static PathNode[] Nodes() => new[]
        {
            new PathNode("t0", 0.500f, 1.000f), new PathNode("gate", 0.514f, 0.846f), new PathNode("t2", 0.495f, 0.711f), new PathNode("hub", 0.500f, 0.609f),
            new PathNode("l1", 0.424f, 0.575f), new PathNode("l2", 0.272f, 0.570f), new PathNode("l3", 0.200f, 0.541f), new PathNode("w1", 0.370f, 0.568f),
            new PathNode("r1", 0.557f, 0.584f), new PathNode("r2", 0.610f, 0.575f), new PathNode("r3", 0.700f, 0.567f), new PathNode("r4", 0.842f, 0.558f),
            new PathNode("b3a", 0.344f, 0.593f), new PathNode("b3b", 0.224f, 0.620f), new PathNode("b3c", 0.224f, 0.764f)
        };

        public static PathEdge[] Edges() => new[]
        {
            new PathEdge("t0", "gate"), new PathEdge("gate", "t2"), new PathEdge("t2", "hub"),
            new PathEdge("hub", "l1"), new PathEdge("l1", "l2"), new PathEdge("l2", "l3"), new PathEdge("l3", "work:academy"),
            new PathEdge("l1", "w1"), new PathEdge("w1", "work:workshop"),
            new PathEdge("hub", "r1"), new PathEdge("r1", "r2"), new PathEdge("r2", "work:laboratory"), new PathEdge("r2", "r3"), new PathEdge("r3", "r4"), new PathEdge("r4", "work:factory"),
            new PathEdge("hub", "b3a"), new PathEdge("b3a", "b3b"), new PathEdge("b3b", "b3c"), new PathEdge("b3c", "work:burrow3"),
            new PathEdge("gate", "work:burrow1"), new PathEdge("gate", "work:burrow2"), new PathEdge("gate", "work:burrow4"), new PathEdge("t0", "work:burrow5"),
            new PathEdge("door:burrow1", "work:burrow1"), new PathEdge("door:burrow2", "work:burrow2"), new PathEdge("door:burrow3", "work:burrow3"),
            new PathEdge("door:burrow4", "work:burrow4"), new PathEdge("door:burrow5", "work:burrow5")
        };

        /// <summary>
        /// Burrow 5 stands at the lower edge of the picture: its work point is beside it, not under it. The Academy: burrow 3 reaches nearly to its foot, so its work point is
        /// 0.022 (not 0.03) under the foot, still centred.
        /// </summary>
        public static PathSpot[] WorkPoints() => new[] { new PathSpot("burrow5", 0.335f, 0.966f), new PathSpot("academy", 0.141f, 0.545f) };
    }

    /// <summary>The work point of a building (no Unity code): beside the building, centred under its foot, never on it. The same for chambers, burrows, plots, footbridges and dams.</summary>
    public static class WorkPoints
    {
        /// <summary>Centred under the box, gap below its bottom edge (y up).</summary>
        public static LodgePoint Under(ScreenBox box, float gap) => new LodgePoint(box.X + box.Width * 0.5f, box.Y - gap);

        public static bool Centred(ScreenBox box, LodgePoint p, float part) => Math.Abs(p.X - (box.X + box.Width * 0.5f)) <= box.Width * part;

        /// <summary>The point is outside the box (a few units of slack for its edge).</summary>
        public static bool Outside(ScreenBox box, LodgePoint p, float slack) => !(p.X > box.X + slack && p.X < box.XMax - slack && p.Y > box.Y + slack && p.Y < box.YMax - slack);
    }

    /// <summary>The paths of the builder beavers (no Unity code): the graph of one screen, the shortest way round the obstacles, the door and the work point of each place.</summary>
    public sealed class PathGraph
    {
        public readonly List<string> Ids = new List<string>();
        public readonly List<LodgePoint> Points = new List<LodgePoint>();
        public readonly List<int[]> Edges = new List<int[]>();
        public LodgePaths Data;

        public int Index(string id) => Ids.IndexOf(id);
        public bool Has(string id) => Index(id) >= 0;
        public LodgePoint Point(string id) => Points[Index(id)];

        static LodgePoint Canvas(float fx, float fy) => new LodgePoint((fx - 0.5f) * LodgeScreen.Width, (0.5f - fy) * LodgeScreen.Height);

        /// <summary>The graph for these places (chambers and burrows; the places that have no box here are left out together with their edges).</summary>
        public static PathGraph Build(LodgePaths data, IEnumerable<LodgePlace> places)
        {
            var g = new PathGraph { Data = data };
            foreach (PathNode n in data.nodes) g.Add(n.id, Canvas(n.x, n.y));
            float gap = data.workPointGap * LodgeScreen.Height;
            foreach (LodgePlace p in places)
            {
                ScreenBox box = LodgeScreen.Box(p);
                LodgePoint door = new LodgePoint(box.X + box.Width * 0.5f, box.Y);
                PathSpot d = Find(data.doors, p.id);
                if (d != null) door = Canvas(d.x, d.y);
                LodgePoint work = WorkPoints.Under(box, gap);
                PathSpot w = Find(data.workPoints, p.id);
                if (w != null) work = Canvas(w.x, w.y);
                g.Add("door:" + p.id, door);
                g.Add("work:" + p.id, work);
            }
            foreach (PathEdge e in data.edges)
            {
                int a = g.Index(e.a), b = g.Index(e.b);
                if (a >= 0 && b >= 0 && a != b) g.Edges.Add(new[] { a, b });
            }
            return g;
        }

        static PathSpot Find(PathSpot[] spots, string id)
        {
            if (spots != null) foreach (PathSpot s in spots) if (s != null && s.id == id) return s;
            return null;
        }

        void Add(string id, LodgePoint p) { Ids.Add(id); Points.Add(p); }

        /// <summary>True if the piece a-b goes into the box (it may touch its edge; slack units of its inside are allowed).</summary>
        public static bool Crosses(LodgePoint a, LodgePoint b, ScreenBox box, float slack)
        {
            float x0 = box.X + slack, x1 = box.XMax - slack, y0 = box.Y + slack, y1 = box.YMax - slack;
            if (x0 >= x1 || y0 >= y1) return false;
            float t0 = 0f, t1 = 1f, dx = b.X - a.X, dy = b.Y - a.Y;
            return Clip(-dx, a.X - x0, ref t0, ref t1) && Clip(dx, x1 - a.X, ref t0, ref t1) && Clip(-dy, a.Y - y0, ref t0, ref t1) && Clip(dy, y1 - a.Y, ref t0, ref t1) && t1 - t0 > 1e-5f;
        }

        static bool Clip(float p, float q, ref float t0, ref float t1)
        {
            if (Math.Abs(p) < 1e-9f) return q >= 0f;
            float r = q / p;
            if (p < 0f) { if (r > t1) return false; if (r > t0) t0 = r; }
            else { if (r < t0) return false; if (r < t1) t1 = r; }
            return true;
        }

        /// <summary>True if the piece i of the graph is not blocked by any obstacle.</summary>
        public bool Free(int edge, IList<ScreenBox> obstacles)
        {
            LodgePoint a = Points[Edges[edge][0]], b = Points[Edges[edge][1]];
            foreach (ScreenBox box in obstacles) if (Crosses(a, b, box, Data.obstacleSlack)) return false;
            return true;
        }

        /// <summary>The shortest way along the free pieces from one node to the other, as points; false if there is none.</summary>
        public bool Route(string from, string to, IList<ScreenBox> obstacles, List<LodgePoint> way)
        {
            way.Clear();
            int s = Index(from), t = Index(to);
            if (s < 0 || t < 0) return false;
            int n = Ids.Count;
            var dist = new float[n];
            var prev = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            var open = new List<int[]>[n];
            for (int e = 0; e < Edges.Count; e++)
            {
                if (!Free(e, obstacles)) continue;
                int a = Edges[e][0], b = Edges[e][1];
                if (open[a] == null) open[a] = new List<int[]>();
                if (open[b] == null) open[b] = new List<int[]>();
                open[a].Add(new[] { b }); open[b].Add(new[] { a });
            }
            dist[s] = 0f;
            for (int step = 0; step < n; step++)
            {
                int u = -1;
                for (int i = 0; i < n; i++) if (!done[i] && dist[i] < float.MaxValue && (u < 0 || dist[i] < dist[u])) u = i;
                if (u < 0 || u == t) break;
                done[u] = true;
                if (open[u] == null) continue;
                foreach (int[] next in open[u])
                {
                    int v = next[0];
                    float d = dist[u] + Distance(Points[u], Points[v]);
                    if (d < dist[v]) { dist[v] = d; prev[v] = u; }
                }
            }
            if (dist[t] == float.MaxValue) return false;
            for (int at = t; at >= 0; at = prev[at]) way.Add(Points[at]);
            way.Reverse();
            return true;
        }

        public static float Distance(LodgePoint a, LodgePoint b) => (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        /// <summary>The door a beaver comes out of: the first free one; when there is none, the one nearest to the work point of the building. null = there is no door (the beaver starts at the gate).</summary>
        public string PickDoor(IList<string> doors, IList<bool> taken, string target)
        {
            string best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < doors.Count; i++)
            {
                if (taken != null && i < taken.Count && taken[i]) continue;
                return doors[i];
            }
            LodgePoint at = Has("work:" + target) ? Point("work:" + target) : new LodgePoint();
            foreach (string door in doors)
            {
                if (!Has("door:" + door)) continue;
                float d = Distance(Point("door:" + door), at);
                if (d < bestDistance) { bestDistance = d; best = door; }
            }
            return best;
        }

        /// <summary>The distance from a point to the nearest piece of the graph (all pieces).</summary>
        public float DistanceToPaths(float x, float y)
        {
            float best = float.MaxValue;
            foreach (int[] e in Edges)
                best = Math.Min(best, LodgeScreen.DistanceToPath(new List<LodgePoint> { Points[e[0]], Points[e[1]] }, x, y));
            return best;
        }

        /// <summary>
        /// The obstacles of a screen of the Great Lodge: every building and burrow box (a burrow that is not there yet is one too), the signs of the buildings that are closed, the title, Back and the numbers.
        /// </summary>
        public static List<ScreenBox> LodgeObstacles(IList<LodgePlace> buildings, IList<LodgePlace> burrows, IList<LodgePlace> signs, IList<bool> open)
        {
            var list = new List<ScreenBox>();
            foreach (LodgePlace b in buildings) list.Add(LodgeScreen.Box(b));
            foreach (LodgePlace b in burrows) list.Add(LodgeScreen.Box(b));
            for (int i = 0; i < signs.Count; i++)
                if (open == null || i >= open.Count || !open[i]) list.AddRange(LodgeScreen.SignParts(LodgeScreen.SignPicture(LodgeScreen.FeetX(signs[i]), LodgeScreen.FeetY(signs[i]))));
            list.Add(LodgeScreen.Title());
            list.Add(LodgeScreen.Back());
            list.Add(LodgeScreen.Numbers());
            return list;
        }
    }

    /// <summary>The walk time of a builder (the same everywhere, whatever door it comes out of): the way from the gate to the work point of the building, not longer than maxSeconds.</summary>
    public static class LodgeWalk
    {
        /// <summary>k: 0-3 the chambers, 4-8 the burrows (in the order of the places).</summary>
        public static float Seconds(LodgePaths paths, IList<LodgePlace> buildings, IList<LodgePlace> burrows, int k, float speed, float maxSeconds)
        {
            LodgePlace place = k < 4 ? (k < buildings.Count ? buildings[k] : null) : (k - 4 < burrows.Count ? burrows[k - 4] : null);
            if (place == null) return 0f;
            var all = new List<LodgePlace>(buildings);
            all.AddRange(burrows);
            PathGraph graph = PathGraph.Build(paths, all);
            var way = new List<LodgePoint>();
            var obstacles = PathGraph.LodgeObstacles(buildings, burrows, new LodgePlace[0], null);
            if (!graph.Route(paths.gate, "work:" + place.id, obstacles, way)) return 0f;
            return Math.Min(maxSeconds, LodgeScreen.PathLength(way) / Math.Max(50f, speed));
        }
    }
}
