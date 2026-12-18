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
        /// <summary>
        /// Every building and burrow of the Great Lodge screen is this many times bigger than its base size (around its foot, so it stands where it stood). The door spots are parts of the box
        /// and follow it; the work point gap and the corrections of the work points (measured from the foot) are multiplied by it. A building added later gets it too (LodgeLayout.Sized).
        /// </summary>
        public float buildingScale = LodgeLayout.SizeScale;
        /// <summary>
        /// Doors of burrows (id = the id of the place) as a part of its box: x from the left, y up from the bottom edge. The threshold the beaver stands on. Only a place with a door here has one
        /// (and a picture NAME_open of the same frame as its closed picture).
        /// </summary>
        public PathSpot[] doorSpots = new[] { new PathSpot("burrow1", 0.357f, 0.110f) };
        /// <summary>A door stays open until the beaver that came out is this far from the threshold (a part of the height of the screen), or doorCloseDelay seconds have passed.</summary>
        public float doorCloseDistance = 0.06f;
        /// <summary>The seconds a door stays open after the last beaver came in (and the most it stays open for one that came out).</summary>
        public float doorCloseDelay = 0.6f;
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
        public static PathSpot[] WorkPoints() => new[] { new PathSpot("burrow5", 0.335f, 0.985f), new PathSpot("academy", 0.141f, 0.545f) };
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
        /// <summary>For a door: the box of its own building, which its pieces may go into.</summary>
        public readonly Dictionary<int, ScreenBox> Owner = new Dictionary<int, ScreenBox>();

        public int Index(string id) => Ids.IndexOf(id);
        public bool Has(string id) => Index(id) >= 0;
        public LodgePoint Point(string id) => Points[Index(id)];

        static LodgePoint Canvas(float fx, float fy) => new LodgePoint((fx - 0.5f) * LodgeScreen.Width, (0.5f - fy) * LodgeScreen.Height);

        /// <summary>The graph for these places (chambers and burrows; the places that have no box here are left out together with their edges).</summary>
        public static PathGraph Build(LodgePaths data, IEnumerable<LodgePlace> places)
        {
            var g = new PathGraph { Data = data };
            foreach (PathNode n in data.nodes) g.Add(n.id, Canvas(n.x, n.y));
            float gap = data.workPointGap * LodgeScreen.Height * LodgeLayout.Size(data.buildingScale);
            foreach (LodgePlace p in places)
            {
                ScreenBox box = LodgeScreen.Box(p);
                LodgePoint door = new LodgePoint(box.X + box.Width * 0.5f, box.Y);
                PathSpot d = Find(data.doors, p.id);
                PathSpot ds = Find(data.doorSpots, p.id);
                if (ds != null) door = new LodgePoint(box.X + ds.x * box.Width, box.Y + ds.y * box.Height);
                if (d != null) door = Canvas(d.x, d.y);
                if (ds != null || d != null) g.Owner[g.Ids.Count] = box; // a door stands inside its own building
                LodgePoint work = WorkPoints.Under(box, gap);
                PathSpot w = Find(data.workPoints, p.id);
                if (w != null)
                {
                    // A hand correction was measured from the foot of the building at its base size.
                    LodgePoint corrected = Canvas(w.x, w.y);
                    float fx = LodgeScreen.FeetX(p), fy = LodgeScreen.FeetY(p);
                    float k = LodgeLayout.Size(data.buildingScale);
                    work = new LodgePoint(fx + (corrected.X - fx) * k, fy + (corrected.Y - fy) * k);
                }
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
            int ia = Edges[edge][0], ib = Edges[edge][1];
            LodgePoint a = Points[ia], b = Points[ib];
            Owner.TryGetValue(ia, out ScreenBox ownA);
            Owner.TryGetValue(ib, out ScreenBox ownB);
            bool hasA = Owner.ContainsKey(ia), hasB = Owner.ContainsKey(ib);
            foreach (ScreenBox box in obstacles)
            {
                if ((hasA && Same(box, ownA)) || (hasB && Same(box, ownB))) continue;
                if (Crosses(a, b, box, Data.obstacleSlack)) return false;
            }
            return true;
        }

        /// <summary>The shortest way along the free pieces from one node to the other, as points; false if there is none.</summary>
        public bool Route(string from, string to, IList<ScreenBox> obstacles, List<LodgePoint> way) => Route(from, to, e => Free(e, obstacles), way);

        /// <summary>The same with any test of a piece (the map asks its NavMap).</summary>
        public bool Route(string from, string to, Func<int, bool> free, List<LodgePoint> way)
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
                if (!free(e)) continue;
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

        /// <summary>True if a way (points) goes into an obstacle; the first piece of a way that starts at a door may go through the box of its own building.</summary>
        public bool WayCrosses(IList<LodgePoint> way, string start, IList<ScreenBox> obstacles)
        {
            int si = Index(start);
            bool has = si >= 0 && Owner.ContainsKey(si);
            ScreenBox own = has ? Owner[si] : default;
            for (int s = 1; s < way.Count; s++)
                foreach (ScreenBox box in obstacles)
                {
                    if (s == 1 && has && Same(box, own)) continue;
                    if (Crosses(way[s - 1], way[s], box, Data.obstacleSlack)) return true;
                }
            return false;
        }

        static bool Same(ScreenBox a, ScreenBox b) => Math.Abs(a.X - b.X) < 0.01f && Math.Abs(a.Y - b.Y) < 0.01f && Math.Abs(a.Width - b.Width) < 0.01f && Math.Abs(a.Height - b.Height) < 0.01f;

        /// <summary>
        /// A way over the main map: from a point to another round what free() forbids (free(a, b) = the line a-b may be walked), along the data nodes where that is shorter.
        /// The shortest of: the straight line, the lines through nodes. False if there is none.
        /// </summary>
        public static bool MapWay(MapPaths data, LodgePoint from, LodgePoint to, Func<LodgePoint, LodgePoint, bool> free, List<LodgePoint> way)
        {
            way.Clear();
            var g = new PathGraph();
            foreach (PathNode n in data.nodes) g.Add(n.id, new LodgePoint(n.x, n.y));
            foreach (PathEdge e in data.edges)
            {
                int a = g.Index(e.a), b = g.Index(e.b);
                if (a >= 0 && b >= 0 && a != b && free(g.Points[a], g.Points[b])) g.Edges.Add(new[] { a, b });
            }
            int fromIndex = g.Ids.Count; g.Add("from", from);
            int toIndex = g.Ids.Count; g.Add("to", to);
            if (free(from, to)) g.Edges.Add(new[] { fromIndex, toIndex });
            for (int i = 0; i < fromIndex; i++)
            {
                if (free(from, g.Points[i])) g.Edges.Add(new[] { fromIndex, i });
                if (free(g.Points[i], to)) g.Edges.Add(new[] { i, toIndex });
            }
            return g.Route("from", "to", e => true, way);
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

    /// <summary>
    /// The paths of the beavers on the main map (GameBalance.mapPaths). World units. The nodes are the places the beavers pass; the pieces that a wall, a house or the water blocks are not used
    /// (the NavMap of the map says), and a beaver reaches the graph from where it is by any free line. A building: its box (NavObstacle) and, for work, a point in workPoints.
    /// </summary>
    [Serializable]
    public class MapPaths
    {
        public PathNode[] nodes = MapPathDefaults.Nodes();
        public PathEdge[] edges = MapPathDefaults.Edges();
        /// <summary>The door of the Great Lodge in each of its four stages ("stage1" to "stage4"): x from the left and y up from the foot, as parts of the picture of the stage (cut to what is drawn).</summary>
        public PathSpot[] lodgeDoors = MapPathDefaults.LodgeDoors();
        /// <summary>The way starts this far (world units) in front of the door, down the screen, outside the building.</summary>
        public float lodgeFront = 0.3f;
        /// <summary>A beaver that builds a plot stands this far (world units) under the foot of its sign, in its middle.</summary>
        public float workPointGap = 0.35f;
        /// <summary>The door of the Great Lodge stays open until the beaver is this far from the threshold (world units), or doorCloseDelay passes.</summary>
        public float doorCloseDistance = 0.5f;
        public float doorCloseDelay = 0.6f;
    }

    public static class MapPathDefaults
    {
        public static PathNode[] Nodes() => new[]
        {
            new PathNode("bank1", -4.6f, -4.4f), new PathNode("bank2", -4.4f, -2.6f), new PathNode("homefront", -7.35f, -0.95f)
        };

        public static PathEdge[] Edges() => new[] { new PathEdge("bank1", "bank2"), new PathEdge("bank2", "homefront") };

        /// <summary>Measured on the open pictures (the step in front of the doorway), as parts of the cut picture.</summary>
        public static PathSpot[] LodgeDoors() => new[]
        {
            new PathSpot("stage1", 0.3655f, 0.0994f), new PathSpot("stage2", 0.5263f, 0.1443f), new PathSpot("stage3", 0.3832f, 0.1754f), new PathSpot("stage4", 0.3698f, 0.1585f)
        };
    }

    /// <summary>
    /// The door of a building (no Unity code): open while someone uses it. A beaver that comes out holds it open until it is far enough away (or the delay has passed); one that comes in
    /// opens it when it is near and it closes after the delay when the beaver is gone. Several beavers: it stays open until the last one has left or gone in (a counter of users).
    /// </summary>
    public sealed class DoorGate
    {
        int users;
        double closeAt = -1.0;
        bool open;

        public bool Open => open;
        public int Users => users;
        /// <summary>When it will close (-1 = not planned).</summary>
        public double CloseAt => closeAt;

        public void Acquire()
        {
            users++;
            open = true;
            closeAt = -1.0;
        }

        /// <summary>A user is done; with the last one the door closes after delay seconds (0 = at once).</summary>
        public void Release(double now, float delay)
        {
            if (users > 0) users--;
            if (users == 0 && open) closeAt = now + Math.Max(0f, delay);
        }

        /// <summary>Closes the door when it is time. True if the state changed.</summary>
        public bool Tick(double now)
        {
            if (!open || users > 0 || closeAt < 0.0 || now < closeAt) return false;
            open = false;
            closeAt = -1.0;
            return true;
        }

        public void Reset() { users = 0; open = false; closeAt = -1.0; }
    }

    /// <summary>When a door is held open or is opened (no Unity code).</summary>
    public static class DoorRules
    {
        /// <summary>A beaver that came out lets go of the door: it is far enough away, or the delay has passed.</summary>
        public static bool ExitDone(float distance, float closeDistance, float elapsed, float closeDelay) => distance >= closeDistance || elapsed >= closeDelay;

        /// <summary>A beaver that comes back opens the door when it is this near the threshold.</summary>
        public static bool ReturnOpens(float distance, float closeDistance) => distance <= closeDistance;
    }

    /// <summary>The walking speed of the beavers (no Unity code): one value in world units a second, and what it is on the Great Lodge screen.</summary>
    public static class WalkSpeeds
    {
        /// <summary>The map at the start zoom shows this many world units across (480 x 270 at 48 pixels per unit, divided by the zoom).</summary>
        public static float MapViewWidth(float startZoom) => 480f / 48f / Math.Max(0.1f, startZoom);

        /// <summary>Canvas units (of 1920) a second on the Great Lodge screen that cross the same part of the screen in the same time as speed world units a second cross of the map view.</summary>
        public static float LodgeCanvasSpeed(float speed, float startZoom) => speed * LodgeScreen.Width / MapViewWidth(startZoom);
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
