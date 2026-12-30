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
        public float obstacleSlack = 34f;
        /// <summary>
        /// The most a corner of a way may turn (degrees) and how many times longer than the shortest free way a way may be: the limits of the zigzag test on the Great Lodge screen. The tracks of the
        /// drawing (Tools/PathDrawings) have the first word: they have right angles with a hook at the end and roads that are not the shortest, so these are wider than the limits of the map
        /// (PathQuality.MaxTurnDegrees 100, MaxDetour 1.3).
        /// </summary>
        public float maxTurnDegrees = 130f;
        public float maxDetour = 4.5f;
        /// <summary>The corners of a walked way are rounded: the beaver cuts each corner by at most this many canvas units (PathQuality.Round); 0 = sharp corners.</summary>
        public float cornerRadius = 16f;
        /// <summary>The lowest part of the screen where no beaver may be seen but on the path.</summary>
        public float bottomMargin = 0.08f;
    }

    /// <summary>The paths of the Great Lodge as they are drawn in the background (the sandy path), as fractions of the picture.</summary>
    public static class LodgePathDefaults
    {
        public static PathNode[] Nodes() => new[]
        {
            new PathNode("p1", 0.8537f, 0.5421f), new PathNode("p10", 0.4692f, 0.6826f), new PathNode("p11", 0.1468f, 0.8028f),
            new PathNode("p12", 0.204f, 0.8028f), new PathNode("gate", 0.476f, 0.821f), new PathNode("p14", 0.3089f, 0.8213f),
            new PathNode("p15", 0.575f, 0.8659f), new PathNode("p16", 0.8055f, 0.8767f), new PathNode("p17", 0.4753f, 0.9923f),
            new PathNode("p2", 0.705f, 0.5532f), new PathNode("p3", 0.8237f, 0.5532f), new PathNode("p4", 0.1849f, 0.5578f),
            new PathNode("p5", 0.6859f, 0.5609f), new PathNode("p6", 0.124f, 0.5617f), new PathNode("p7", 0.4779f, 0.5641f),
            new PathNode("p8", 0.36f, 0.5655f), new PathNode("p9", 0.4779f, 0.624f)
        };

        public static PathEdge[] Edges() => new[]
        {
            new PathEdge("door:academy", "p6"), new PathEdge("door:burrow1", "p14"), new PathEdge("door:burrow1", "work:burrow1"),
            new PathEdge("door:burrow2", "work:burrow2"), new PathEdge("door:burrow3", "work:burrow3"), new PathEdge("door:burrow4", "work:burrow4"),
            new PathEdge("door:burrow5", "work:burrow5"), new PathEdge("door:factory", "work:factory"), new PathEdge("door:laboratory", "work:laboratory"),
            new PathEdge("door:workshop", "work:workshop"), new PathEdge("gate", "p15"), new PathEdge("gate", "p17"),
            new PathEdge("gate", "work:burrow1"), new PathEdge("gate", "work:burrow2"), new PathEdge("p1", "p3"),
            new PathEdge("p1", "work:factory"), new PathEdge("p10", "gate"), new PathEdge("p10", "p9"),
            new PathEdge("p11", "p12"), new PathEdge("p11", "work:burrow3"), new PathEdge("p12", "p14"),
            new PathEdge("p14", "work:burrow1"), new PathEdge("p15", "p16"), new PathEdge("p16", "work:burrow4"),
            new PathEdge("p17", "work:burrow5"), new PathEdge("p2", "p3"), new PathEdge("p2", "p5"),
            new PathEdge("p4", "p8"), new PathEdge("p4", "work:academy"), new PathEdge("p5", "work:laboratory"),
            new PathEdge("p6", "work:academy"), new PathEdge("p7", "p8"), new PathEdge("p7", "p9"),
            new PathEdge("p7", "work:laboratory"), new PathEdge("p8", "work:workshop")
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

        /// <summary>The work point of a bridge: on the bank at the end of it, centred on the bridge (centreY), gap away from the water edge (rightSide = the far bank).</summary>
        public static LodgePoint Bank(float edgeX, float centreY, float gap, bool rightSide) => new LodgePoint(rightSide ? edgeX + gap : edgeX - gap, centreY);

        public static bool Centred(ScreenBox box, LodgePoint p, float part) => Math.Abs(p.X - (box.X + box.Width * 0.5f)) <= box.Width * part;

        /// <summary>The point is outside the box (a few units of slack for its edge).</summary>
        public static bool Outside(ScreenBox box, LodgePoint p, float slack) => !(p.X > box.X + slack && p.X < box.XMax - slack && p.Y > box.Y + slack && p.Y < box.YMax - slack);
    }

    /// <summary>How good a way is (no Unity code): the sharpest turn between two pieces, and the shortest way round boxes for comparing the length (the zigzag checks of the tests and the scenarios).</summary>
    public static class PathQuality
    {
        /// <summary>The sharpest change of direction (degrees, 0 = straight on, 180 = back the way it came) between two neighbouring pieces; pieces shorter than 1e-3 are skipped.</summary>
        public static float MaxTurn(IList<LodgePoint> way)
        {
            float worst = 0f;
            bool has = false;
            float px = 0f, py = 0f;
            for (int i = 1; i < way.Count; i++)
            {
                float dx = way[i].X - way[i - 1].X, dy = way[i].Y - way[i - 1].Y;
                if (Math.Sqrt(dx * (double)dx + dy * (double)dy) < 1e-3) continue;
                if (has)
                {
                    double dot = px * (double)dx + py * (double)dy, cross = px * (double)dy - py * (double)dx;
                    worst = Math.Max(worst, (float)(Math.Abs(Math.Atan2(cross, dot)) * 180.0 / Math.PI));
                }
                px = dx; py = dy; has = true;
            }
            return worst;
        }

        /// <summary>
        /// The way with its corners rounded: at each corner the beaver starts the curve radius units before it (at most half of each piece) and goes to the same distance after it along a
        /// curve that touches the two pieces (a quadratic one, steps points). It leaves the way by less than radius and never at the two ends.
        /// </summary>
        public static List<LodgePoint> Round(IList<LodgePoint> way, float radius, int steps = 5)
        {
            var result = new List<LodgePoint>();
            if (way.Count < 3 || radius <= 0.01f) { result.AddRange(way); return result; }
            result.Add(way[0]);
            for (int i = 1; i < way.Count - 1; i++)
            {
                LodgePoint a = way[i - 1], p = way[i], b = way[i + 1];
                float l1 = PathGraph.Distance(a, p), l2 = PathGraph.Distance(p, b);
                if (l1 < 0.01f || l2 < 0.01f) { result.Add(p); continue; }
                float d = Math.Min(radius, Math.Min(l1, l2) * 0.5f);
                var s = new LodgePoint(p.X + (a.X - p.X) / l1 * d, p.Y + (a.Y - p.Y) / l1 * d);
                var e = new LodgePoint(p.X + (b.X - p.X) / l2 * d, p.Y + (b.Y - p.Y) / l2 * d);
                if (Math.Abs((s.X - p.X) * (e.Y - p.Y) - (s.Y - p.Y) * (e.X - p.X)) < 0.001f) { result.Add(p); continue; } // straight on
                for (int k = 0; k <= steps; k++)
                {
                    float t = k / (float)steps, u = 1f - t;
                    result.Add(new LodgePoint(u * u * s.X + 2f * u * t * p.X + t * t * e.X, u * u * s.Y + 2f * u * t * p.Y + t * t * e.Y));
                }
            }
            result.Add(way[way.Count - 1]);
            return result;
        }

        public static float Length(IList<LodgePoint> way)
        {
            float length = 0f;
            for (int i = 1; i < way.Count; i++) length += PathGraph.Distance(way[i - 1], way[i]);
            return length;
        }

        /// <summary>No piece of a way turns by more than this (degrees) from the one before: more is a zigzag, a way that doubles back.</summary>
        public const float MaxTurnDegrees = 100f;
        /// <summary>A way is at most this many times as long as the shortest way round the obstacles.</summary>
        public const float MaxDetour = 1.3f;
        /// <summary>The part of a way off the graph at each end (the point in front of the door to the first node, the last node to the goal) is at most this long: 40 map pixels, in world units.</summary>
        public const float MaxOffGraph = 0.4f;
        /// <summary>A walk leaves the graph only within this distance of a node (world units) at each end; farther means the next-best way.</summary>
        public const float SnapRadius = 0.6f;
        /// <summary>At the door of the Great Lodge the way may start this far from a node (the beaver stands in front of the building, between the roads).</summary>
        public const float DoorSnapRadius = 2f;

        /// <summary>
        /// The zigzag test of one way of the graph (null = fine, else the reason): the turn at every corner is at most MaxTurnDegrees and the way is at most MaxDetour times the shortest free way
        /// (not looked at if that shortest way would go into the lowest part of the screen, below floorY, where nothing may walk off the paths).
        /// </summary>
        public static string Zigzag(IList<LodgePoint> way, IList<ScreenBox> boxes, float slack, float floorY, bool startsAtDoor = false, float maxTurn = MaxTurnDegrees, float maxDetour = MaxDetour)
        {
            if (way.Count < 2) return null;
            float turn = MaxTurn(way);
            if (turn > maxTurn) return "turns by " + turn.ToString("0") + " degrees";
            // A way that starts at a door: the first piece goes out of the building (through its own box, by design); the length is looked at from the end of it.
            int from = startsAtDoor && way.Count > 2 ? 1 : 0;
            var best = new List<LodgePoint>();
            if (!Shortest(way[from], way[way.Count - 1], boxes, slack, 2f, out float shortest, best) || shortest < 1f) return null;
            for (int i = 1; i < best.Count - 1; i++) if (best[i].Y < floorY) return null;
            float length = 0f;
            for (int i = from + 1; i < way.Count; i++) length += PathGraph.Distance(way[i - 1], way[i]);
            return length > shortest * maxDetour + 0.01f ? "is " + (length / shortest).ToString("0.00") + " times the shortest way" : null;
        }

        /// <summary>
        /// The shortest way from a to b that keeps out of the boxes (slack units of their inside allowed), by the corners of the boxes (pushed corner units outwards): the best a beaver could do.
        /// False if there is none.
        /// </summary>
        public static bool Shortest(LodgePoint a, LodgePoint b, IList<ScreenBox> boxes, float slack, float corner, out float length) => Shortest(a, b, boxes, slack, corner, out length, null);

        /// <summary>The same, also the corners of the way (when way is not null).</summary>
        public static bool Shortest(LodgePoint a, LodgePoint b, IList<ScreenBox> boxes, float slack, float corner, out float length, List<LodgePoint> way)
        {
            var pts = new List<LodgePoint> { a, b };
            foreach (ScreenBox box in boxes)
            {
                pts.Add(new LodgePoint(box.X - corner, box.Y - corner)); pts.Add(new LodgePoint(box.XMax + corner, box.Y - corner));
                pts.Add(new LodgePoint(box.X - corner, box.YMax + corner)); pts.Add(new LodgePoint(box.XMax + corner, box.YMax + corner));
            }
            int n = pts.Count;
            var dist = new float[n];
            var done = new bool[n];
            var prev = new int[n];
            for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            dist[0] = 0f;
            for (int step = 0; step < n; step++)
            {
                int u = -1;
                for (int i = 0; i < n; i++) if (!done[i] && dist[i] < float.MaxValue && (u < 0 || dist[i] < dist[u])) u = i;
                if (u < 0 || u == 1) break;
                done[u] = true;
                for (int v = 0; v < n; v++)
                {
                    if (done[v]) continue;
                    bool blocked = false;
                    foreach (ScreenBox box in boxes) if (PathGraph.Crosses(pts[u], pts[v], box, slack)) { blocked = true; break; }
                    if (blocked) continue;
                    float d = dist[u] + PathGraph.Distance(pts[u], pts[v]);
                    if (d < dist[v]) { dist[v] = d; prev[v] = u; }
                }
            }
            length = dist[1];
            if (way != null && dist[1] < float.MaxValue)
            {
                way.Clear();
                for (int at = 1; at >= 0; at = prev[at]) way.Add(pts[at]);
                way.Reverse();
            }
            return dist[1] < float.MaxValue;
        }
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

        /// <summary>
        /// The pieces that an obstacle blocks (exactly what Free() says, so what the Paths button draws pale and no beaver ever walks), as "blocked a - b", and the nodes of the data and the work points
        /// that no piece reaches ("orphan x"). The graph must have none of them. (The doors of the chambers are not walked from: no piece is needed there.)
        /// </summary>
        public List<string> BlockedOrOrphan(IList<ScreenBox> obstacles)
        {
            var list = new List<string>();
            var used = new bool[Ids.Count];
            for (int e = 0; e < Edges.Count; e++)
            {
                used[Edges[e][0]] = used[Edges[e][1]] = true;
                if (!Free(e, obstacles)) list.Add("blocked " + Ids[Edges[e][0]] + " - " + Ids[Edges[e][1]]);
            }
            for (int i = 0; i < Ids.Count; i++) if (!used[i] && !Ids[i].StartsWith("door:")) list.Add("orphan " + Ids[i]);
            return list;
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
        public static bool MapWay(MapPaths data, LodgePoint from, LodgePoint to, Func<LodgePoint, LodgePoint, bool> free, List<LodgePoint> way) =>
            MapWay(data, from, to, free, way, PathQuality.SnapRadius, PathQuality.SnapRadius);

        /// <summary>
        /// First only the nodes near the two ends (fromRadius, toRadius: the way keeps to the graph); only when that finds nothing, any node that can be seen, then the straight line.
        /// The end at the door of the Great Lodge has a wider radius (it stands in front of the building, between the roads).
        /// </summary>
        public static bool MapWay(MapPaths data, LodgePoint from, LodgePoint to, Func<LodgePoint, LodgePoint, bool> free, List<LodgePoint> way, float fromRadius, float toRadius)
        {
            if (MapWay(data, from, to, free, way, fromRadius, toRadius, false)) return true;
            return MapWay(data, from, to, free, way, float.MaxValue, float.MaxValue, true);
        }

        static bool MapWay(MapPaths data, LodgePoint from, LodgePoint to, Func<LodgePoint, LodgePoint, bool> free, List<LodgePoint> way, float fromRadius, float toRadius, bool chord)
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
            if (chord && free(from, to)) g.Edges.Add(new[] { fromIndex, toIndex });
            for (int i = 0; i < fromIndex; i++)
            {
                if (Distance(from, g.Points[i]) <= fromRadius && free(from, g.Points[i])) g.Edges.Add(new[] { fromIndex, i });
                if (Distance(g.Points[i], to) <= toRadius && free(g.Points[i], to)) g.Edges.Add(new[] { i, toIndex });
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
        /// <summary>A beaver that builds a bridge stands on the village bank this far (world units) from the water edge, centred on the bridge.</summary>
        public float bridgeWorkGap = 0.6f;
        /// <summary>The door of the Great Lodge stays open until the beaver is this far from the threshold (world units), or doorCloseDelay passes.</summary>
        public float doorCloseDistance = 0.5f;
        public float doorCloseDelay = 0.6f;
    }

    public static class MapPathDefaults
    {
        /// <summary>
        /// The roads of the map (world units): the village bank (l1, l2, b2l, b1l, l5 close to the water), the west road under the signs of the sources (w1..w3, l0), the decks of the
        /// bridges (b1l-b1r, b2l-b2r) and the roads of the far bank between and under the rows of plots (r1..r4, s0..s3). A beaver goes to the road from where it stands by any free line;
        /// a piece of the data that a building, a sign, the water or an unbuilt bridge blocks is not used (the NavMap says).
        /// </summary>
        public static PathNode[] Nodes() => new[]
        {
            new PathNode("w0", -7.4f, -6.1f), new PathNode("w4", -8.1f, -6.1f), new PathNode("w5", -5.9f, -6.3f), new PathNode("w1", -11f, -6.4f), new PathNode("w2", -15f, -6.4f), new PathNode("w3", -19f, -6.4f),
            new PathNode("sw1", -15f, -4.15f), new PathNode("cp", -5.7f, -10f), new PathNode("sw2", -5.3f, -13.4f), new PathNode("sw3", -11f, 1.85f), new PathNode("m1", -8.2f, -1.5f), new PathNode("tw", -16.11f, -2.38f),
            new PathNode("c1", -12.2f, -4.6f), new PathNode("c2", -12.4f, -2.2f), new PathNode("c3", -15f, -2.3f), // the way to the forest: right of the nursery, then behind it
            new PathNode("l0", -4.6f, -6.35f), new PathNode("l1", -3.72f, -5.95f), new PathNode("l5", -3.72f, -4.95f), new PathNode("l2", -4.25f, -3.7f), new PathNode("l3", -4.1f, -2f),
            new PathNode("b2l", -3.33f, -1.46f), new PathNode("b1l", -3.3f, 0.94f), new PathNode("b2r", 2.31f, -1.46f), new PathNode("b1r", 2.22f, 0.94f),
            new PathNode("r1", 3.6f, -0.1f), new PathNode("r2", 5f, -0.1f), new PathNode("r3", 9f, -0.1f), new PathNode("r4", 13f, -0.1f),
            new PathNode("n1", 5f, 1.85f), new PathNode("n2", 9f, 1.85f), new PathNode("n3", 13f, 1.85f),
            new PathNode("s0", 3.6f, -4.15f), new PathNode("s1", 5f, -4.15f), new PathNode("s2", 9f, -4.15f), new PathNode("s3", 13f, -4.15f)
        };

        public static PathEdge[] Edges() => new[]
        {
            new PathEdge("w0", "w5"), new PathEdge("w5", "l0"), new PathEdge("w0", "w4"), new PathEdge("w4", "w1"), new PathEdge("w1", "w2"), new PathEdge("w2", "w3"),
            new PathEdge("w2", "sw1"), new PathEdge("w5", "cp"), new PathEdge("cp", "sw2"), new PathEdge("w4", "m1"), new PathEdge("m1", "sw3"),
            new PathEdge("w1", "c1"), new PathEdge("c1", "c2"), new PathEdge("c2", "c3"), new PathEdge("c3", "tw"),
            new PathEdge("l0", "l1"), new PathEdge("l1", "l5"), new PathEdge("l5", "l2"), new PathEdge("l2", "l3"), new PathEdge("l3", "b2l"), new PathEdge("b2l", "b1l"),
            new PathEdge("b2l", "b2r"), new PathEdge("b1l", "b1r"), new PathEdge("b2r", "r1"), new PathEdge("b1r", "r1"), new PathEdge("b2r", "s0"),
            new PathEdge("r1", "r2"), new PathEdge("r2", "r3"), new PathEdge("r3", "r4"), new PathEdge("r2", "n1"), new PathEdge("r3", "n2"), new PathEdge("r4", "n3"),
            new PathEdge("r1", "s0"), new PathEdge("s0", "s1"), new PathEdge("s1", "s2"), new PathEdge("s2", "s3")
        };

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
        /// <summary>The burrow whose door every builder of the Great Lodge screen comes out of.</summary>
        public const string DoorBurrow = "burrow1";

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
            // The way the builder really walks: out of the door of burrow 1 (every builder uses it), from the gate when the burrow itself is built.
            string start = graph.Has("door:" + DoorBurrow) && place.id != DoorBurrow ? "door:" + DoorBurrow : paths.gate;
            if (!graph.Route(start, "work:" + place.id, obstacles, way)) return 0f;
            return Math.Min(maxSeconds, LodgeScreen.PathLength(PathQuality.Round(way, paths.cornerRadius)) / Math.Max(50f, speed));
        }
    }
}
