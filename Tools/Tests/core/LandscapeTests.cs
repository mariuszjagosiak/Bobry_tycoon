using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BeaverTown;

/// <summary>The landscape of Willow Bend: the flint mountains, the bigger forest and the zoom that shows the whole world (geometry, data, picture).</summary>
static class LandscapeTests
{
    public static int checks, failed;

    static void Check(bool ok, string what)
    {
        checks++;
        if (ok) return;
        failed++;
        Console.WriteLine("FAIL: " + what);
    }

    static bool Near(float a, float b, float eps = 0.001f) => Math.Abs(a - b) <= eps;

    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    static string cfg;

    static float Num(string name)
    {
        Match m = Regex.Match(cfg, @"^  " + name + @": (-?[\d.]+)\s*$", RegexOptions.Multiline);
        if (!m.Success) throw new Exception("WorldConfig.asset has no " + name);
        return F(m.Groups[1].Value);
    }

    static List<MapXY> Polygon(string name)
    {
        int from = cfg.IndexOf("\n  " + name + ":") + 1;
        var corners = new List<MapXY>();
        foreach (string line in cfg.Substring(from).Split('\n').Skip(1))
        {
            Match m = Regex.Match(line, @"^  - \{x: (-?[\d.]+), y: (-?[\d.]+)\}");
            if (!m.Success) break;
            corners.Add(new MapXY(F(m.Groups[1].Value), F(m.Groups[2].Value)));
        }
        return corners;
    }

    static List<MountainPlace> Mountains()
    {
        int from = cfg.IndexOf("\n  mountains:") + 1;
        var list = new List<MountainPlace>();
        foreach (Match m in Regex.Matches(cfg.Substring(from), @"  - foot: \{x: (-?[\d.]+), y: (-?[\d.]+)\}\s+scale: ([\d.]+)\s+flip: (\d)\s+flint: (\d)"))
            list.Add(new MountainPlace { X = F(m.Groups[1].Value), Y = F(m.Groups[2].Value), Scale = F(m.Groups[3].Value), Flip = m.Groups[4].Value == "1", Flint = m.Groups[5].Value == "1" });
        return list;
    }

    const float WorldLeft = -23.04f, WorldTop = 5.12f, WorldBottom = -15.36f, Cell = 2f;

