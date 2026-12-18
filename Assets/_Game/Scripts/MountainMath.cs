using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>One copy of the flint mountains: the foot (the middle of the bottom of the picture, world units, y up), the size (1 = mountainWidth wide), mirroring.</summary>
    public struct MountainPlace
    {
        public float X, Y, Scale;
        public bool Flip, Flint;
    }

    /// <summary>
    /// The flint mountains of the map (no Unity code; world units, y up). A copy is a picture standing on its foot; what a beaver cannot walk through is its lower half
    /// (the box over the whole width and half of the height), so a beaver can go behind the mountains but not through their base.
    /// </summary>
    public static class MountainMath
    {
        /// <summary>The visible part of flint_mountains.png: width / height (1521 x 837 pixels).</summary>
        public const float Aspect = 1521f / 837f;

        /// <summary>The part of the height of the picture that is the ground of the mountain (the obstacle).</summary>
        public const float GroundPart = 0.5f;

        /// <summary>Two pictures may cover at most this part of the smaller one.</summary>
        public const float MaxPictureOverlap = 0.75f;

        /// <summary>Two grounds (lower halves) may cover at most this part of the smaller one (the pictures stand in rows, the front ones in front of the back ones).</summary>
        public const float MaxGroundOverlap = 0.9f;

        /// <summary>Every cell of the dev grid that the area touches is covered by solid pixels at least by this part of its area inside the area.</summary>
        public const float MinCover = 0.95f;

        /// <summary>At most this part of the solid pixels of the flint copy may be hidden by copies in front of it (the vein and the work point must be free).</summary>
        public const float MaxFlintHidden = 0.25f;

        public static float Width(MountainPlace p, float baseWidth) => baseWidth * p.Scale;

        public static float Height(MountainPlace p, float baseWidth) => Width(p, baseWidth) / Aspect;

        /// <summary>The whole picture: left, bottom, right, top.</summary>
        public static float[] Picture(MountainPlace p, float baseWidth)
        {
            float w = Width(p, baseWidth), h = Height(p, baseWidth);
            return new[] { p.X - w * 0.5f, p.Y, p.X + w * 0.5f, p.Y + h };
        }

        /// <summary>The ground: the lower half of the picture, left, bottom, right, top.</summary>
        public static float[] Ground(MountainPlace p, float baseWidth)
        {
            float w = Width(p, baseWidth), h = Height(p, baseWidth);
            return new[] { p.X - w * 0.5f, p.Y, p.X + w * 0.5f, p.Y + h * GroundPart };
        }

        /// <summary>
        /// The work point of the flint (world): at fraction fx of the width from the left of the picture (so it follows the mirroring) and fy of the height, and gap in front of the foot
        /// (down the screen). In front of the ground, not inside it.
        /// </summary>
        public static MapXY WorkPoint(MountainPlace p, float baseWidth, float fx, float fy, float gap)
        {
            float[] picture = Picture(p, baseWidth);
            float across = p.Flip ? 1f - fx : fx;
            return new MapXY(picture[0] + (picture[2] - picture[0]) * across, picture[1] + (picture[3] - picture[1]) * fy - gap);
        }

        /// <summary>The part of the smaller picture that the other one covers (0 to 1).</summary>
        public static float OverlapPart(float[] a, float[] b)
        {
            float smaller = Math.Min(MapGeometry.Area(a), MapGeometry.Area(b));
            return smaller <= 0f ? 0f : MapGeometry.Shared(a, b) / smaller;
        }

        /// <summary>The solid pixels of the picture, coarse (one cell = step pixels): what a mountain really covers, not its whole rectangle. Row 0 is the top.</summary>
        public sealed class Silhouette
        {
            public readonly int Width, Height;
            public readonly bool[] Solid;
            public readonly float SolidPart;

            public Silhouette(int width, int height, bool[] solid)
            {
                Width = width; Height = height; Solid = solid;
                int n = 0;
                foreach (bool s in solid) if (s) n++;
                SolidPart = solid.Length == 0 ? 0f : (float)n / solid.Length;
            }

            /// <summary>From the transparency of the picture (bottom row first, like SmoothSprites.Alpha): a pixel is solid above 127.</summary>
            public static Silhouette FromAlpha(byte[] alpha, int width, int height, int step)
            {
                // One sample in the middle of every step x step square (the first row is the top).
                int w = (width - step / 2 + step - 1) / step, h = (height - step / 2 + step - 1) / step;
                var solid = new bool[w * h];
                for (int r = 0; r < h; r++)
                    for (int c = 0; c < w; c++)
                        solid[r * w + c] = alpha[(height - 1 - (r * step + step / 2)) * width + c * step + step / 2] > 127;
                return new Silhouette(w, h, solid);
            }

            public bool At(float across, float fromTop)
            {
                int c = Math.Max(0, Math.Min(Width - 1, (int)(across * Width))), r = Math.Max(0, Math.Min(Height - 1, (int)(fromTop * Height)));
                return Solid[r * Width + c];
            }
        }

        /// <summary>
        /// The part of the smaller copy that the other one covers (0 to 1): of the solid pixels when the silhouette is known (mirroring counted), else of the whole rectangle.
        /// </summary>
        public static float PictureOverlap(MountainPlace a, MountainPlace b, float baseWidth, Silhouette silhouette)
        {
            float[] ra = Picture(a, baseWidth), rb = Picture(b, baseWidth);
            if (silhouette == null) return OverlapPart(ra, rb);
            float x0 = Math.Max(ra[0], rb[0]), x1 = Math.Min(ra[2], rb[2]), y0 = Math.Max(ra[1], rb[1]), y1 = Math.Min(ra[3], rb[3]);
            if (x1 <= x0 || y1 <= y0) return 0f;
            const float step = 0.04f;
            int shared = 0;
            for (float y = y0 + step * 0.5f; y < y1; y += step)
                for (float x = x0 + step * 0.5f; x < x1; x += step)
                    if (silhouette.At(Across(a, ra, x), (ra[3] - y) / (ra[3] - ra[1])) && silhouette.At(Across(b, rb, x), (rb[3] - y) / (rb[3] - rb[1]))) shared++;
            float smaller = Math.Min(MapGeometry.Area(ra), MapGeometry.Area(rb)) * silhouette.SolidPart;
            return smaller <= 0f ? 0f : shared * step * step / smaller;
        }

        static float Across(MountainPlace p, float[] r, float x)
        {
            float u = (x - r[0]) / (r[2] - r[0]);
            return p.Flip ? 1f - u : u;
        }

        /// <summary>
        /// What is wrong with the copies, in words (empty = nothing): every ground in the area, every picture in the world, the grounds apart, the pictures not covering each other
        /// too much, nothing in front of the flint copy covering it, exactly one flint copy, not mirrored and the biggest.
        /// </summary>
        public static List<string> Problems(IList<MountainPlace> places, IList<MapXY> area, float worldLeft, float worldBottom, float worldTop, float baseWidth, Silhouette silhouette = null, float spill = 0f, float leftSpill = 0f, float bottomSpill = 0f)
        {
            var problems = new List<string>();
            int flint = -1, flints = 0;
            for (int i = 0; i < places.Count; i++)
            {
                float[] g = Ground(places[i], baseWidth), pic = Picture(places[i], baseWidth);
                // The ground may reach beyond the left edge and the bottom of the world (the camera never shows it) and stick out of the area to the right by spill (at most half of its width).
                float left = Math.Max(g[0], worldLeft), bottom = Math.Max(g[1], worldBottom), right = g[2] - Math.Min(spill, (g[2] - g[0]) * 0.5f);
                if (right <= left) right = left + 0.01f;
                if (g[0] < worldLeft - leftSpill - 1e-3f || g[1] < worldBottom - bottomSpill - 1e-3f || !MapGeometry.RectInConvex(area, left, bottom, right, g[3])) problems.Add("mountain " + (i + 1) + ": the ground is not inside the area");
                if (pic[0] < worldLeft - leftSpill - 1e-3f || pic[1] < worldBottom - bottomSpill - 1e-3f || pic[3] > worldTop + 1e-3f) problems.Add("mountain " + (i + 1) + ": the picture leaves the world");
                if (places[i].Flint) { flints++; flint = i; }
                for (int j = i + 1; j < places.Count; j++)
                {
                    if (OverlapPart(g, Ground(places[j], baseWidth)) > MaxGroundOverlap + 1e-4f) problems.Add("mountains " + (i + 1) + " and " + (j + 1) + ": the grounds overlap");
                    if (PictureOverlap(places[i], places[j], baseWidth, silhouette) > MaxPictureOverlap + 1e-4f) problems.Add("mountains " + (i + 1) + " and " + (j + 1) + ": the pictures cover each other too much");
                }
            }
            if (flints != 1) problems.Add("there must be exactly one flint copy, there are " + flints);
            if (flint >= 0)
            {
                MountainPlace f = places[flint];
                if (f.Flip) problems.Add("the flint copy is mirrored (its vein must be on the right)");
                float[] fp = Picture(f, baseWidth);
                for (int i = 0; i < places.Count; i++)
                {
                    if (i == flint) continue;
                    if (places[i].Scale >= f.Scale) problems.Add("mountain " + (i + 1) + " is not smaller than the flint copy");
                    // A copy in front of the flint one (lower on the screen) must not cover it (with the silhouette: FlintProblems says what may be covered).
                    if (silhouette == null && places[i].Y < f.Y && MapGeometry.Shared(Picture(places[i], baseWidth), fp) > 0f) problems.Add("mountain " + (i + 1) + " covers the flint copy");
                }
            }
            return problems;
        }

        /// <summary>
        /// The flint copy and the copies in front of it (lower on the screen): none may cover, with solid pixels, the vein (a box of the picture) or the place where a beaver stands at the work point,
        /// and together they hide at most MaxFlintHidden of the solid pixels of the flint copy. Empty = all right.
        /// </summary>
        public static List<string> FlintProblems(IList<MountainPlace> places, float baseWidth, Silhouette silhouette, float workX, float workY, float workGap)
        {
            var problems = new List<string>();
            int flint = -1;
            for (int i = 0; i < places.Count; i++) if (places[i].Flint) flint = i;
            if (flint < 0 || silhouette == null) return problems;
            MountainPlace f = places[flint];
            float[] fr = Picture(f, baseWidth);
            float w = fr[2] - fr[0], h = fr[3] - fr[1];
            MapXY work = WorkPoint(f, baseWidth, workX, workY, workGap);
            var boxes = new[] { new[] { fr[0] + 0.42f * w, fr[3] - 0.92f * h, fr[0] + 0.82f * w, fr[3] - 0.45f * h }, new[] { work.X - 0.1f, work.Y - 0.04f, work.X + 0.1f, work.Y + 0.08f } };
            string[] names = { "the vein", "the work point" };
            const float step = 0.04f;
            int solid = 0, hidden = 0;
            for (float y = fr[1] + step * 0.5f; y < fr[3]; y += step)
                for (float x = fr[0] + step * 0.5f; x < fr[2]; x += step)
                {
                    bool isSolid = silhouette.At(Across(f, fr, x), (fr[3] - y) / h), covered = false;
                    if (isSolid) solid++;
                    for (int i = 0; i < places.Count; i++)
                    {
                        if (i == flint || places[i].Y >= f.Y || !SolidAt(places[i], baseWidth, silhouette, x, y)) continue;
                        covered = true;
                        break;
                    }
                    if (isSolid && covered) hidden++;
                }
            for (int b = 0; b < boxes.Length; b++)
                for (int i = 0; i < places.Count; i++)
                {
                    if (i == flint || places[i].Y >= f.Y) continue;
                    bool hit = false;
                    for (float y = boxes[b][1] + 0.01f; y < boxes[b][3] && !hit; y += 0.03f)
                        for (float x = boxes[b][0] + 0.01f; x < boxes[b][2] && !hit; x += 0.03f) hit = SolidAt(places[i], baseWidth, silhouette, x, y);
                    if (hit) problems.Add("mountain " + (i + 1) + " covers " + names[b] + " of the flint copy");
                }
            if (solid > 0 && hidden > MaxFlintHidden * solid) problems.Add("copies in front hide " + (100 * hidden / solid) + "% of the flint copy");
            return problems;
        }

        static bool SolidAt(MountainPlace p, float baseWidth, Silhouette silhouette, float x, float y)
        {
            float[] r = Picture(p, baseWidth);
            if (x < r[0] || x > r[2] || y < r[1] || y > r[3]) return false;
            return silhouette.At(Across(p, r, x), (r[3] - y) / (r[3] - r[1]));
        }

        /// <summary>
        /// The obstacles of the NavMap for all the grounds: the union of the lower halves as a few rectangles (the world edge cuts what lies beyond it). The same area as the grounds, no gap closed.
        /// </summary>
        public static List<float[]> MergeGrounds(IList<MountainPlace> places, float baseWidth, float worldLeft, float worldBottom)
        {
            var grounds = new List<float[]>();
            foreach (MountainPlace p in places)
            {
                float[] g = Ground(p, baseWidth);
                g[0] = Math.Max(g[0], worldLeft);
                g[1] = Math.Max(g[1], worldBottom);
                if (g[2] > g[0] && g[3] > g[1]) grounds.Add(g);
            }
            var ys = new SortedSet<float>();
            foreach (float[] g in grounds) { ys.Add(g[1]); ys.Add(g[3]); }
            var edges = new List<float>(ys);
            var rects = new List<float[]>();
            var open = new List<float[]>(); // the rectangles that grow upwards: left, bottom, right, top
            for (int k = 0; k + 1 < edges.Count; k++)
            {
                float low = edges[k], high = edges[k + 1];
                var spans = new List<float[]>();
                foreach (float[] g in grounds) if (g[1] <= low + 1e-6f && g[3] >= high - 1e-6f) spans.Add(new[] { g[0], g[2] });
                spans.Sort((a, b) => a[0].CompareTo(b[0]));
                var joined = new List<float[]>();
                foreach (float[] s in spans)
                {
                    if (joined.Count > 0 && s[0] <= joined[joined.Count - 1][1] + 1e-6f) joined[joined.Count - 1][1] = Math.Max(joined[joined.Count - 1][1], s[1]);
                    else joined.Add(new[] { s[0], s[1] });
                }
                var next = new List<float[]>();
                foreach (float[] s in joined)
                {
                    float[] same = open.Find(o => Math.Abs(o[0] - s[0]) < 1e-5f && Math.Abs(o[2] - s[1]) < 1e-5f && Math.Abs(o[3] - low) < 1e-5f);
                    if (same != null) { same[3] = high; open.Remove(same); next.Add(same); }
                    else next.Add(new[] { s[0], low, s[1], high });
                }
                rects.AddRange(open);
                open = next;
            }
            rects.AddRange(open);
            return rects;
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>The cells of the dev grid that the area touches and the solid pixels of the copies cover by less than minCover of the part inside the area (all of the cells, none = every cell is full).</summary>
        public static List<string> ThinCells(IList<MountainPlace> places, IList<MapXY> area, float baseWidth, float cell, float worldLeft, float worldTop, Silhouette silhouette, float minCover)
        {
            var names = new HashSet<string>();
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (MapXY p in area) { minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X); minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y); }
            for (float y = minY + 0.025f; y < maxY; y += 0.05f)
                for (float x = minX + 0.025f; x < maxX; x += 0.05f)
                    if (MapGeometry.InConvex(area, x, y)) names.Add(CellOf(x, y, cell, worldLeft, worldTop));
            var thin = new List<string>();
            foreach (string name in names) if (CoverPart(places, area, baseWidth, name, cell, worldLeft, worldTop, silhouette) < minCover) thin.Add(name);
            thin.Sort(StringComparer.Ordinal);
            return thin;
        }

        /// <summary>The world rectangle of a cell of the dev grid: column A.. from the left, row 1.. from the top (cells of cell units, the world starting at left and top).</summary>
        public static float[] Cell(string name, float cell, float worldLeft, float worldTop)
        {
            int column = 0, i = 0;
            while (i < name.Length && char.IsLetter(name[i])) column = column * 26 + (char.ToUpperInvariant(name[i++]) - 'A' + 1);
            column--;
            int row = int.Parse(name.Substring(i)) - 1;
            // The lines of the grid lie at whole multiples of the cell; the first column and row are cut by the edge of the world.
            float firstLine = (float)Math.Floor(worldLeft / cell + 1e-4) * cell, topLine = (float)Math.Ceiling(worldTop / cell - 1e-4) * cell;
            float left = Math.Max(firstLine + column * cell, worldLeft), right = firstLine + (column + 1) * cell;
            float top = Math.Min(topLine - row * cell, worldTop), bottom = topLine - (row + 1) * cell;
            return new[] { left, bottom, right, top };
        }

        /// <summary>
        /// The cells of the dev grid that the area touches and no copy covers: with the silhouette the solid pixels count, without it the whole rectangle of the picture. Empty = every cell has a mountain.
        /// </summary>
        public static List<string> EmptyCells(IList<MountainPlace> places, IList<MapXY> area, float baseWidth, float cell, float worldLeft, float worldTop, Silhouette silhouette)
        {
            var inArea = new HashSet<string>();
            var covered = new HashSet<string>();
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (MapXY p in area) { minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X); minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y); }
            for (float y = minY + 0.025f; y < maxY; y += 0.05f)
                for (float x = minX + 0.025f; x < maxX; x += 0.05f)
                {
                    if (!MapGeometry.InConvex(area, x, y)) continue;
                    string name = CellOf(x, y, cell, worldLeft, worldTop);
                    inArea.Add(name);
                    foreach (MountainPlace m in places)
                    {
                        float[] r = Picture(m, baseWidth);
                        if (x < r[0] || x > r[2] || y < r[1] || y > r[3]) continue;
                        if (silhouette != null && !silhouette.At(Across(m, r, x), (r[3] - y) / (r[3] - r[1]))) continue;
                        covered.Add(name);
                        break;
                    }
                }
            var empty = new List<string>();
            foreach (string name in inArea) if (!covered.Contains(name)) empty.Add(name);
            empty.Sort(StringComparer.Ordinal);
            return empty;
        }

        /// <summary>The part (0 to 1) of the cell, inside the area, that the copies cover (the solid pixels count when the silhouette is known). 0 when the area does not touch the cell.</summary>
        public static float CoverPart(IList<MountainPlace> places, IList<MapXY> area, float baseWidth, string cellName, float cell, float worldLeft, float worldTop, Silhouette silhouette)
        {
            float[] c = Cell(cellName, cell, worldLeft, worldTop);
            int total = 0, covered = 0;
            for (float y = c[1] + 0.025f; y < c[3]; y += 0.05f)
                for (float x = c[0] + 0.025f; x < c[2]; x += 0.05f)
                {
                    if (!MapGeometry.InConvex(area, x, y)) continue;
                    total++;
                    foreach (MountainPlace m in places)
                    {
                        float[] r = Picture(m, baseWidth);
                        if (x < r[0] || x > r[2] || y < r[1] || y > r[3]) continue;
                        if (silhouette != null && !silhouette.At(Across(m, r, x), (r[3] - y) / (r[3] - r[1]))) continue;
                        covered++;
                        break;
                    }
                }
            return total == 0 ? 0f : (float)covered / total;
        }

        /// <summary>The name of the cell of the dev grid (A1, B9 ...) that contains the point.</summary>
        public static string CellOf(float x, float y, float cell, float worldLeft, float worldTop)
        {
            float firstLine = (float)Math.Floor(worldLeft / cell + 1e-4) * cell, topLine = (float)Math.Ceiling(worldTop / cell - 1e-4) * cell;
            int column = Math.Max(0, (int)Math.Floor((x - firstLine) / cell)), row = Math.Max(0, (int)Math.Floor((topLine - y) / cell));
            return DevGridMath.Cell(column, row);
        }