    public static void Run(string asset, string data, string config)
    {
        cfg = File.ReadAllText(config).Replace("\r\n", "\n");
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(asset))));
        Geometry();
        Cells();
        Picture(data);
        MountainData();
        Forest();
        MountainsAndPaths();
        Zoom();
        Source(root);
    }

    static void Geometry()
    {
        var tri = new[] { new MapXY(0, 0), new MapXY(10, 0), new MapXY(0, 10) };
        Check(MapGeometry.InConvex(tri, 2, 2) && MapGeometry.InConvex(tri, 5, 5) && MapGeometry.InConvex(tri, 0, 0) && MapGeometry.InConvex(tri, 5, 0), "triangle: inside, on the edge and on the corner");
        Check(!MapGeometry.InConvex(tri, 6, 6) && !MapGeometry.InConvex(tri, -0.01f, 5) && !MapGeometry.InConvex(tri, 5, -0.01f) && !MapGeometry.InConvex(tri, 5.01f, 5), "triangle: outside");
        Check(MapGeometry.InConvex(new[] { tri[2], tri[1], tri[0] }, 2, 2) && !MapGeometry.InConvex(new[] { tri[2], tri[1], tri[0] }, 6, 6), "triangle: the corners in the other order");
        Check(MapGeometry.InTriangle(tri[0], tri[1], tri[2], 1, 1) && !MapGeometry.InTriangle(tri[0], tri[1], tri[2], 9, 9), "the triangle shortcut");
        var trap = new[] { new MapXY(0, 10), new MapXY(10, 10), new MapXY(8, 0), new MapXY(0, 2) };
        Check(MapGeometry.InConvex(trap, 5, 5) && MapGeometry.InConvex(trap, 9.5f, 9.9f) && MapGeometry.InConvex(trap, 0.1f, 2.05f), "trapezoid: inside");
        Check(!MapGeometry.InConvex(trap, 9.5f, 5) && !MapGeometry.InConvex(trap, 0.1f, 1) && !MapGeometry.InConvex(trap, 5, 10.5f) && !MapGeometry.InConvex(trap, -1, 5), "trapezoid: outside (the slanted side and the slanted bottom)");
        Check(!MapGeometry.InConvex(new MapXY[0], 0, 0) && !MapGeometry.InConvex(new[] { tri[0], tri[1] }, 1, 0), "fewer than three corners: nothing is inside");
        Check(MapGeometry.RectInConvex(tri, 1, 1, 4, 4) && !MapGeometry.RectInConvex(tri, 1, 1, 6, 6), "a rectangle in the triangle");
        Check(Near(MapGeometry.DistanceToSegment(5, 3, 0, 0, 10, 0), 3) && Near(MapGeometry.DistanceToSegment(-3, 4, 0, 0, 10, 0), 5) && Near(MapGeometry.DistanceToSegment(3, 4, 0, 0, 0, 0), 5), "distance to a segment, to its end, to a point");
        Check(MapGeometry.SegmentHitsRect(0, 0, 10, 10, 4, 4, 6, 6) && MapGeometry.SegmentHitsRect(5, 5, 5.5f, 5.5f, 4, 4, 6, 6) && !MapGeometry.SegmentHitsRect(0, 0, 10, 0, 4, 4, 6, 6) && !MapGeometry.SegmentHitsRect(0, 10, 3, 10, 4, 4, 6, 6), "a segment through a rectangle");
        Check(Near(MapGeometry.Shared(new float[] { 0, 0, 4, 4 }, new float[] { 2, 2, 6, 6 }), 4) && MapGeometry.Shared(new float[] { 0, 0, 2, 2 }, new float[] { 2, 0, 4, 2 }) == 0f, "the shared area of two rectangles; touching shares nothing");
        // The random numbers: the same seed, the same numbers; another seed, other numbers.
        var a = new ForestScatter.Random01(18); var b = new ForestScatter.Random01(18); var c = new ForestScatter.Random01(19);
        bool same = true, other = false;
        for (int i = 0; i < 50; i++) { float x = a.Next(); same &= x == b.Next() && x >= 0f && x < 1f; other |= x != c.Next(); }
        Check(same && other, "the generator is repeatable and the seed matters");
        // The whole-world zoom: both width and height fit; a floor holds.
        Check(Near(ZoomMath.WholeWorld(7f, 3.234f, 46.08f, 20.48f), 14f / 46.08f, 1e-4f) && Near(ZoomMath.WholeWorld(5f, 2.8125f, 46.08f, 20.48f), 10f / 46.08f, 1e-4f), "the zoom that shows the whole world: the narrower side counts");
        Check(ZoomMath.Farthest(0.35f, 7f, 3.234f, 46.08f, 20.48f) == 0.35f && Near(ZoomMath.Farthest(0.2f, 7f, 3.234f, 46.08f, 20.48f), 0.3038f, 1e-3f) && ZoomMath.WholeWorld(7f, 3f, 0f, 10f) == 0f, "the farthest zoom: not beyond the floor, the world, or a world without size");
    }

    static void Cells()
    {
        float[] a1 = MountainMath.Cell("A1", Cell, WorldLeft, WorldTop), b9 = MountainMath.Cell("B9", Cell, WorldLeft, WorldTop), e11 = MountainMath.Cell("E11", Cell, WorldLeft, WorldTop), a8 = MountainMath.Cell("A8", Cell, WorldLeft, WorldTop);
        Check(Near(a1[0], -23.04f) && Near(a1[2], -22f) && Near(a1[3], 5.12f) && Near(a1[1], 4f), "cell A1 is the cut corner of the world");
        Check(Near(b9[0], -22f) && Near(b9[2], -20f) && Near(b9[1], -12f) && Near(b9[3], -10f), "cell B9");
        Check(Near(e11[0], -16f) && Near(e11[2], -14f) && Near(e11[3], -14f) && Near(e11[1], -16f), "cell E11 (the last row is under the world, the world ends at " + WorldBottom + ")");
        Check(Near(a8[3], -8f) && Near(a8[0], -23.04f), "cell A8");
        Check(MountainMath.CellOf(-21.54f, -11.4f, Cell, WorldLeft, WorldTop) == "B9" && MountainMath.CellOf(-22.08f, -10.17f, Cell, WorldLeft, WorldTop) == "A9" && MountainMath.CellOf(-14.5f, -15f, Cell, WorldLeft, WorldTop) == "E11" && MountainMath.CellOf(-23f, 5f, Cell, WorldLeft, WorldTop) == "A1", "the cell of a point");
        // The areas of the data are the cells of the request.
        List<MapXY> forest = Polygon("forestArea"), mountains = Polygon("mountainArea");
        float[] d6 = MountainMath.Cell("D6", Cell, WorldLeft, WorldTop), e1 = MountainMath.Cell("E1", Cell, WorldLeft, WorldTop), a7 = MountainMath.Cell("A7", Cell, WorldLeft, WorldTop), a11 = MountainMath.Cell("A11", Cell, WorldLeft, WorldTop), d8 = MountainMath.Cell("D8", Cell, WorldLeft, WorldTop);
        Check(forest.Count == 4 && Near(forest[0].X, a1[0]) && Near(forest[0].Y, a1[3]) && Near(forest[1].X, e1[2]) && Near(forest[1].Y, e1[3]) && Near(forest[2].X, d6[2]) && Near(forest[2].Y, d6[1]) && Near(forest[3].X, a7[0]) && Near(forest[3].Y, a7[1]), "the forest area is the trapezoid A1 E1 D6 A7: the outer corners of those cells");
        Check(mountains.Count == 4 && Near(mountains[0].X, a8[0]) && Near(mountains[0].Y, a8[3]) && Near(mountains[1].X, d8[2]) && Near(mountains[1].Y, d8[3]) && Near(mountains[2].X, e11[2]) && Near(mountains[2].Y, WorldBottom) && Near(mountains[3].X, a11[0]) && Near(mountains[3].Y, WorldBottom), "the mountain area is the quadrilateral A8 D8 E11 A11");
        // The quadrilateral: the top edge A8-D8, the diagonal D8-E11 (C8, C9, D8, D9 and a part of E9 lie over the old diagonals).
        Check(MapGeometry.InConvex(mountains, -19f, -8.5f) && MapGeometry.InConvex(mountains, -17f, -11f) && MapGeometry.InConvex(mountains, -15f, -14.5f) && MapGeometry.InConvex(mountains, -16.5f, -8.5f) && !MapGeometry.InConvex(mountains, -15.5f, -8.5f) && !MapGeometry.InConvex(mountains, -15f, -11f) && !MapGeometry.InConvex(mountains, -19f, -7.9f) && !MapGeometry.InConvex(mountains, -14f, -15.5f), "points in and out of the quadrilateral (D8 and D9 in, the right of the diagonal and the strip over the top edge out)");
        Check(MapGeometry.RectInConvex(mountains, -22f, -10f, -19f, -8.5f) && !MapGeometry.RectInConvex(mountains, -17f, -9f, -15f, -8.5f), "a rectangle in the quadrilateral");
        Check(Num("devGridCell") == Cell && Near(Num("mapPixelsPerUnit"), 100f), "the dev grid of the data is the grid of these cells");
    }

    static MountainMath.Silhouette sil;

    static void Picture(string data)
    {
        string[] size = File.ReadAllText(Path.Combine(data, "flint_mountains.size")).Split(' ');
        int w = int.Parse(size[0]), h = int.Parse(size[1]);
        Check(Near((float)w / h, MountainMath.Aspect, 1e-3f), "the aspect of the picture (" + w + "x" + h + ") is the constant of MountainMath");
        byte[] alpha = File.ReadAllBytes(Path.Combine(data, "flint_mountains.bin")); // the bottom row first
        sil = MountainMath.Silhouette.FromAlpha(alpha, w, h, 20);
        Check(alpha.Length == w * h && alpha[0] == 0 && alpha[w - 1] == 0 && alpha[(h - 1) * w] == 0 && alpha[w * h - 1] == 0, "the picture has a transparent background (the four corners)");
        int opaque = alpha.Count(v => v == 255), partial = alpha.Count(v => v > 0 && v < 255);
        Check(opaque > w * h / 2 && partial < w * h / 10, "the picture is solid inside with a thin soft edge: " + opaque + " opaque, " + partial + " soft");
        bool touches = Enumerable.Range(0, w).Any(x => alpha[x] > 0) && Enumerable.Range(0, w).Any(x => alpha[(h - 1) * w + x] > 0) && Enumerable.Range(0, h).Any(y => alpha[y * w] > 0) && Enumerable.Range(0, h).Any(y => alpha[y * w + w - 1] > 0);
        Check(touches, "the picture is cut to what is drawn (every side has a pixel)");
        Check(w == 1521 && h == 837, "the picture is the cropped one (the game uses it whole): " + w + "x" + h);
    }

    static void MountainData()
    {
        List<MountainPlace> places = Mountains();
        List<MapXY> area = Polygon("mountainArea");
        float width = Num("mountainWidth");
        Check(places.Count >= 65 && places.Count <= 90, "65 to 90 copies of the mountains: " + places.Count);
        float spill = Num("mountainSpill"), leftSpill = Num("mountainLeftSpill"), bottomSpill = Num("mountainBottomSpill");
        Check(Near(MountainMath.MinCover, Num("mountainMinCover")) && Near(MountainMath.MaxPictureOverlap, Num("mountainMaxOverlap")) && Near(MountainMath.MaxGroundOverlap, Num("mountainMaxGroundOverlap")), "the limits of the data are the limits of MountainMath (cover 95%, pictures 75%, grounds 90%)");
        Check(Near(MountainMath.MinCover, 0.95f) && Near(MountainMath.MaxPictureOverlap, 0.75f) && spill >= 1f && spill <= 3.1f && leftSpill >= 1f && leftSpill <= 2f && bottomSpill > 0f && bottomSpill <= 0.3f, "the criteria: cover 95%, overlap 75%, the ground may stick out to the right by at most the width of a big copy");
        List<string> problems = MountainMath.Problems(places, area, WorldLeft, WorldBottom, WorldTop, width, sil, spill, leftSpill, bottomSpill);
        Check(problems.Count == 0, "the copies of the mountains: " + string.Join("; ", problems));
        MountainPlace flint = places.Find(p => p.Flint);
        float[] g = MountainMath.Ground(flint, width), pic = MountainMath.Picture(flint, width);
        float[] a9 = MountainMath.Cell("A9", Cell, WorldLeft, WorldTop), b9 = MountainMath.Cell("B9", Cell, WorldLeft, WorldTop);
        Check(g[0] >= a9[0] - 0.01f && g[2] <= b9[2] + 0.01f && g[1] >= a9[1] && g[3] <= a9[3], "the ground of the flint copy is in A9-B9: x " + g[0] + ".." + g[2] + " y " + g[1] + ".." + g[3]);
        Check(!flint.Flip && flint.Scale == places.Max(p => p.Scale) && Near(pic[2] - pic[0], width * flint.Scale), "the flint copy is the biggest and not mirrored");
        Check(places.Select(p => p.Scale).Distinct().Count() >= 12 && places.Min(p => p.Scale) >= 0.45f && places.Max(p => p.Scale) <= 2.3f, "the sizes differ, from 0.5 (the fillers) to 2.25 (the flint copy) of mountainWidth: " + places.Min(p => p.Scale) + " .. " + places.Max(p => p.Scale));
        Check(places.Average(p => MountainMath.Width(p, width)) >= 2.0f, "the average copy is wider than 2.0: " + places.Average(p => MountainMath.Width(p, width)));
        // Small copies are fillers of the gaps (asked for): at most a fifth of the copies, and each one stands in the picture of a bigger copy, so none is a lone pebble.
        List<MountainPlace> fillers = places.Where(p => MountainMath.Width(p, width) < 1.5f).ToList();
        Check(fillers.Count <= places.Count / 5 && fillers.All(f => places.Any(o => o.Scale > f.Scale && MapGeometry.Shared(MountainMath.Picture(f, width), MountainMath.Picture(o, width)) > 0f)), "the small fillers: " + fillers.Count + " of " + places.Count + ", each in front of or behind a bigger copy");
        Check(places.Count(p => p.Flip) >= 8 && places.Count(p => !p.Flip) >= 8, "some copies are mirrored and some are not");
        Check(places.All(p => MapGeometry.InConvex(area, Math.Max(p.X - spill, WorldLeft), Math.Max(p.Y, WorldBottom))), "every foot is in the quadrilateral (or at most the spill to the right of it, or beyond the left edge or the bottom)");
        // The pictures stand in rows like a range: the back rows (higher on the map) are drawn first and the front ones cover them, at most half of the smaller one, on the solid pixels.
        float most = 0f;
        for (int i = 0; i < places.Count; i++)
            for (int j = i + 1; j < places.Count; j++) most = Math.Max(most, MountainMath.PictureOverlap(places[i], places[j], width, sil));
        Check(most <= MountainMath.MaxPictureOverlap && most >= 0.4f, "the pictures overlap, by at most 75% of the smaller one on the solid pixels: " + most);
        Check(places.Select(p => Math.Round(p.Y, 1)).Distinct().Count() >= 6, "the copies stand in several rows");
        // Every cell of the quadrilateral has a copy: with the whole picture rectangle in every cell, with the solid pixels in every cell but E9 (only a sliver of E9 lies under the diagonal).
        List<string> empty = MountainMath.EmptyCells(places, area, width, Cell, WorldLeft, WorldTop, null);
        Check(empty.Count == 0, "every cell of the triangle has a mountain (picture): " + string.Join(" ", empty));
        List<string> thin = MountainMath.EmptyCells(places, area, width, Cell, WorldLeft, WorldTop, sil);
        Check(thin.Count == 0, "every cell of the quadrilateral has solid mountain: " + string.Join(" ", thin));
        foreach (string need in new[] { "A8", "B8", "C8", "D8", "E8", "A9", "B9", "C9", "D9", "A10", "B10", "C10", "D10", "E10", "E9", "A11", "B11", "C11", "D11", "E11" }) Check(!empty.Contains(need) && !thin.Contains(need), need + " is covered (solid pixels)");
        // The cover of every cell by the solid pixels, as a part of the cell inside the area: 95% for every cell, none of them an exception.
        var all = new[] { "A8", "B8", "C8", "D8", "E8", "A9", "B9", "C9", "D9", "E9", "A10", "B10", "C10", "D10", "E10", "A11", "B11", "C11", "D11", "E11" };
        foreach (string name in all) Check(MountainMath.CoverPart(places, area, width, name, Cell, WorldLeft, WorldTop, sil) >= MountainMath.MinCover, "the cell " + name + " is covered by 95% of its area: " + MountainMath.CoverPart(places, area, width, name, Cell, WorldLeft, WorldTop, sil));
        Check(MountainMath.ThinCells(places, area, width, Cell, WorldLeft, WorldTop, sil, MountainMath.MinCover).Count == 0, "no cell of the area is under 95%: " + string.Join(" ", MountainMath.ThinCells(places, area, width, Cell, WorldLeft, WorldTop, sil, MountainMath.MinCover)));
        Check(MountainMath.ThinCells(places.Take(12).ToList(), area, width, Cell, WorldLeft, WorldTop, sil, MountainMath.MinCover).Count > 5, "a thin set leaves many cells under 95% and they are found");
        // What reaches beyond the left edge of the world, in cells: only the copies of column A, and by how much.
        float overhang = places.Min(p => MountainMath.Picture(p, width)[0]) - WorldLeft, under = places.Min(p => MountainMath.Picture(p, width)[1]) - WorldBottom;
        Check(overhang >= -leftSpill - 1e-3f && under >= -bottomSpill - 1e-3f && places.Where(p => MountainMath.Picture(p, width)[0] < WorldLeft).All(p => p.X < WorldLeft + 2f) && places.Where(p => MountainMath.Picture(p, width)[1] < WorldBottom).All(p => p.Y < WorldBottom + 0.3f), "only column A reaches beyond the left edge (by " + (-overhang) + ") and only the feet beyond the bottom (by " + (-under) + ")");
        Check(MountainMath.Problems(places, area, WorldLeft, WorldBottom, WorldTop, width, sil).Any(s => s.Contains("leaves the world")), "without the spill the copies at the edge leave the world (the spill is needed and counted)");
        float fxx = F(Regex.Match(cfg, @"flintWork: \{x: ([\d.]+), y: ([\d.]+)\}").Groups[1].Value), fyy = F(Regex.Match(cfg, @"flintWork: \{x: ([\d.]+), y: ([\d.]+)\}").Groups[2].Value);
        List<string> flintProblems = MountainMath.FlintProblems(places, width, sil, fxx, fyy, Num("flintWorkGap"));
        Check(flintProblems.Count == 0, "the vein and the work point of the flint copy are free, at most 25% of it hidden: " + string.Join("; ", flintProblems));
        var inFront = new List<MountainPlace>(places) { new MountainPlace { X = places.Find(p => p.Flint).X + 0.3f, Y = places.Find(p => p.Flint).Y - 0.5f, Scale = 1.5f } };
        Check(MountainMath.FlintProblems(inFront, width, sil, fxx, fyy, Num("flintWorkGap")).Count > 0, "a copy in front of the vein is found");
        // The NavMap obstacles: the union of the grounds in a few rectangles, the same area (a point is in a ground exactly when it is in a rectangle), far fewer than copies.
        List<float[]> merged = MountainMath.MergeGrounds(places, width, WorldLeft, WorldBottom);
        Check(merged.Count < places.Count, "fewer obstacles than copies: " + merged.Count + " rectangles for " + places.Count + " copies");
        int differ = 0;
        for (float y = WorldBottom + 0.013f; y < -7f; y += 0.07f)
            for (float x = WorldLeft + 0.011f; x < -12f; x += 0.07f)
            {
                bool inGround = places.Any(p => { float[] q = MountainMath.Ground(p, width); return x >= q[0] && x <= q[2] && y >= q[1] && y <= q[3]; });
                bool inRect = merged.Any(q => x >= q[0] && x <= q[2] && y >= q[1] && y <= q[3]);
                if (inGround != inRect) differ++;
            }
        Check(differ == 0, "the rectangles of the obstacles are exactly the union of the grounds: " + differ + " points differ");
        Check(places.Count(p => p.Y > -12f && p.Scale >= 1.6f) >= 10, "the upper rows (8-9) have many big copies");
        Check(places.All(p => p.Flint || p.Scale < places.Find(q => q.Flint).Scale), "nothing is as big as the flint copy");
                        Check(MountainMath.EmptyCells(places.Take(12).ToList(), area, width, Cell, WorldLeft, WorldTop, null).Count > 0, "a thin set leaves empty cells and they are found");
        // A bad set is found: a ground outside the triangle, a picture out of the world, two on each other, a second flint copy, a mirrored flint copy.
        var bad = new List<MountainPlace>(places) { new MountainPlace { X = -15f, Y = -9f, Scale = 1f } };
        Check(MountainMath.Problems(bad, area, WorldLeft, WorldBottom, WorldTop, width).Any(s => s.Contains("not inside the area")), "a ground outside the triangle is found");
        bad = new List<MountainPlace>(places) { new MountainPlace { X = -22.8f, Y = -15.3f, Scale = 1f } };
        Check(MountainMath.Problems(bad, area, WorldLeft, WorldBottom, WorldTop, width).Any(s => s.Contains("leaves the world")), "a picture out of the world is found");
        bad = new List<MountainPlace>(places) { places[2] };
        Check(MountainMath.Problems(bad, area, WorldLeft, WorldBottom, WorldTop, width).Any(s => s.Contains("grounds overlap")), "two grounds on each other are found");
        bad = new List<MountainPlace>(places);
        bad[0] = new MountainPlace { X = places[0].X, Y = places[0].Y, Scale = places[0].Scale, Flint = true };
        Check(MountainMath.Problems(bad, area, WorldLeft, WorldBottom, WorldTop, width).Any(s => s.Contains("exactly one flint")), "a second flint copy is found");
        bad = new List<MountainPlace>(places);
        int fi = bad.FindIndex(p => p.Flint);
        bad[fi] = new MountainPlace { X = flint.X, Y = flint.Y, Scale = flint.Scale, Flint = true, Flip = true };
        Check(MountainMath.Problems(bad, area, WorldLeft, WorldBottom, WorldTop, width).Any(s => s.Contains("mirrored")), "a mirrored flint copy is found");
        // The work point: low on the picture, right of its middle (the vein), in front of the ground; a mirrored copy mirrors it.
        float fx = F(Regex.Match(cfg, @"flintWork: \{x: ([\d.]+), y: ([\d.]+)\}").Groups[1].Value), fy = F(Regex.Match(cfg, @"flintWork: \{x: ([\d.]+), y: ([\d.]+)\}").Groups[2].Value), gap = Num("flintWorkGap");
        MapXY work = MountainMath.WorkPoint(flint, width, fx, fy, gap);
        Check(fx > 0.55f && fx < 0.8f && fy == 0f && gap > 0f && work.Y < g[1] && work.X > pic[0] + (pic[2] - pic[0]) * 0.5f && work.X < pic[2], "the work point is under the vein at the bottom right: " + work.X + ", " + work.Y);
        MapXY mirrored = MountainMath.WorkPoint(new MountainPlace { X = flint.X, Y = flint.Y, Scale = flint.Scale, Flip = true }, width, fx, fy, gap);
        Check(Near(mirrored.X - flint.X, -(work.X - flint.X), 1e-3f) && Near(mirrored.Y, work.Y), "a mirrored copy has its work point on the other side");
        // Which cells does the ground of a copy touch: the test of the game says "A9 B9" for the flint copy.
        Check(MountainMath.CellOf(g[0] + 0.01f, g[1] + 0.01f, Cell, WorldLeft, WorldTop) == "A9" && MountainMath.CellOf(g[2] - 0.01f, g[3] - 0.01f, Cell, WorldLeft, WorldTop) == "B9", "the ground goes from A9 to B9");
    }

    // The old trees as the game places them (SmoothWorld.PlantForest): the shift to the left edge and the world coordinates.
    static List<MapXY> OldTrees(out List<ForestSpot> spots)
    {
        int from = cfg.IndexOf("forestTrees:"), to = cfg.IndexOf("treeWaterMargin");
        float[][] trees = Regex.Matches(cfg.Substring(from, to - from), @"\{x: (-?\d+), y: (\d+)\}").Cast<Match>().Select(m => new[] { F(m.Groups[1].Value), F(m.Groups[2].Value) }).ToArray();
        float ppu = Num("mapPixelsPerUnit"), mapW = 1536f, mapH = 1024f;
        var wanted = trees.Select((t, i) => ForestMath.Variation(i, t[0], t[1])).ToList();
        float shift = ForestMath.ShiftToEdge(wanted, Num("treeHeight") * ppu, -mapW + Num("forestLeftMargin") * mapW);
        spots = new List<ForestSpot>();
        var feet = new List<MapXY>();
        for (int i = 0; i < trees.Length; i++)
        {
            ForestSpot s = ForestMath.Variation(i, trees[i][0] - shift, trees[i][1]);
            spots.Add(s);
            feet.Add(new MapXY((s.X - mapW * 0.5f) / ppu, (mapH * 0.5f - s.Row) / ppu));
        }
        return feet;
    }

    static ScatterRules Rules(int first) => new ScatterRules
    {
        Seed = (int)Num("forestSeed"), Count = (int)Num("forestScatterCount"), MinSpacing = Num("forestMinSpacing"), MinScale = Num("forestScatterMinScale"),
        MaxScale = Num("forestScatterMaxScale"), TreeHeight = Num("treeHeight"), TopLimit = WorldTop, LeftLimit = WorldLeft, FirstIndex = first
    };

    static List<AvoidBox> Rooms()
    {
        Match m = Regex.Match(cfg, @"forestSignRoom: \{x: ([\d.]+), y: ([\d.]+), z: ([\d.]+)\}");
        var rooms = new List<AvoidBox>();
        foreach (SourceDef s in VillageDefaults.Sources())
            rooms.Add(LandscapePlan.SignRoom((s.x - 768f) / 100f, (512f - s.row) / 100f, F(m.Groups[1].Value), F(m.Groups[2].Value), F(m.Groups[3].Value)));
        // The clearing at the work tree (the first of the old trees).
        Match w = Regex.Match(cfg, @"forestWorkRoom: \{x: ([\d.]+), y: ([\d.]+), z: ([\d.]+)\}");
        Check(w.Success, "the asset has forestWorkRoom");
        rooms.Add(LandscapePlan.SignRoom(-16.56f, -2.23f, F(w.Groups[1].Value), F(w.Groups[2].Value), F(w.Groups[3].Value)));
        return rooms;
    }

    static void Forest()
    {
        List<MapXY> old = OldTrees(out List<ForestSpot> oldSpots);
        List<MapXY> area = Polygon("forestArea");
        var roads = LandscapePlan.Roads(new MapPaths(), Num("forestPathClearance"));
        List<AvoidBox> rooms = Rooms();
        ScatterRules rules = Rules(old.Count);
        List<ScatterTree> added = ForestScatter.Generate(rules, area, old, roads, rooms);
        int inOld = old.Count(p => MapGeometry.InConvex(area, p.X, p.Y));
        int total = inOld + added.Count;
        Check(old.Count == 11, "the old forest has 11 trees");
        Check(added.Count >= 30, "the scatter fills the area with many trees: " + added.Count + " new");
        Check(total >= 40 && total <= 60, "40 to 60 trees in the trapezoid: " + total + " (" + inOld + " old of " + old.Count + ", " + added.Count + " new)");
        Console.WriteLine("forest: " + old.Count + " old + " + added.Count + " new = " + (old.Count + added.Count) + " trees, " + total + " in the trapezoid");
        // The same seed, the same trees; another seed, other trees; the first trees do not change when more are asked for.
        List<ScatterTree> again = ForestScatter.Generate(Rules(old.Count), area, old, roads, rooms);
        Check(again.Count == added.Count && again.Zip(added, (a, b) => a.X == b.X && a.Y == b.Y && a.Scale == b.Scale).All(v => v), "the forest is the same every time (the seed)");
        ScatterRules other = Rules(old.Count);
        other.Seed += 1;
        List<ScatterTree> different = ForestScatter.Generate(other, area, old, roads, rooms);
        Check(different.Count > 0 && (different[0].X != added[0].X || different[0].Y != added[0].Y), "another seed makes another forest");
        ScatterRules few = Rules(old.Count);
        few.Count = 10;
        List<ScatterTree> ten = ForestScatter.Generate(few, area, old, roads, rooms);
        Check(ten.Count == 10 && ten.Zip(added, (a, b) => a.X == b.X && a.Y == b.Y).All(v => v), "the first trees stay when more are asked for");
        ScatterRules none = Rules(old.Count);
        none.Count = 0;
        Check(ForestScatter.Generate(none, area, old, roads, rooms).Count == 0 && ForestScatter.Generate(rules, new List<MapXY>(), old, roads, rooms).Count == 0, "no trees asked for or no area: none");
        // Every new tree: in the area, whole crown in the world, apart from every other tree, off the roads and the rooms in front of signs.
        var feet = new List<MapXY>(old);
        for (int k = 0; k < added.Count; k++) feet.Add(new MapXY(added[k].X, added[k].Y));
        int bad = 0;
        for (int k = 0; k < added.Count; k++)
        {
            var others = new List<MapXY>(feet);
            others.RemoveAt(old.Count + k);
            bool flip = ForestMath.Variation(old.Count + k, 0f, 0f).Flip;
            string why = ForestScatter.Reject(rules, area, others, roads, rooms, added[k].X, added[k].Y, added[k].Scale, flip);
            if (why != null) { bad++; Console.WriteLine("FAIL: new tree " + k + " " + why); }
        }
        Check(bad == 0, "every new tree is allowed by the rules");
        Check(added.All(t => t.Scale >= rules.MinScale - 1e-4f && t.Scale <= rules.MaxScale + 1e-4f) && added.Select(t => (float)Math.Round(t.Scale, 2)).Distinct().Count() >= 10, "the sizes of the new trees differ within the range");
        Check(added.Select((t, k) => ForestMath.Variation(old.Count + k, 0, 0).Flip).Distinct().Count() == 2, "some new trees are mirrored and some are not");
        // The work tree is the same as before: the tree nearest to the house among the old ones; the work point of the tree of the paths stays next to it.
        MapXY work = old[0];
        MapPaths paths = new MapPaths();
        PathNode tw = paths.nodes.First(n => n.id == "tw");
        Check(Near(work.X, tw.x, 0.6f) && Near(work.Y, tw.y, 0.6f), "the work point tw of the paths stays at the work tree: " + work.X.ToString("0.00") + ", " + work.Y.ToString("0.00") + " and " + tw.x + ", " + tw.y);
        Check(Near(work.X, -16.56f, 0.01f) && Near(work.Y, -2.23f, 0.01f), "the clearing of the test is at the work tree: " + work.X + ", " + work.Y);
        // The beaver on the last pieces of the way and at work is not covered: no crown of a nearer tree over its body (0.6 wide, 0.98 high).
        foreach (string[] piece in new[] { new[] { "c2", "c3" }, new[] { "c3", "tw" } })
        {
            PathNode from = paths.nodes.First(n => n.id == piece[0]), to = paths.nodes.First(n => n.id == piece[1]);
            Check(paths.edges.Any(e => e.a == from.id && e.b == to.id), "the way to the forest has the piece " + piece[0] + "-" + piece[1]);
            for (int s = 0; s <= 10; s++)
            {
                float x = from.x + (to.x - from.x) * s / 10f, y = from.y + (to.y - from.y) * s / 10f;
                int covers = 0;
                for (int k = 0; k < old.Count + added.Count; k++)
                {
                    float fx = k < old.Count ? old[k].X : added[k - old.Count].X, fy = k < old.Count ? old[k].Y : added[k - old.Count].Y, size = k < old.Count ? oldSpots[k].Scale : added[k - old.Count].Scale;
                    if (fy < y && Math.Abs(fx - x) < 1.42f * size + 0.3f && fy + 2.6f * size > y + 0.2f) covers++;
                }
                Check(covers == 0, "no tree hides the beaver on the way to the forest at " + x.ToString("0.0") + ", " + y.ToString("0.0") + ": " + covers);
            }
        }
        // The trunks of the new trees are no obstacle for the paths: no piece of the paths goes through one (with the margin of the ways).
        float margin = Num("obstacleMargin"), trunk = Num("treeTrunkRadius");
        var nodes = paths.nodes.ToDictionary(n => n.id);
        int blocked = 0;
        for (int k = 0; k < feet.Count; k++)
        {
            float scale = k < old.Count ? oldSpots[k].Scale : added[k - old.Count].Scale;
            if (k < old.Count) continue; // the old trees were there before; only the new ones are the subject
            var o = new NavObstacle { X = feet[k].X * 100f, Y = -feet[k].Y * 100f, HalfWidth = trunk * scale, HalfHeight = trunk * scale * 0.6f, Ellipse = true };
            foreach (PathEdge e in paths.edges)
            {
                PathNode a = nodes[e.a], b = nodes[e.b];
                int steps = (int)Math.Ceiling(Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y)) * 100f / 2f);
                for (int s = 0; s <= steps; s++)
                {
                    float f = steps == 0 ? 0f : (float)s / steps;
                    if (o.Contains((a.x + (b.x - a.x) * f) * 100f, -(a.y + (b.y - a.y) * f) * 100f, margin)) { blocked++; break; }
                }
            }
        }
        Check(blocked == 0, "no trunk of the new trees blocks a piece of the paths: " + blocked);
        // A tree on a road, in front of a sign, too close to another tree, or with its crown over the edge of the world is refused.
        Check(ForestScatter.Reject(rules, area, new MapXY[0], roads, rooms, -16.11f, -2.0f, 1f, false) == "on a road", "a tree next to the work point of the paths is refused");
        Check(ForestScatter.Reject(rules, area, old, roads, rooms, old[1].X + 0.2f, old[1].Y, 1f, false) == "too close to another tree", "too close to another tree is refused");
        Check(ForestScatter.Reject(rules, area, new MapXY[0], roads, rooms, -22.5f, 5.0f, 1f, false) == "the crown leaves the world at the top" && ForestScatter.Reject(rules, area, new MapXY[0], roads, rooms, -22.9f, 0f, 1f, false) == "the crown leaves the world at the left", "a crown over the edge of the world is refused");
        Check(ForestScatter.Reject(rules, area, new MapXY[0], new AvoidSegment[0], rooms, -16.5f, -5.0f, 1f, false) == "in front of a sign" && ForestScatter.Reject(rules, area, new MapXY[0], new AvoidSegment[0], rooms, -10f, -5.5f, 1f, false) == "outside the area", "in front of a sign and outside the area are refused");
    }

    static void MountainsAndPaths()
    {
        List<MountainPlace> places = Mountains();
        float width = Num("mountainWidth"), ppu = Num("mapPixelsPerUnit"), margin = Num("obstacleMargin");
        var paths = new MapPaths();
        var nodes = paths.nodes.ToDictionary(n => n.id);
        // No picture covers a piece or a node of the paths, the Great Lodge, the work point of the tree or the signs of the sources.
        int covered = 0;
        foreach (MountainPlace m in places)
        {
            float[] r = MountainMath.Picture(m, width);
            foreach (PathEdge e in paths.edges) if (MapGeometry.SegmentHitsRect(nodes[e.a].x, nodes[e.a].y, nodes[e.b].x, nodes[e.b].y, r[0], r[1], r[2], r[3])) covered++;
            foreach (PathNode n in paths.nodes) if (n.x >= r[0] && n.x <= r[2] && n.y >= r[1] && n.y <= r[3]) covered++;
            foreach (SourceDef s in VillageDefaults.Sources())
            {
                float sx = (s.x - 768f) / 100f, sy = (512f - s.row) / 100f;
                if (sx >= r[0] && sx <= r[2] && sy >= r[1] && sy <= r[3] + 1.7f) covered++; // the sign stands up 1.6 over its foot
            }
        }
        Check(covered == 0, "the mountains cover no path, node or sign: " + covered);
        // The ground of every copy (the lower half) blocks no piece of the paths, and the walk behind the mountains is free: the point at the top of the picture is no obstacle.
        int blocked = 0, free = 0;
        foreach (MountainPlace m in places)
        {
            float[] g = MountainMath.Ground(m, width), r = MountainMath.Picture(m, width);
            var o = new NavObstacle { X = (g[0] + g[2]) * 0.5f * ppu, Y = -(g[1] + g[3]) * 0.5f * ppu, HalfWidth = (g[2] - g[0]) * 0.5f * ppu, HalfHeight = (g[3] - g[1]) * 0.5f * ppu };
            foreach (PathEdge e in paths.edges)
            {
                PathNode a = nodes[e.a], b = nodes[e.b];
                for (int s = 0; s <= 100; s++)
                    if (o.Contains((a.x + (b.x - a.x) * s / 100f) * ppu, -(a.y + (b.y - a.y) * s / 100f) * ppu, margin)) { blocked++; break; }
            }
            Check(Near(g[3] - g[1], (r[3] - r[1]) * MountainMath.GroundPart, 1e-4f) && g[2] - g[0] == r[2] - r[0], "the ground is the lower half of the picture, as wide as it");
            // A point behind the mountain (in the upper half, the middle) is free ground: no obstacle of this copy contains it.
            if (!o.Contains((r[0] + r[2]) * 0.5f * ppu, -(r[1] + (r[3] - r[1]) * 0.8f) * ppu, 0f)) free++;
        }
        Check(blocked == 0, "no ground of the mountains blocks a piece of the paths");
        Check(free == places.Count, "behind the mountains (upper half) a beaver may walk");
        // The work point of the flint is no obstacle: not in any ground, not in a tree trunk.
        MountainPlace flint = places.Find(p => p.Flint);
        float fx = F(Regex.Match(cfg, @"flintWork: \{x: ([\d.]+), y: ([\d.]+)\}").Groups[1].Value);
        MapXY wp = MountainMath.WorkPoint(flint, width, fx, 0f, Num("flintWorkGap"));
        int inside = 0;
        foreach (MountainPlace m in places)
        {
            float[] g = MountainMath.Ground(m, width);
            if (wp.X >= g[0] && wp.X <= g[2] && wp.Y >= g[1] && wp.Y <= g[3]) inside++;
        }
        Check(inside == 0 && wp.Y > WorldBottom, "the work point of the flint is in no ground and in the world");
        // The work point is out of the old and the new trees as well: the trapezoid and the triangle do not meet (the forest ends above the mountains).
        Check(Polygon("forestArea").Min(p => p.Y) >= Polygon("mountainArea").Max(p => p.Y), "the forest ends where the mountains begin");
    }

    static void Zoom()
    {
        float min = Num("minZoom"), far = Num("farMinZoom");
        Check(min == 0.4f && far > 0f && far < min, "the old limit stays (readable zoom 0.4) and the new floor is farther out: " + far);
        float half = SpriteSheetMath.OrthographicSize(2688, 1242), halfW = half * 2688f / 1242f; // iPhone 11 Pro Max, landscape
        float world = 3f * 15.36f, worldH = 2f * 10.24f;
        float whole = ZoomMath.Farthest(far, halfW, half, world, worldH);
        Check(whole < min && whole >= far && 2f * halfW / whole >= world - 0.01f && 2f * half / whole >= worldH - 0.01f, "on a 2688x1242 phone the whole world fits at zoom " + whole.ToString("0.000"));
        Check(Near(ZoomMath.Clamp(0.1f, whole, Num("maxZoom")), whole, 1e-5f) && ZoomMath.Clamp(Num("startZoom"), whole, Num("maxZoom")) == Num("startZoom"), "the start zoom and the near limit are unchanged");
        // A bigger world would not fit above the floor: it stops at the floor.
        Check(ZoomMath.Farthest(far, halfW, half, 400f, 200f) == far, "the floor of the zoom holds for a huge world");
        // Texts at that zoom: the label of a bridge keeps its smallest size (the word goes, the time stays).
        WorldLabelSize size = WorldLabel.At(whole, Num("startZoom"), 22f, Num("minWorldLabelPixels"));
        Check(!size.Word && size.Pixels >= Num("minWorldLabelPixels") - 0.01f, "a bridge label at the farthest zoom has its smallest size: " + size.Pixels);
    }

    static void Source(string root)
    {
        string world = File.ReadAllText(Path.Combine(root, "Assets", "_Game", "Scripts", "WorldConfig.cs"));
        foreach (string field in new[] { "farMinZoom", "forestArea", "forestSeed", "forestScatterCount", "forestMinSpacing", "forestScatterMinScale", "forestScatterMaxScale", "forestPathClearance", "forestSignRoom", "mountainArea", "mountainWidth", "flintWork", "flintWorkGap", "mountains" })
            Check(world.Contains(" " + field + " ") || world.Contains(" " + field + ";") || world.Contains(" " + field + "="), "WorldConfig.cs has the field " + field);
        Check(Regex.IsMatch(cfg, @"^  mountains:\n  - foot:", RegexOptions.Multiline) && cfg.Contains("\n  forestArea:\n"), "the asset has the lists (they are edited in the Inspector, not in the code)");
        string village = File.ReadAllText(Path.Combine(root, "Assets", "_Game", "Scripts", "SmoothVillage.cs"));
        Check(village.Contains("flint_mountains") && village.Contains("DepthSorted.Add(go)") && village.Contains("picture.flipX = m.Flip"), "the mountains are drawn sorted by their feet, mirrored by the data");
        string smooth = File.ReadAllText(Path.Combine(root, "Assets", "_Game", "Scripts", "SmoothWorld.cs"));
        Check(smooth.Contains("\"a mountain\"") && smooth.Contains("MountainMath.Ground"), "the lower half of every mountain is an obstacle of the NavMap");
        Check(smooth.Contains("OldTrees = Forest.Count") && smooth.IndexOf("WorkTree = ForestMath.Nearest(Forest") < smooth.IndexOf("Scatter();"), "the work tree is chosen among the old trees, before the scatter");
        string camera = File.ReadAllText(Path.Combine(root, "Assets", "_Game", "Scripts", "CameraPanner.cs"));
        Check(camera.Contains("ZoomMath.Farthest(") && camera.Contains("WorldText.SetFar("), "the camera goes as far as the whole world and hides the names there");
        Check(File.Exists(Path.Combine(root, "ArtSource", "flint_mountains.png")) && File.Exists(Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Smooth", "flint_mountains.png.meta")), "the original stays in ArtSource and the picture has its .meta");
    }
}