#endif
    }

    /// <summary>What the forest has to keep clear of (no Unity code; world units): the pieces of the paths of the map and the room in front of the signs.</summary>
    public static class LandscapePlan
    {
        /// <summary>Every piece of the map graph between two nodes of the data (the pieces with a door or a work point as an end are not on the map graph).</summary>
        public static List<AvoidSegment> Roads(MapPaths data, float clearance)
        {
            var roads = new List<AvoidSegment>();
            if (data == null || data.nodes == null || data.edges == null) return roads;
            var at = new Dictionary<string, PathNode>();
            foreach (PathNode n in data.nodes) at[n.id] = n;
            foreach (PathEdge e in data.edges)
            {
                if (e == null || !at.TryGetValue(e.a ?? "", out PathNode a) || !at.TryGetValue(e.b ?? "", out PathNode b)) continue;
                roads.Add(new AvoidSegment(a.x, a.y, b.x, b.y, clearance));
            }
            foreach (PathNode n in data.nodes) roads.Add(new AvoidSegment(n.x, n.y, n.x, n.y, clearance)); // a node without a piece too
            return roads;
        }

        /// <summary>The room in front of a sign: half the width to each side, depth down from its foot, height up from it.</summary>
        public static AvoidBox SignRoom(float footX, float footY, float halfWidth, float depth, float height) =>
            new AvoidBox(footX - halfWidth, footY - depth, footX + halfWidth, footY + height);
    }
}
