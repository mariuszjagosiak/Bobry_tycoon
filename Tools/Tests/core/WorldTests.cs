using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BeaverTown;

static class WorldTests
{
    public static int checks, failed;
    const int W = 1536, H = 1024, T = 1024;
    const float Ppu = 100f;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failed++; Console.WriteLine("FAIL: " + what); }
    }

    static bool Near(float a, float b, float eps = 0.001f) => Math.Abs(a - b) <= eps;

    // A bridge may hold back only what stands across the river: every source and plot is measured against the banks of the real map.
    static void RiverSides(RiverBanks banks, string asset)
    {
        string text = File.ReadAllText(asset).Replace("\r\n", "\n");
        text = text.Substring(text.IndexOf("  resourceUnlockRules:\n"));
        var rules = new List<ResourceUnlockRule>();
        foreach (Match m in Regex.Matches(text, @"- resource: (\d+)\n\s+sources:\n\s+- (\w+)"))
            rules.Add(new ResourceUnlockRule((ResourceType)int.Parse(m.Groups[1].Value), m.Groups[2].Value));
        var start = new ResourceSources(rules); // a new game: no bridge
        int home = 0, far = 0;
        foreach (SourceDef s in VillageDefaults.Sources())
        {
            bool left = s.x < banks.BankX(false, (int)s.row), right = s.x > banks.BankX(true, (int)s.row);
            Check(left || right, s.id + " stands on dry land");
            Check(start.IsResourceAvailable(s.goods) == left, s.id + ": without a bridge open exactly if it is on the bank of the Great Lodge");
            home += left ? 1 : 0;
        }
        var fresh = new VillageState(VillageDefaults.Plots(), VillageDefaults.Quests(), null);
        foreach (PlotDef p in VillageDefaults.Plots())
        {
            bool left = p.x < banks.BankX(false, (int)p.row), right = p.x > banks.BankX(true, (int)p.row);
            Check(left || right, p.id + " stands on dry land");
            Check(left ? p.bridgeLevel == 0 : p.bridgeLevel >= 1, p.id + ": a bridge is needed exactly across the river");
            if (right) { Check(!fresh.Plot(p.id).unlocked && fresh.WhyNotBuild(p, new ResourceWallet(), 0) != null, p.id + " is locked without a bridge"); far++; }
        }
        Check(home == 3 && far == 6 && !fresh.FarBankOpen(0) && fresh.FarBankOpen(1), "three sources at home, six plots across the river");
        Check(!start.IsResourceAvailable(ResourceType.Nuts) && !start.IsResourceAvailable(ResourceType.Apples), "what the animals of the bridges bring still waits for a bridge");
    }

    // The sandy path to the clay pit: the road of the beavers (cp - sw2) runs on the sand of its picture, and the sand reaches the pit.
    static void ClayPath(MapPaths data, LodgePoint pitLeft)
    {
        Match corner = Regex.Match(cfg, @"clayPathCorner: \{x: ([-\d.]+), y: ([-\d.]+)\}");
        Check(corner.Success, "WorldConfig has the place of the clay path");
        if (!corner.Success) return;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        float left = float.Parse(corner.Groups[1].Value, inv), top = float.Parse(corner.Groups[2].Value, inv);
        var png = WillowTests.ReadPng(Path.Combine(Path.GetDirectoryName(configFile), "Art", "Smooth", "clay_path.png"));
        Check(png.ch == 4 && top >= 1024f && top + png.h <= 2048f && left >= 0f, "the clay path lies over the lower map");
        Func<float, float, bool> sand = (x, y) => // world units, a step of a beaver (0.16) to each side counts
        {
            for (int dx = -16; dx <= 16; dx += 4)
            {
                int px = (int)(x * 100f + 768f - left) + dx, py = (int)(512f - y * 100f - top);
                if (px < 0 || py < 0 || px >= png.w || py >= png.h) continue;
                byte[] row = png.rows[py];
                if (row[px * 4 + 3] > 200 && row[px * 4] > row[px * 4 + 1] + 12 && row[px * 4 + 2] > 60) return true;
            }
            return false;
        };
        PathNode a = data.nodes.First(n => n.id == "cp"), b = data.nodes.First(n => n.id == "sw2");
        for (float y = -11.6f; y > -13.2f; y -= 0.1f)
            Check(sand(a.x + (b.x - a.x) * (y - a.y) / (b.y - a.y), y), "the beavers walk to the pit on the sand at y " + y.ToString("0.0", inv));
        Check(sand(pitLeft.X, pitLeft.Y + 0.15f), "the sand reaches the edge of the pit");
        Check(!sand(-6.6f, -11.3f), "no end of a path in the meadow");
    }

    // The buttons Orders, Market, Storage, Quests: three quarters of the old 280 x 110, a column that fits under the level panel on every screen.
    static void Column()
    {
        float w = num("hudButtonWidth"), h = num("hudButtonHeight"), gap = num("hudButtonGap"), font = num("hudButtonFont");
        Check(Math.Abs(w / 280f - 0.75f) < 0.02f && Math.Abs(h / 110f - 0.75f) < 0.02f && Math.Abs(font / 46f - 0.75f) < 0.02f, "the buttons are 25 percent smaller");
        Check(string.Join(" ", HudButtons.Names) == "OrdersButton MarketButton StorageButton QuestsButton", "the order of the buttons");
        const float panel = LevelPanel.Height + LevelPanel.Margin; // ProgressUI.LevelCorner.y
        for (int i = 0; i < 4; i++)
            Check(HudColumn.Top(i, panel, h, gap) >= (i == 0 ? panel : HudColumn.Top(i - 1, panel, h, gap) + h) + 10f, "button " + i + " is under the one above it");
        float bottom = HudColumn.Bottom(4, panel, h, gap);
        Check(Math.Abs(bottom - (HudColumn.Top(3, panel, h, gap) + h)) < 0.01f && HudColumn.Bottom(0, panel, h, gap) == panel, "the end of the column");
        foreach (var (sw, sh) in new[] { (1920, 1080), (2688, 1242), (2400, 1080), (2532, 1170), (1280, 591), (2048, 1536) })
            Check(bottom + 40f < sh / Readability.UiScale(sw, sh) - 60f, "the column fits with a safe area on " + sw + " x " + sh);
        Check(w <= LevelPanel.Width, "the column is not wider than the level panel");
        // The level panel: the bar and the texts inside the paper, with even space (the letters: measured on a picture of the game, 2 right, 10 and 8 down in their boxes, 22 and 16 high).
        float side = LevelPanel.PaperSide, end = LevelPanel.Height - side;
        Check(LevelPanel.BarX >= side + LevelPanel.MinGap && LevelPanel.BarX + LevelPanel.BarWidth <= LevelPanel.Width - side - LevelPanel.MinGap, "the bar keeps away from the frame");
        foreach (float space in new[] { LevelPanel.TextX + 2f - side, LevelPanel.LevelY + 10f - LevelPanel.PaperTop, end - (LevelPanel.SlotsY + 24f) })
            Check(Math.Abs(space - 12f) <= 1.5f, "even space round the texts of the level panel: " + space);
        // The question of S09 measures the ink of the letters, not the quads of TextMeshPro with their empty room for the outline.
        string levelUi = File.ReadAllText(Path.Combine(Path.GetDirectoryName(configFile), "..", "Scripts", "ProgressUI.cs"));
        Check(levelUi.Contains("textElement.glyph.metrics.width") && !levelUi.Contains("TransformPoint(info.characterInfo[i].bottomLeft)"), "the letters of the level panel are measured without the room for the outline");
        Check(LevelPanel.LevelY + 32f + 6f <= LevelPanel.BarY && LevelPanel.BarY + LevelPanel.BarHeight + 6f <= LevelPanel.SlotsY + 8f, "no text on the bar");
    }

    static string configFile;
    static Func<string, float> num;
    static string cfg;

    public static void Run(string bin, string asset, string config)
    {
        Layout();
        Camera();
        Taps();
        string c = File.ReadAllText(config);
        cfg = c;
        configFile = config;
        num = key => float.Parse(Regex.Match(c, @"\b" + key + @": ([\d.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Func<string, float[]> vec = key => { var m = Regex.Match(c, key + @": \{x: (-?\d+), y: (\d+)\}"); return new[] { float.Parse(m.Groups[1].Value), float.Parse(m.Groups[2].Value) }; };
        int[] rows = Regex.Matches(c, @"(?m)^  - (\d+)").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).ToArray();
        Check(rows.SequenceEqual(new[] { 400, 640 }) && num("mapPixelsPerUnit") == 100 && num("bridgeMargin") == 0.12f && num("maxPuffs") == 24, "config asset");
        River(bin, rows, num("bridgeMargin"), vec);
        Check(num("worldRows") == 2 && num("worldColumns") == 3f && WorldMapMath.Rows == 2 && WorldMapMath.Columns == 3f, "world size in the config (the old size: the map was 1.5 times bigger for a while)");
        WorldMapMath.SetSize(3, 4.5f);
        WorldMapMath.Bounds(W, H, Ppu, out float bigMinX, out _, out float bigMinY, out _);
        Check(Near(bigMinX, -34.56f) && Near(bigMinY, -25.6f), "a bigger size is a setting");
        WorldMapMath.SetSize(2, 3);
        WorldMapMath.Bounds(W, H, Ppu, out float oldMinX, out _, out float oldMinY, out _);
        Check(Near(oldMinX, -23.04f) && Near(oldMinY, -15.36f), "the size is a setting");
        WorldMapMath.SetSize(0, 0);
        Check(WorldMapMath.Rows == 1 && WorldMapMath.Columns == 1, "never less than the map");
        WorldMapMath.SetSize(2, 3f);
        Grid(asset);
        Dust();
        Levels(asset);
    }

    static void Layout()
    {
        var p = WorldMapMath.Layout(W, H, T, 160, Ppu);
        WorldMapMath.Bounds(W, H, Ppu, out float minX, out float maxX, out float minY, out float maxY);
        Check(Near(minX, -23.04f) && Near(maxX, 23.04f) && Near(minY, -15.36f) && Near(maxY, 5.12f), "bounds 3 x 2 maps");
        Check(Near(maxX - minX, 3 * 15.36f) && Near(maxY - minY, 2 * 10.24f) && Near(maxY, 5.12f), "three map widths, two map heights, the top stays");

        var maps = p.Where(q => q.Kind == WorldPieceKind.Map).ToArray();
        Check(maps.Length == 2 && !maps[0].FlipY && maps[1].FlipY && !maps[1].FlipX && maps[0].Y == 0, "two maps, the second mirrored");
        Check(Near(maps[0].Y - maps[0].Height / 2, maps[1].Y + maps[1].Height / 2), "maps touch");

        // Every point of the world is covered by exactly one map or grass tile (blends lie on top).
        var solid = p.Where(q => q.Kind != WorldPieceKind.BlendLeft && q.Kind != WorldPieceKind.BlendRight).ToArray();
        var rng = new Random(7);
        for (int i = 0; i < 20000; i++)
        {
            float x = minX + (float)rng.NextDouble() * (maxX - minX), y = minY + (float)rng.NextDouble() * (maxY - minY);
            int n = solid.Count(q => Math.Abs(x - q.X) < q.Width / 2 - 1e-4f && Math.Abs(y - q.Y) < q.Height / 2 - 1e-4f);
            if (n != 1) { bool onEdge = solid.Any(q => Near(Math.Abs(x - q.X), q.Width / 2, 0.002f) || Near(Math.Abs(y - q.Y), q.Height / 2, 0.002f)); Check(onEdge, "cover " + x + " " + y + " " + n); }
        }
        foreach (var kind in new[] { WorldPieceKind.GrassLeft, WorldPieceKind.GrassRight })
        {
            var tiles = p.Where(q => q.Kind == kind).ToArray();
            float sign = kind == WorldPieceKind.GrassLeft ? -1 : 1;
            Check(tiles.Length == 4 && tiles.All(q => Near(q.Width, 10.24f) && Near(q.Height, 10.24f)), "tile count " + kind);
            Check(Near(tiles.Min(q => sign * q.X - q.Width / 2), 7.68f), "tiles start at the map edge " + kind);
            foreach (var a in tiles)
            foreach (var b in tiles)
            {
                if (Near(a.Y, b.Y) && Near(Math.Abs(a.X - b.X), a.Width)) Check(a.FlipX != b.FlipX && a.FlipY == b.FlipY, "mirrored sideways");
                if (Near(a.X, b.X) && Near(Math.Abs(a.Y - b.Y), a.Height)) Check(a.FlipY != b.FlipY && a.FlipX == b.FlipX, "mirrored up and down");
            }
            Check(tiles.Where(q => Near(sign * q.X, 12.8f)).All(q => !q.FlipX) && tiles.Where(q => q.Y > -1).All(q => !q.FlipY), "first tile not mirrored");
        }
        var blends = p.Where(q => q.Kind == WorldPieceKind.BlendLeft || q.Kind == WorldPieceKind.BlendRight).ToArray();
        Check(blends.Length == 4 && blends.All(q => Near(q.Width, 1.6f) && Near(Math.Abs(q.X) + q.Width / 2, 7.68f) && Near(q.Height, 10.24f) && q.FlipY == (Math.Round(-q.Y / 10.24f) % 2 == 1)), "soft edges");
        Check(WorldMapMath.Layout(W, H, T, 0, Ppu).Count == p.Count - 4, "no blend when 0");
        Check(WorldMapMath.BlendAlpha(0, 160) > 0.99f && WorldMapMath.BlendAlpha(159, 160) < 0.01f
              && Enumerable.Range(1, 159).All(d => WorldMapMath.BlendAlpha(d, 160) <= WorldMapMath.BlendAlpha(d - 1, 160)) && WorldMapMath.BlendAlpha(3, 0) == 0, "blend alpha");
        Check(WorldMapMath.Tint(100, 100) == 1 && WorldMapMath.Tint(0, 100) == 0.5f && WorldMapMath.Tint(200, 1) == 1.5f && WorldMapMath.Tint(5, 0) == 1, "tint");
        Check(WorldMapMath.SourceRow(1023, H) == 1023 && WorldMapMath.SourceRow(1024, H) == 1023 && WorldMapMath.SourceRow(2047, H) == 0
              && WorldMapMath.SourceRow(2048, H) == 0 && WorldMapMath.SourceRow(3071, H) == 0
              && WorldMapMath.SourceRow(-5, H) == 0 && WorldMapMath.SourceRow(9999, H) == 0, "mirrored rows");
    }

    // The dev grid: its numbering, and nothing of it in a released game.
    static void Grid(string asset)
    {
        Check(DevGridMath.Column(0) == "A" && DevGridMath.Column(25) == "Z" && DevGridMath.Column(26) == "AA" && DevGridMath.Column(27) == "AB"
              && DevGridMath.Column(52) == "BA" && DevGridMath.Cell(1, 2) == "B3", "grid names");
        Check(DevGridMath.First(-34.56f, 2) == -18 && DevGridMath.Last(34.56f, 2) == 18 && DevGridMath.First(-4, 2) == -2 && DevGridMath.Last(4, 2) == 2, "grid lines");
        Check(DevGridMath.Major(0, 5) && DevGridMath.Major(-10, 5) && !DevGridMath.Major(3, 5) && !DevGridMath.Major(0, 0), "main lines");
        string scripts = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(asset)), "Scripts");
        foreach (string file in new[] { "DevGrid.cs", "DevGridMath.cs", "DevInspector.cs" })
        {
            string code = File.ReadAllText(Path.Combine(scripts, file)).Trim();
            Check(code.StartsWith("#if UNITY_EDITOR || UNITY_ENABLE_CHECKS") && code.EndsWith("#endif"), "only in development: " + file);
        }
        string grid = File.ReadAllText(Path.Combine(scripts, "DevGrid.cs"));
        Check(!grid.Contains("Raycaster") && !grid.Contains("Collider") && !grid.Contains("DepthSorted"), "the grid takes no taps and sorts nothing");
    }

    static void Camera()
    {
        Check(PanCamera.Clamp(0, -10, 10, 2) == 0 && PanCamera.Clamp(-20, -10, 10, 2) == -8 && PanCamera.Clamp(20, -10, 10, 2) == 8 && PanCamera.Clamp(5, -1, 3, 4) == 1, "clamp");
        var cam = new PanCamera();
        cam.SetBounds(-23.04f, 23.04f, -15.36f, 5.12f, 5, 2.8125f);
        var rng = new Random(11);
        bool inside = true;
        for (int i = 0; i < 20000; i++)
        {
            if (i % 7 < 4) cam.Drag((float)rng.NextDouble() * 6 - 3, (float)rng.NextDouble() * 6 - 3, 0.016f, 25);
            else cam.Glide(0.016f, 5);
            inside &= cam.X >= -18.0401f && cam.X <= 18.0401f && cam.Y >= -12.5476f && cam.Y <= 2.3076f
                      && Math.Sqrt(cam.VelocityX * cam.VelocityX + cam.VelocityY * cam.VelocityY) <= 25.01;
        }
        Check(inside, "camera stays inside, speed limited");

        cam = new PanCamera();
        cam.SetBounds(-100, 100, -100, 100, 5, 3);
        for (int i = 0; i < 30; i++) cam.Drag(0.1f, 0, 0.016f, 25);
        float at = cam.X, v = cam.VelocityX;
        Check(Near(at, 3f, 0.01f) && v > 5 && v < 6.3f, "drag follows the finger " + v);
        float previous = cam.X, step = float.MaxValue;
        bool slowing = true;
        for (int i = 0; i < 600; i++)
        {
            cam.Glide(0.016f, 5);
            slowing &= cam.X >= previous && cam.X - previous <= step + 1e-5f;
            step = cam.X - previous;
            previous = cam.X;
        }
        Check(slowing && cam.VelocityX == 0 && cam.X - at > 0.5f && cam.X - at < v / 5 + 0.2f, "glides a bit, then stops " + (cam.X - at));
        for (int i = 0; i < 10; i++) cam.Drag(0.2f, 0, 0.016f, 25);
        for (int i = 0; i < 30; i++) cam.Drag(0, 0, 0.016f, 25);
        Check(Math.Abs(cam.VelocityX) < 0.05f, "a finger that rests does not fling");
        cam.Drag(500, 0, 0.016f, 25);
        Check(cam.X == 95 && cam.VelocityX == 0, "speed gone at the border");
        cam.SetBounds(-2, 2, -1, 1, 5, 3);
        Check(cam.X == 0 && cam.Y == 0, "small world is centered");
    }

    static void Taps()
    {
        var g = new DragGesture { Threshold = 16 };
        g.Press(100, 100, false);
        Check(!g.Move(110, 108, out _, out _) && g.Release(110, 108), "small movement is a tap");
        g.Press(100, 100, false);
        Check(g.Move(130, 100, out float dx, out float dy) && dx == 30 && dy == 0 && g.Dragging, "drag gives the whole way");
        Check(g.Move(125, 110, out dx, out dy) && dx == -5 && dy == 10, "then the steps");
        Check(g.Move(100, 100, out dx, out dy) && !g.Release(100, 100), "a drag back to the start is no tap");
        g.Press(100, 100, true);
        Check(!g.Move(300, 100, out _, out _) && !g.Dragging && !g.Release(300, 100), "drag on the interface moves nothing");
        g.Press(100, 100, true);
        Check(!g.Release(100, 100), "tap on the interface is not a world tap");
        g.Press(0, 0, false); g.Cancel();
        Check(!g.Release(0, 0) && !g.Down, "cancel");
        g.Press(0, 0, false);
        Check(!g.Release(100, 0), "a jump at release is no tap");
    }

    static void River(string bin, int[] rows, float margin, Func<string, float[]> vec)
    {
        byte[] rgb = File.ReadAllBytes(Path.Combine(bin, "map.bin"));
        Check(rgb.Length == W * H * 3, "map size");
        Func<int, int, bool> water = (x, y) => WorldMapMath.IsWater(rgb[(y * W + x) * 3], rgb[(y * W + x) * 3 + 1], rgb[(y * W + x) * 3 + 2]);
        for (int row = 40; row < 2 * H - 40; row += 16)
        {
            bool ok = WorldMapMath.TryFindRiver(water, W, H, row, 40, out int l, out int r);
            Check(ok && r - l > 300 && r - l < 650 && l > 250 && r < 1250, "river at row " + row + ": " + l + ".." + r);
        }
        var banks = RiverBanks.Find(water, W, H);
        var spots = new List<BridgeSpot>();
        float shape = 240f / 1441f, reach = num("bridgeMinReach"), tolerance = num("bridgeWidthTolerance");
        var places = BridgeRows.Fit(banks, rows, margin, reach, num("bridgeScaleMin"), num("bridgeScaleMax"), num("maxBridgeTilt"), shape);
        Check(tolerance == 0.08f && num("bridgeScaleMin") == 0.85f && num("bridgeScaleMax") == 1.15f && reach == 40, "bridge size settings");
        Check(BridgeRows.Trouble(places, tolerance, num("minBridgeSpacing")) == null, "rows: " + BridgeRows.Trouble(places, tolerance, num("minBridgeSpacing")));
        for (int i = 0; i < 2; i++)
        {
            var place = places[i];
            var s = new BridgeSpot { CenterX = WorldMapMath.WorldX((place.Left + place.Right) * 0.5f, W, Ppu), CenterY = WorldMapMath.WorldY(place.Row, H, Ppu), BaseWidth = place.BaseWidth / Ppu, Width = place.Width / Ppu, Tilt = place.Tilt };
            spots.Add(s);
            Check(place.Row == rows[i] && place.Tilt == 0, "flat on its row " + i);
            Check(place.Scale >= num("bridgeScaleMin") && place.Scale <= num("bridgeScaleMax") && place.BaseWidth == places[0].BaseWidth, "scale " + i + " " + place.Scale);
            int ground = place.Row + (int)Math.Round(place.Width * shape * BridgeRows.Ground);
            float l = banks.BankX(false, ground) - place.Left, r = place.Right - banks.BankX(true, ground);
            Check(Near(l, r, 0.01f) && l >= reach - 0.01f && l < 90, "reaches equally onto both banks " + l + " " + r);
            Check(place.Uneven < 20, "both banks run alike over the deck " + place.Uneven);
            // Over the whole deck each end stays on the land.
            for (int row = place.Row - (int)(place.Width * shape / 2); row <= place.Row + place.Width * shape / 2; row += 4)
                Check(banks.BankX(false, row) - place.Left > 15 && place.Right - banks.BankX(true, row) > 15, "end on land " + i + " at row " + row);
            Check(!water((int)place.Left, place.Row) && !water((int)place.Right, place.Row), "bridge ends on land");
            Check(s.Width > 3.5f && s.Width < 7f, "bridge width " + s.Width);
            Console.WriteLine("bridge " + (i + 1) + ": row " + place.Row + ", pixels " + (int)place.Left + ".." + (int)place.Right + ", scale " + place.Scale.ToString("0.000") + ", on banks " + l.ToString("0") + "/" + r.ToString("0") + ", uneven " + place.Uneven.ToString("0.0"));
        }
        // Every level of one bridge beside every level of the other: about the same width, and no picture is deformed.
        var boxes = new PixelBox[5];
        for (int level = 1; level <= 5; level++)
            Check(WorldMapMath.TryBoundingBox(File.ReadAllBytes(Path.Combine(bin, "bridge" + level + ".bin")), 1536, 1024, 40, out boxes[level - 1]), "box " + level);
        foreach (PixelBox a in boxes)
        {
            foreach (PixelBox b in boxes)
            {
                float first = a.Width * BridgeRows.PictureScale(spots[0].Width, a.Width), second = b.Width * BridgeRows.PictureScale(spots[1].Width, b.Width);
                Check(Math.Abs(first - second) <= Math.Min(first, second) * tolerance, "widths of two levels " + first + " " + second);
            }
            foreach (BridgeSpot s in spots)
            {
                float scale = BridgeRows.PictureScale(s.Width, a.Width);
                Check(Near((a.Height * scale) / (a.Width * scale), (float)a.Height / a.Width, 0.0001f) && a.Height * scale < s.Width * shape, "shape kept, lower than its strip " + a.Width + "x" + a.Height);
            }
        }
        Check(spots[0].CenterY > spots[1].CenterY, "bridge 1 above bridge 2");
        Check(WorldMapMath.BridgeRow(rows, 2, H) == 960 && WorldMapMath.BridgeRow(rows, 99, H) == 2047 && WorldMapMath.BridgeRow(null, 0, H) == 400, "more bridges");
        Check(!WorldMapMath.TryFindRiver((x, y) => false, W, H, 400, 40, out _, out _), "no water");

        // The five bridge pictures: box, shape and size.
        for (int level = 1; level <= 5; level++)
        {
            byte[] alpha = File.ReadAllBytes(Path.Combine(bin, "bridge" + level + ".bin"));
            Check(WorldMapMath.TryBoundingBox(alpha, 1536, 1024, 40, out PixelBox box), "box " + level);
            float ratio = (float)box.Height / box.Width;
            Check(box.Width > 1300 && box.Width <= 1536 && box.Height > 90 && box.Height < 200 && ratio > 0.065f && ratio < 0.12f, "box size " + level + " " + box.Width + "x" + box.Height);
            foreach (var s in spots) Check(s.Width * ratio > 0.2f && s.Width * ratio < 0.8f, "bridge height on screen " + s.Width * ratio);
        }
        Check(!WorldMapMath.TryBoundingBox(new byte[16], 4, 4, 40, out _), "empty picture");

        // At the start (zoomed out a little) the view shows the house, the forest, both bridges and their builders.
        float[] cam = vec("cameraStart");
        float zoom = num("startZoom"), halfW = 500 / zoom, halfH = 281.25f / zoom;
        float left = cam[0] - halfW, right = cam[0] + halfW, top = cam[1] - halfH, bottom = cam[1] + halfH;
        float buttons = bottom - 140 / zoom;
        Console.WriteLine("view " + left + ".." + right + " x " + top + ".." + bottom + ", buttons from " + buttons);
        Func<float, float> px = x => x * Ppu + W / 2f, py = y => H / 2f - y * Ppu;
        float aspect = 240f / 1441f;
        for (int i = 0; i < 2; i++)
        {
            var s = spots[i];
            float h = s.BaseWidth * aspect * Ppu;
            float feet = py(s.CenterY) + h / 2 - 0.3f * h;
            float edge = Math.Min(banks.BankX(false, (int)feet + 5), banks.BankX(false, (int)feet - 10));
            float x = edge - new MapPaths().bridgeWorkGap * Ppu;
            Check(px(s.Left) > left && px(s.Left) + 150 < right, "landing of the bridge on the start screen " + i + " " + px(s.Left));
            Check(x - 45 > left && feet < buttons && feet - 98 > top, "builder on screen over the buttons " + i + " " + x + " " + feet);
            for (int dx = -30; dx <= 30; dx += 10) Check(!water((int)x + dx, (int)feet) && !water((int)x + dx, (int)feet - 8), "builder on land " + i + " " + dx);
            Console.WriteLine("builder " + (i + 1) + ": " + x + "," + feet);
        }

        // The forest.
        int from = cfg.IndexOf("forestTrees:"), to = cfg.IndexOf("treeWaterMargin");
        var trees = Regex.Matches(cfg.Substring(from, to - from), @"\{x: (-?\d+), y: (\d+)\}")
            .Cast<Match>().Select(m => new[] { float.Parse(m.Groups[1].Value), float.Parse(m.Groups[2].Value) }).ToArray();
        Check(trees.Length >= 8 && trees.Length <= 12, "8 to 12 trees " + trees.Length);
        var forest = new System.Collections.Generic.List<ForestSpot>();
        var wanted = trees.Select((t, i) => ForestMath.Variation(i, t[0], t[1])).ToList();
        float treeTall = num("treeHeight") * Ppu, edgeColumn = -W + num("forestLeftMargin") * W;
        float shift = ForestMath.ShiftToEdge(wanted, treeTall, edgeColumn);
        Check(shift > 500 && Near(wanted.Min(t => ForestMath.CrownLeft(t, treeTall)) - shift, edgeColumn, 0.01f), "forest at the left edge " + shift);
        Check(ForestMath.ShiftToEdge(new ForestSpot[0], treeTall, 0) == 0 && num("forestLeftMargin") == 0.04f, "no trees, no shift");
        for (int i = 0; i < trees.Length; i++)
        {
            int row = (int)trees[i][1];
            float bank = banks.LandX(false, row - 10, row + 5);
            var spot = ForestMath.Variation(i, ForestMath.AwayFromWater(trees[i][0] - shift, bank, num("treeWaterMargin")), row);
            forest.Add(spot);
            Check(bank - spot.X >= 60 && ForestMath.CrownLeft(spot, treeTall) >= edgeColumn - 0.01f, "tree on the map and far from the water " + i);
            Check(i == 0 || Near(spot.X - forest[0].X, trees[i][0] - trees[0][0], 0.01f), "distances between the trees stay " + i);
            Check(spot.Scale >= 0.85f && spot.Scale <= 1.15f && spot.Red > 0.8f && spot.Red <= 1 && spot.Green > 0.8f && spot.Blue > 0.8f, "variation " + i);
        }
        Check(forest.Select(f => f.Scale).Distinct().Count() > 5 && forest.Any(f => f.Flip) && forest.Any(f => !f.Flip), "they differ");
        // The house: as far from the water as before, but higher (never over the safe top of the start view).
        float wantedRow = num("houseRow");
        float houseX = banks.LandX(false, (int)wantedRow - 10, (int)wantedRow + 5) - num("houseBankGap") - num("houseShiftLeft") * W;
        Check(num("houseShiftLeft") == 0.13f && num("signBridgeGap") == 40, "house shift");
        float houseTall = (float)(num("houseHeightInBeavers") * SpriteSheetMath.BeaverHeight) * Ppu;
        float safeTop = num("houseSafeTop") * 2f * halfH / 1080f;
        float houseRow = BankLayout.HouseRow(wantedRow, num("houseShiftUp") * H, top, safeTop, houseTall);
        Check(Near(wantedRow - houseRow, num("houseShiftUp") * H, 0.01f) && houseRow - houseTall >= top + safeTop, "house higher, under the counter " + houseRow);
        Check(Near(num("houseShiftUp"), 0.065f) && num("signWaterMargin") == 60 && num("minZoom") == 0.4f, "new settings");
        Check(BankLayout.HouseRow(640, 500, 295, 60, 215) == 570 && BankLayout.HouseRow(640, 0, 295, 60, 215) == 640
              && BankLayout.HouseRow(500, 60, 295, 60, 215) == 500, "the safe top stops the house");
        int work = ForestMath.Nearest(forest, houseX, houseRow);
        Check(work == 0, "the working tree is the nearest " + work);
        Check(houseX - 119 > left && houseX + 119 < right && houseRow - 215 > top && houseRow < buttons, "house on the start screen " + houseX);
        for (int x = (int)houseX - 119; x <= houseX + 119; x += 5) Check(!water(x, (int)houseRow), "house on land");
        Village(bin, banks, spots, forest, houseX, houseRow, houseTall, cam, zoom);
        MapRoutes(banks, spots, forest, houseX, houseRow, houseTall, work);
        Animals(banks, spots, forest, houseX, houseRow);
        States();
        Labels(spots);
        Costs();
        var w0 = forest[work];
        Check(w0.X - 40 > left && w0.X < right && w0.Row - 260 > top && w0.Row < buttons, "working tree on screen " + w0.X);
        // Its beaver stands right of the trunk: no nearer tree hides it (crown about 268 x 260 px).
        float bx = w0.X + 45, by = w0.Row + 15;
        for (int i = 1; i < forest.Count; i++)
        {
            var f = forest[i];
            bool hides = f.Row > by && Math.Abs(bx - f.X) < 134 * f.Scale + 25 && f.Row - 260 * f.Scale < by - 20;
            Check(!hides, "beaver not hidden by tree " + i);
        }
        Console.WriteLine("house " + houseX + "," + houseRow + ", working tree " + w0.X + "," + w0.Row);
    }

    // The signs on the left bank, and the distances between the house, the signs, the trees and the water.
    static void Village(string bin, RiverBanks banks, List<BridgeSpot> spots, List<ForestSpot> forest,
                        float houseX, float houseRow, float houseTall, float[] cam, float zoom)
    {
        // The pictures of the house and the tree.
        int[] size = File.ReadAllText(Path.Combine(bin, "house_closed.size")).Split(' ').Select(int.Parse).ToArray();
        Check(SpriteCuts.TryBox(File.ReadAllBytes(Path.Combine(bin, "house_closed.bin")), size[0], size[1], 0, size[0], 40, out PixelBox hb), "house box");
        Check(Near((float)hb.Width / hb.Height, BankLayout.HouseAspect, 0.01f), "house shape " + hb.Width + "x" + hb.Height);
        var house = BankLayout.House(houseX, houseRow, houseTall);
        size = File.ReadAllText(Path.Combine(bin, "tree.size")).Split(' ').Select(int.Parse).ToArray();
        byte[] alpha = File.ReadAllBytes(Path.Combine(bin, "tree.bin"));
        Check(SpriteCuts.TryBox(alpha, size[0], size[1], 0, size[0], 40, out PixelBox tb), "tree box");
        float foot = (SpriteCuts.BaseX(alpha, size[0], tb, 128, 0.05f) - tb.X) / tb.Width;
        var crowns = forest.Select(f =>
        {
            float tall = num("treeHeight") * Ppu * f.Scale, wide = tall * tb.Width / tb.Height, pivot = f.Flip ? 1f - foot : foot;
            return new MapRect(f.X - wide * pivot, f.Row - tall, f.X + wide * (1f - pivot), f.Row);
        }).ToList();

        float aspect = 240f / 1441f;
        var decks = spots.Select(s =>
        {
            float x = s.Left * Ppu + W / 2f, row = H / 2f - s.CenterY * Ppu, h = s.BaseWidth * aspect * Ppu;
            return new MapRect(x, row - h / 2f, x + s.Width * Ppu, row + h / 2f);
        }).ToList();

        float signTall = 1.3f * num("signScale") * Ppu, signWide = signTall * 1230f / 1100f, margin = num("signWaterMargin");
        Func<int, int, float> land = (a, b) => banks.LandX(false, a, b);
        Func<int, float> bank = row => banks.BankX(false, row);
        float bridgeGap = num("signBridgeGap");
        var signs = BankLayout.Signs(land, decks, house, signWide, signTall, margin, bridgeGap);
        float gap = signWide * BankLayout.SignGap;
        for (int i = 0; i < signs.Count; i++)
        {
            MapRect s = signs[i];
            Check(Near(s.Width, signWide, 0.01f) && Near(s.Height, signTall, 0.01f), "sign size " + i);
            // Water: every row of the sign, measured from the bank line.
            for (int row = (int)s.Top; row <= (int)Math.Ceiling(s.Bottom); row++)
                Check(banks.BankX(false, row) - s.Right >= margin - 0.01f, "sign " + i + " from the water at row " + row);
            Check(!s.Near(house, gap - 0.01f), "sign " + i + " away from the house");
            for (int t = 0; t < crowns.Count; t++) Check(!s.Near(crowns[t], gap), "sign " + i + " away from tree " + t);
            for (int b = 0; b < decks.Count; b++) Check(!s.Near(decks[b], 0f), "sign " + i + " not over bridge " + b);
            // Right beside the landing: the post at the ground line of the ramp, the gap to the bridge (or more, for the water).
            float ground = (decks[i].Top + decks[i].Bottom) / 2 + decks[i].Height * BridgeRows.Ground;
            Check(Near(s.Bottom, ground, 0.01f), "sign " + i + " at the row of its bridge " + s.Bottom + " " + ground);
            Check(decks[i].Left - s.Right >= bridgeGap - 0.01f && decks[i].Left - s.Right <= bridgeGap + 10, "sign " + i + " beside its ramp " + (decks[i].Left - s.Right));
        }
        Check(!signs[0].Near(signs[1], gap), "signs apart");

        // Beside that: off the house and on land. The signs are never scaled, so this holds at every zoom.
        for (int i = 0; i < signs.Count; i++)
        {
            Check(!signs[i].Near(house, 0f), "sign " + i + " off the house");
            bool dry = true;
            for (int row = (int)signs[i].Top; row <= (int)Math.Ceiling(signs[i].Bottom); row++) dry &= signs[i].Right <= bank(row);
            Check(dry, "sign " + i + " on land");
        }

        // House and trees: apart by the same part of a tree as before, also at the trunk.
        for (int t = 0; t < crowns.Count; t++)
            Check(!house.Near(crowns[t], num("minTreeHouseGap") * crowns[t].Width), "house away from tree " + t);
        // Between the trees nothing changed: all moved by the same way (none had to give way to the water).
        for (int t = 0; t < forest.Count; t++)
            Check(forest[t].X - banks.LandX(false, (int)forest[t].Row - 10, (int)forest[t].Row + 5) <= -num("treeWaterMargin"), "tree " + t + " on land");

        // The start view on a 16:9 screen and on a long phone: signs whole on the screen, not under the buttons,
        // the house under the resource counter, some of the forest in sight.
        foreach (int[] screen in new[] { new[] { 1920, 1080 }, new[] { 2688, 1242 } })
        {
            float halfH = SpriteSheetMath.OrthographicSize(screen[0], screen[1]) * Ppu / zoom, halfW = halfH * screen[0] / screen[1];
            var view = new MapRect(cam[0] - halfW, cam[1] - halfH, cam[0] + halfW, cam[1] + halfH);
            float unit = 2f * halfH / (float)(screen[1] / Math.Sqrt(screen[0] / 1920.0 * (screen[1] / 1080.0)));
            var buttons = new[] { 60f, 370f, 680f }.Select(x => new MapRect(view.Left + x * unit, view.Bottom - 155 * unit, view.Left + (x + 280) * unit, view.Bottom - 45 * unit)).ToArray();
            foreach (MapRect s in signs)
                Check(s.Left > view.Left && s.Right < view.Right && s.Top > view.Top && s.Bottom < view.Bottom && !buttons.Any(b => s.Near(b, 0f)),
                      "sign on the start screen " + screen[0] + " " + s.Left + ".." + s.Right);
            Check(signs.All(s => s.Top >= view.Top + 80 * unit), "signs under the counter row " + screen[0]);
            Check(house.Left > view.Left && house.Right < view.Right && house.Top >= view.Top + 80 * unit, "house under the counter " + screen[0]);
            // The test panel: 300 wide and 10 from the right edge, in the middle.
            foreach (MapRect s in signs)
                Check(s.Right <= view.Right - 310 * unit, "sign beside the test panel " + screen[0]);
            Check(crowns.Count(t => t.Near(view, 0f)) >= 3, "forest in sight " + screen[0]);
        }
        for (int i = 0; i < signs.Count; i++)
            Console.WriteLine("sign " + (i + 1) + ": " + (int)signs[i].Left + ".." + (int)signs[i].Right + " x " + (int)signs[i].Top + ".." + (int)signs[i].Bottom);
    }

    // Animals: from the land beyond the end of a bridge, over it, and on over the land.
    static void Animals(RiverBanks banks, List<BridgeSpot> spots, List<ForestSpot> forest, float houseX, float houseRow)
    {
        var settings = new AnimalSettings();
        Check(settings.animalEdgeMargin == 20 && settings.maxOnMap == 6 && settings.animalFadeSeconds == 0.5f, "animal settings");
        foreach (string line in new[] { "animalEdgeMargin: 20", "maxOnMap: 6", "animalFadeSeconds: 0.5" })
            Check(cfg.Contains(line), "asset " + line);
        var nav = new NavMap((x, row) => x > banks.BankX(false, (int)row) && x < banks.BankX(true, (int)row));
        float aspect = 240f / 1441f;
        nav.Obstacles.Add(new NavObstacle { Name = "the house", X = houseX, Y = houseRow - 35, HalfWidth = 100, HalfHeight = 35 });
        foreach (var f in forest) nav.Obstacles.Add(new NavObstacle { Name = "a tree trunk", X = f.X, Y = f.Row, HalfWidth = 22, HalfHeight = 13, Ellipse = true });
        var ends = spots.Select(s =>
        {
            float row = H / 2f - s.CenterY * Ppu, h = s.BaseWidth * aspect * Ppu;
            nav.AddDeck(s.Left * Ppu + W / 2f, row - h / 2, s.Right * Ppu + W / 2f, row + h / 2);
            return new[] { new NavPoint(s.Left * Ppu + W / 2f, row), new NavPoint(s.Right * Ppu + W / 2f, row) };
        }).ToList();

        float gap = num("treeWaterMargin"), rows = WorldMapMath.Rows * H;
        float fadeRows = settings.walkSpeed * settings.animalFadeSeconds * Ppu;
        float tall = (float)(AnimalMath.HeightInBeavers(settings, AnimalKind.Hare) * SpriteSheetMath.BeaverHeight) * Ppu;
        var walk = NavMap.NearWater((x, row) => x > banks.BankX(false, (int)row) && x < banks.BankX(true, (int)row), gap, nav.Margin, 8f);
        walk.Obstacles.AddRange(nav.Obstacles);
        var durations = new List<float>();
        for (int i = 0; i < ends.Count; i++)
        {
            int direction = i == 0 ? -1 : 1;
            float edge = AnimalMath.EdgeRow(direction, rows, tall, settings.animalEdgeMargin, fadeRows);
            Check(direction < 0 ? edge == -(20 + fadeRows) : edge > rows + tall + 20, "beyond the edge " + edge);
            var sides = new List<List<NavPoint>>();
            foreach (bool right in new[] { false, true })
            {
                NavPoint end = ends[i][right ? 1 : 0];
                var way = AnimalMath.ToEdge(walk, row => banks.BankX(right, (int)row), end, right, gap, direction, edge);
                sides.Add(way);
                NavPoint last = way[way.Count - 1];
                Check(way[0].X == end.X && way[0].Y == end.Y && Near(last.Y, edge, 0.01f), "from the bridge to the edge " + i + " " + right + " " + last.Y);
                for (int k = 1; k < way.Count; k++)
                    for (float t = 0; t <= 1.001f; t += 0.1f)
                    {
                        float x = way[k - 1].X + (way[k].X - way[k - 1].X) * t, row = way[k - 1].Y + (way[k].Y - way[k - 1].Y) * t;
                        Check(nav.Trouble(x, row) == null, "way " + i + " " + right + " " + nav.Trouble(x, row) + " at " + x + "," + row);
                        float off = right ? x - banks.BankX(true, (int)row) : banks.BankX(false, (int)row) - x;
                        if (k > 1) Check(off >= gap - 0.5f, "far from the water " + i + " " + right + " " + off + " at " + row);
                    }
            }
            // Something in the way: it goes around and on to the edge.
            {
                var blocked = NavMap.NearWater((x, row) => x > banks.BankX(false, (int)row) && x < banks.BankX(true, (int)row), gap, nav.Margin, 8f);
                NavPoint end = ends[i][0];
                float row = end.Y + direction * 150;
                var rock = new NavObstacle { Name = "a rock", X = banks.BankX(false, (int)row) - gap - 6, Y = row, HalfWidth = 30, HalfHeight = 20 };
                blocked.Obstacles.Add(rock);
                var way = AnimalMath.ToEdge(blocked, r => banks.BankX(false, (int)r), end, false, gap, direction, edge);
                bool clear = true;
                for (int k = 2; k < way.Count; k++) clear &= blocked.Clear(way[k - 1], way[k]);
                Check(clear && Near(way[way.Count - 1].Y, edge, 0.01f), "around the rock " + i);
            }

            // The whole walk in world units, from the middle of the bridge.
            var s = spots[i];
            float height = s.BaseWidth * aspect, middle = H / 2f - s.CenterY * Ppu;
            var xs = new List<float>();
            var ys = new List<float>();
            foreach (NavPoint p in Enumerable.Reverse(sides[1]).Take(sides[1].Count - 1)) { xs.Add((p.X - W / 2f) / Ppu - s.CenterX); ys.Add((middle - p.Y) / Ppu); }
            int from = xs.Count;
            for (int k = 0; k <= 48; k++) { xs.Add((0.5f - k / 48f) * s.Width); ys.Add(height * (0.3f * BridgeDeck.Rise(new BridgeRamp(0.15f), 1f - k / 48f) - BridgeRows.Ground)); }
            int to = xs.Count - 1;
            foreach (NavPoint p in sides[0].Skip(1)) { xs.Add((p.X - W / 2f) / Ppu - s.CenterX); ys.Add((middle - p.Y) / Ppu); }
            var path = new AnimalPath(xs, ys, from, to);
            float total = path.Length / settings.walkSpeed + settings.paySeconds;
            Check(Near(path.PayAt, (path.DeckStart + path.DeckEnd) / 2, 0.1f) && path.DeckStart >= 2.4f && path.Length - path.DeckEnd >= 2.4f, "pays in the middle " + i);
            durations.Add(path.Length / settings.walkSpeed + settings.paySeconds);
            Unseen(settings, path, s, tall / Ppu, i);

            AnimalStep first = AnimalMath.At(settings, path, 0f), end0 = AnimalMath.At(settings, path, total);
            Check(first.Alpha == 0f && !first.OnBridge && !first.Done && first.X > s.Width / 2 - 1.5f && end0.Done && end0.Alpha == 0f && !end0.OnBridge, "appears and goes on land " + i);
            Check(Near(AnimalMath.At(settings, path, 0.25f).Alpha, 0.5f) && AnimalMath.At(settings, path, 0.5f).Alpha == 1f && Near(AnimalMath.At(settings, path, total - 0.25f).Alpha, 0.5f), "fades " + i);
            AnimalStep before = first;
            bool solid = true, smooth = true, paid = false, left = true, onBridge = false;
            for (float t = 0.02f; t < total; t += 0.02f)
            {
                AnimalStep step = AnimalMath.At(settings, path, t);
                if (step.OnBridge) { solid &= step.Alpha == 1f; onBridge = true; }
                smooth &= Math.Abs(step.X - before.X) <= 0.031f && Math.Abs(step.Y - before.Y) <= 0.031f && step.Distance >= before.Distance;
                if (step.Paying) { paid = true; left &= step.Cell == AnimalMath.PayCell && Math.Abs(step.X) < 0.2f; }
                before = step;
            }
            Check(onBridge && solid, "never appears or vanishes on the bridge or a ramp " + i);
            Check(smooth, "no jumps " + i);
            Check(paid && left, "stops to pay " + i);
        }

        // Every crossing is still shown: at the shortest time between two tolls the walks do not pile up over
        // the limits, so their number in an hour (and the toll) is what it was.
        float shortest = BridgeDefaults.Levels().Min(l => l.tollIntervalSeconds);
        var atOnce = durations.Select(d => (int)Math.Ceiling(d / shortest)).ToList();
        Check(atOnce.All(n => n <= AnimalMath.MaxPerBridge) && atOnce.Sum() <= settings.maxOnMap,
              "walks " + string.Join(" ", durations.Select(d => d.ToString("0.0"))) + " s, at once " + string.Join(" ", atOnce));
        Check(AnimalMath.MayAppear(2, 5, 6) && !AnimalMath.MayAppear(4, 4, 6) && !AnimalMath.MayAppear(1, 6, 6), "limits");
        Console.WriteLine("animal walks: " + string.Join(" ", durations.Select(d => d.ToString("0.0"))) + " s");
    }

    // While it appears or vanishes an animal is never in the view: at any zoom, with the camera pushed to any side.
    static void Unseen(AnimalSettings settings, AnimalPath path, BridgeSpot s, float tall, int bridge)
    {
        float total = path.Length / settings.walkSpeed + settings.paySeconds, wide = tall * 1.5f;
        var faded = new List<AnimalStep>();
        for (float t = 0; t <= settings.animalFadeSeconds + 0.001f; t += 0.02f)
        {
            faded.Add(AnimalMath.At(settings, path, t));
            faded.Add(AnimalMath.At(settings, path, total - t));
        }
        faded.RemoveAll(f => f.Alpha >= 0.999f);
        Check(faded.Count > 20, "it fades " + bridge);
        WorldMapMath.Bounds(W, H, Ppu, out float minX, out float maxX, out float minY, out float maxY);
        foreach (int[] screen in new[] { new[] { 2688, 1242 }, new[] { 1920, 1080 }, new[] { 2048, 1536 } })
        {
            foreach (float zoom in new[] { num("minZoom"), num("startZoom"), num("maxZoom") })
            {
                float half = SpriteSheetMath.OrthographicSize(screen[0], screen[1]);
                float z = ZoomMath.Smallest(zoom, half * screen[0] / screen[1], half, maxX - minX, maxY - minY);
                float halfH = half / z, halfW = halfH * screen[0] / screen[1];
                foreach (float toX in new[] { -1000f, 0f, 1000f })
                {
                    foreach (float toY in new[] { -1000f, 1000f, s.CenterY })
                    {
                        var camera = new PanCamera { X = toX, Y = toY };
                        camera.SetBounds(minX, maxX, minY, maxY, halfW, halfH);
                        var view = new ScreenBox(camera.X - halfW, camera.Y - halfH, 2 * halfW, 2 * halfH);
                        bool unseen = true;
                        foreach (AnimalStep f in faded)
                            unseen &= !new ScreenBox(s.CenterX + f.X - wide / 2, s.CenterY + f.Y, wide, tall * AnimalMath.PoseRoom).Overlaps(view);
                        Check(unseen, "appears and vanishes out of view " + bridge + " zoom " + zoom + " camera " + camera.X + "," + camera.Y);
                    }
                }
            }
        }
    }

    // What a bridge shows and what a tap opens, from new to the highest level.
    static void States()
    {
        var levels = BridgeDefaults.Levels();
        for (int level = 0; level <= levels.Count; level++)
        {
            var data = new BridgeData { level = level };
            bool hasNext = BridgeLogic.NextLevel(levels, data) != null;
            BridgePhase phase = data.Phase;
            Check(BridgeUi.SignShown(phase) == (level == 0), "sign only before it is built " + level);
            Check(BridgeUi.DeckTappable(phase) == (level > 0) && BridgeUi.SignShown(phase) != BridgeUi.DeckTappable(phase), "one place to tap " + level);
            Check(!BridgeUi.LabelShown(phase) && BridgeUi.LabelKey(phase, level) == null, "no label " + level);
            Check(BridgeUi.Window(phase, level, hasNext) == (level == 0 ? BridgeWindow.Build : level < levels.Count ? BridgeWindow.Upgrade : BridgeWindow.Max), "window " + level);
            if (!hasNext) continue;
            data.targetLevel = level + 1;
            phase = data.Phase;
            Check(phase == BridgePhase.Building && !BridgeUi.SignShown(phase), "the sign goes when the construction starts " + level);
            Check(BridgeUi.LabelShown(phase) && BridgeUi.DeckTappable(phase), "label and bridge while built " + level);
            Check(BridgeUi.LabelKey(phase, level) == (level == 0 ? "sign.building" : "sign.upgrading") && Texts.Get(BridgeUi.LabelKey(phase, level)).Length > 0, "label text " + level);
            Check(BridgeUi.Window(phase, level, hasNext) == BridgeWindow.Boost, "boost window " + level);
        }
        Check(BridgeUi.InBand(0, 0, -2, 2, -0.5f, 1, 0.1f) && BridgeUi.InBand(2, 0.6f, -2, 2, -0.5f, 1, 0.1f), "in the band");
        Check(!BridgeUi.InBand(2.05f, 0, -2, 2, -0.5f, 1, 0.1f) && !BridgeUi.InBand(0, 0.7f, -2, 2, -0.5f, 1, 0.1f) && !BridgeUi.InBand(0, -0.7f, -2, 2, -0.5f, 1, 0.1f), "beside the band");
    }

    // The labels of the bridges at every zoom: their size, and that they never meet each other.
    static void Labels(List<BridgeSpot> spots)
    {
        float min = num("minWorldLabelPixels"), start = num("startZoom");
        Check(min == 14, "smallest label");
        int letters = Math.Max(Texts.Get("sign.upgrading").Length, "1:00:00".Length);
        float deck = spots[0].Width * 240f / 1441f;
        bool hidden = false;
        // Phones, a full HD screen and two small windows.
        foreach (int[] screen in new[] { new[] { 2688, 1242 }, new[] { 1920, 1080 }, new[] { 1280, 720 }, new[] { 800, 450 } })
        {
            float basePixels = 12f / 48f * Readability.PixelsPerUnit(screen[0], screen[1], 1f), last = 0f;
            for (float z = num("minZoom"); z <= num("maxZoom") + 0.001f; z += 0.01f)
            {
                WorldLabelSize size = WorldLabel.At(z, start, basePixels, min);
                Check(size.Pixels >= min - 0.001f && size.Pixels <= Math.Max(min, basePixels) + 0.001f, "label pixels " + z + " " + size.Pixels);
                Check(Near(size.Pixels, basePixels * size.Scale * z, 0.01f), "scale gives the pixels " + z);
                Check(size.Word == (basePixels * Math.Min(1f, z / start) >= min), "word only while big enough " + z);
                if (size.Word && z <= start) Check(Near(size.Scale, 1f / start, 0.0001f), "shrinks with the map " + z);
                if (size.Word && z >= start) Check(Near(size.Pixels, basePixels, 0.01f), "as at the start zoom when closer " + z);
                if (size.Word)
                {
                    Check(size.Pixels >= last - 0.001f, "never bigger when farther out " + z);
                    last = size.Pixels;
                }
                hidden |= !size.Word;

                float font = 12f / 48f * size.Scale;
                var boxes = spots.Select(s => WorldLabel.Box(s.CenterX, s.CenterY, deck, size.Word, font, size.Word ? letters : 7)).ToArray();
                Check(!boxes[0].Overlaps(boxes[1]), "labels apart " + screen[0] + " zoom " + z);
                // Nor over the other bridge, where its time stands when its word is gone.
                for (int i = 0; i < 2; i++)
                {
                    var other = spots[1 - i];
                    Check(!boxes[i].Overlaps(new ScreenBox(other.CenterX - other.Width / 2, other.CenterY - deck / 2, other.Width, deck)),
                          "label " + i + " off the other bridge " + screen[0] + " zoom " + z);
                }
            }
        }
        Check(hidden, "the word goes on a small screen far out");
        Check(!WorldLabel.At(0.3f, start, 24f, min).Word && WorldLabel.At(0.57f, start, 24f, min).Word, "the word at 720p");
    }

    // "have / need" in the windows with costs, and the amount of the storage.
    static void Costs()
    {
        Check(CostText.HaveNeed(460, 120) == "460 / 120", "enough");
        Check(CostText.HaveNeed(120, 120) == "120 / 120", "just enough");
        Check(CostText.HaveNeed(100, 120) == "<color=#C0261A>100 / 120</color>", "too little is red");
        Check(CostText.HaveNeed(0, 1, "#FF7B6B") == "<color=#FF7B6B>0 / 1</color>", "another red");
        Check(CostText.Line(ResourceType.Wood, 460, 120) == "Wood: 460 / 120", "line");
        Check(Texts.Get("bridge.cost", CostText.HaveNeed(5, 10)).Contains("Wood: <color=#C0261A>5 / 10"), "bridge cost");
        Check(CostText.Amount(460, 0) == "460" && CostText.Amount(460, 500) == "460 / 500", "amount and a later limit");
        Check(Texts.Get("storage.button") == "Storage" && Texts.Get("storage.title") == "Storage", "storage texts");

        var sources = new ResourceSources();
        var rates = new MarketRates(new GameBalanceData().tradeValues, 0);
        var wallet = new ResourceWallet();
        wallet.Set(ResourceType.Wood, 460);
        Func<ResourceType?, ResourceType?, double, string> status = (give, get, amount) => MarketLogic.StatusText(wallet, rates, give, get, sources, amount);
        Check(status(null, null, 1) == Texts.Get("market.chooseGive"), "choose first");
        for (int i = 1; i < ResourceWallet.TypeCount; i++)
        {
            var type = (ResourceType)i;
            if (!MarketLogic.IsPair(rates, ResourceType.Wood, type, sources)) continue;
            double least = MarketLogic.MinAmount(rates, ResourceType.Wood, type);
            string ok = status(ResourceType.Wood, type, least);
            Check(ok.Contains("→") && ok.EndsWith("\n" + "Wood: 460 / " + NumberFormatter.Format(least)), "trade and have / need " + ok);
            wallet.Set(ResourceType.Wood, 0);
            Check(status(ResourceType.Wood, type, 1).EndsWith("Wood: <color=#C0261A>0 / " + NumberFormatter.Format(least) + "</color>"), "nothing to give");
            wallet.Set(ResourceType.Wood, 460);
        }
    }

    static void DustOnlyWhileBuilding()
    {
        var gate = new DustGate();
        Check(!gate.On, "no dust at the start");
        gate.Hit();
        Check(!gate.On, "a hit with no builder there makes no dust");
        gate.Builders(true);
        Check(!gate.On, "no dust before the first hit");
        gate.Hit();
        Check(gate.On, "dust from the first hit");
        gate.Builders(true);
        gate.Hit();
        Check(gate.On, "dust goes on while somebody builds");
        gate.Builders(false);
        Check(!gate.On, "no dust when the last builder has left");
        gate.Builders(true);
        Check(!gate.On, "the next construction waits for its own first hit");
        gate.Hit();
        Check(gate.On, "and then has dust");
    }

    static void Dust()
    {
        var s = new DustSettings();
        float rate = -1, alpha = -1, size = -1;
        bool rising = true;
        for (int i = 0; i <= 100; i++)
        {
            float p = i / 100f;
            float r = DustMath.Rate(s, p, true), a = DustMath.Alpha(s, p), z = DustMath.Size(s, p);
            rising &= r >= rate && a >= alpha && z >= size;
            rate = r; alpha = a; size = z;
        }
        Check(rising && Near(DustMath.Rate(s, 0, true), s.startRate * 1.8f) && Near(DustMath.Rate(s, 1, true), s.endRate * 1.8f), "dust grows with progress");
        Check(DustMath.Rate(s, 0, true) > 0 && DustMath.Rate(s, 0.5f, false) == 0 && DustMath.Rate(s, 1, false) == 0, "no new dust when done");
        Check(Near(DustMath.Alpha(s, 7), 1) && DustMath.Alpha(s, -1) == DustMath.Alpha(s, 0) && DustMath.Alpha(s, float.NaN) == DustMath.Alpha(s, 0), "progress is kept in range");
        Check(DustMath.Rate(s, 1, true) * s.lifetime >= DustMath.MaxPuffs(s) - 1 && DustMath.MaxPuffs(s) == 44 && s.settleSeconds == 1.5f, "pool is full at the end");
        var thin = new DustSettings { dustDensityMultiplier = 1, dustSizeMultiplier = 1 };
        Check(s.dustDensityMultiplier == 1.8f && s.dustSizeMultiplier == 1.2f && DustMath.MaxPuffs(thin) == 24, "denser and bigger settings");
        Check(DustMath.Alpha(s, 0) > DustMath.Alpha(thin, 0) + 0.15f && Near(DustMath.Alpha(thin, 0), s.startAlpha) && DustMath.Alpha(s, 1) <= 1f, "less see-through");
        Check(Near(DustMath.Size(s, 0.5f), DustMath.Size(thin, 0.5f) * 1.2f) && s.riseSpeed > 0 && s.driftSpeed > 0 && s.fallSpeed < s.riseSpeed, "bigger, goes up and to the right");
        DustOnlyWhileBuilding();
        Check(DustMath.SettleFade(0, 1.5f) == 1 && Near(DustMath.SettleFade(0.75f, 1.5f), 0.5f) && DustMath.SettleFade(1.5f, 1.5f) == 0 && DustMath.SettleFade(9, 1.5f) == 0 && DustMath.SettleFade(0, 0) == 0, "settles to nothing");
        Check(DustMath.LifeAlpha(0) > 0 && DustMath.LifeAlpha(0.4f) == 1 && DustMath.LifeAlpha(0.99f) < 0.1f && DustMath.LifeAlpha(1) == 0 && DustMath.LifeScale(1) > DustMath.LifeScale(0), "one puff");
    }

    static void Levels(string asset)
    {
        var levels = BridgeDefaults.Levels();
        Check(levels.Count == 5, "five levels");
        Check(levels[3].woodCost == 500 && levels[3].buildSeconds == 1800 && levels[3].maxBuilders == 5 && levels[3].xpReward == 120 && levels[3].tollIntervalSeconds == 15, "level 4");
        Check(levels[4].woodCost == 1200 && levels[4].buildSeconds == 3600 && levels[4].maxBuilders == 5 && levels[4].xpReward == 200 && levels[4].tollIntervalSeconds == 12, "level 5");
        Func<BridgeLevel, string> guests = l => string.Join(",", l.guests.Select(g => g.animal + g.resource + g.amount));
        Check(guests(levels[3]) == guests(levels[2]) && guests(levels[4]) == guests(levels[2]), "same guests as level 3");
        var decks = Regex.Matches(File.ReadAllText(asset), @"deckHeight: ([\d.]+)").Cast<Match>().Select(m => m.Groups[1].Value);
        Check(decks.SequenceEqual(new[] { "96", "84", "42", "44", "72" }), "deck heights in the asset");
        Check(!File.ReadAllText(asset).Contains("walkLine"), "one setting for the walking height");

        // Saves with level 4 and 5 (and an upgrade from 4 to 5 under way).
        foreach (int level in new[] { 4, 5 })
        {
            var data = new SaveData { wood = 5000, lastSavedUtc = 5, beavers = new List<Beaver>() };
            data.bridges.Add(new BridgeData { level = level, xpLevel = level, lastCrossingUtc = 100 });
            data.bridges.Add(new BridgeData { level = level - 1, targetLevel = level, xpLevel = level - 1, builderIds = new List<int> { 1 }, buildStartUtc = 100, buildTotalSeconds = 1800, buildEndUtc = 1900 });
            string json = SaveCodec.ToJson(data);
            Check(SaveCodec.TryParse(json, out SaveData back, out string e) && back.version == SaveData.CurrentVersion && back.bridges[0].level == level && back.bridges[1].targetLevel == level && SaveCodec.ToJson(back) == json, "save level " + level + " " + e);
            var beavers = TripLogic.CreateNew(5, 10);
            var one = back.bridges[0];
            BridgeLogic.Reconcile(one, beavers, levels);
            Check(one.level == level && BridgeLogic.ForLevel(levels, level) == levels[level - 1], "level kept " + level);
            Check((BridgeLogic.NextLevel(levels, one) == null) == (level == 5), "next level after " + level);
            var two = back.bridges[1];
            BridgeLogic.Reconcile(two, beavers, levels);
            BridgeLogic.Advance(two, 1900, levels, 8, beavers);
            Check(two.level == level && two.Phase == BridgePhase.Built && beavers.FreeCount == 5, "finishes level " + level);
        }
    }

    // The beavers of the main map walk the graph of GameBalance.mapPaths: the NavMap of the game rebuilt here (water, trunks, house, Great Lodge, signs, bridge posts, decks) and a way from the door of the
    // Great Lodge to every goal and back (plots of the data, signs of the sources, bridges, the tree) that must be found on the graph, never on the reserve.
    static void MapRoutes(RiverBanks banks, List<BridgeSpot> spots, List<ForestSpot> forest, float houseX, float houseRow, float houseTall, int workTree)
    {
        // The width of the Great Lodge picture and the place of its door change with the stage: the ways are looked for with several of them.
        foreach (float half in new[] { 70f, 95f, 120f, 145f, 170f, 190f })
            foreach (float doorDx in new[] { -0.68f, -0.55f, -0.35f, -0.1f })
                MapRoutes(banks, spots, forest, houseX, houseRow, houseTall, workTree, half, doorDx);
    }

    static void MapRoutes(RiverBanks banks, List<BridgeSpot> spots, List<ForestSpot> forest, float houseX, float houseRow, float houseTall, int workTree, float LodgeHalfWidth, float doorDx)
    {
        MapPaths data = new MapPaths();
        Func<float, float, bool> water = (x, row) => { int r = (int)Math.Round(row); return x > banks.BankX(false, r) && x < banks.BankX(true, r); };
        var nav = new NavMap(water) { Margin = num("obstacleMargin"), Cell = num("navCell") };
        nav.Obstacles.Add(new NavObstacle { Name = "the house", X = houseX, Y = houseRow - num("houseFootprintDepth") * 0.5f, HalfWidth = num("houseFootprintWidth") * 0.5f, HalfHeight = num("houseFootprintDepth") * 0.5f });
        for (int i = 0; i < forest.Count; i++)
        {
            float radius = num("treeTrunkRadius") * (i == workTree ? 1f : forest[i].Scale);
            nav.Obstacles.Add(new NavObstacle { Name = "a tree trunk", X = forest[i].X, Y = forest[i].Row, HalfWidth = radius, HalfHeight = radius * 0.6f, Ellipse = true });
        }
        float footX = vecOf("greatLodgeFoot")[0], footRow = vecOf("greatLodgeFoot")[1];
        nav.Obstacles.Add(new NavObstacle { Name = "the Great Lodge", X = footX, Y = footRow - num("houseFootprintDepth") * 0.5f, HalfWidth = LodgeHalfWidth, HalfHeight = num("houseFootprintDepth") * 0.5f });
        float aspect = 240f / 1441f;
        var decks = spots.Select(sp =>
        {
            float x = sp.Left * Ppu + W / 2f, row = H / 2f - sp.CenterY * Ppu, h = sp.BaseWidth * aspect * Ppu;
            return new MapRect(x, row - h / 2f, x + sp.Width * Ppu, row + h / 2f);
        }).ToList();
        foreach (MapRect d in decks) nav.AddDeck(d.Left, d.Top, d.Right, d.Bottom);
        float signTall = 1.3f * num("signScale") * Ppu, signWide = signTall * 1230f / 1100f;
        MapRect house = BankLayout.House(houseX, houseRow, houseTall);
        var signs = BankLayout.Signs((a, b) => banks.LandX(false, a, b), decks, house, signWide, signTall, num("signWaterMargin"), num("signBridgeGap"));
        foreach (MapRect sg in signs) nav.Obstacles.Add(new NavObstacle { Name = "a sign post", X = (sg.Left + sg.Right) * 0.5f, Y = sg.Bottom - num("signPostDepth") * 0.5f, HalfWidth = num("signPostWidth") * 0.5f, HalfHeight = num("signPostDepth") * 0.5f });
        var goals = new List<KeyValuePair<string, NavPoint>>();
        foreach (PlotDef pd in VillageDefaults.Plots())
        {
            nav.Obstacles.Add(new NavObstacle { Name = "a plot sign", X = pd.x, Y = pd.row - num("signPostDepth") * 0.5f, HalfWidth = num("signPostWidth") * 0.5f, HalfHeight = num("signPostDepth") * 0.5f });
            goals.Add(new KeyValuePair<string, NavPoint>("plot " + pd.id, new NavPoint(pd.x, pd.row + data.workPointGap * Ppu)));
        }
        foreach (SourceDef sd in VillageDefaults.Sources())
        {
            if (sd.id == "clay_pit") // no sign; the work point is left of the pit (VillageVisuals.SourceWorkPoint)
            {
                goals.Add(new KeyValuePair<string, NavPoint>("source " + sd.id, new NavPoint(sd.x - (num("clayPitWidth") * 0.5f + 0.25f) * Ppu, sd.row - 0.1f * Ppu)));
                continue;
            }
            nav.Obstacles.Add(new NavObstacle { Name = "a sign of a source", X = sd.x, Y = sd.row - num("signPostDepth") * 0.5f, HalfWidth = num("signPostWidth") * 0.5f, HalfHeight = num("signPostDepth") * 0.5f });
            goals.Add(new KeyValuePair<string, NavPoint>("source " + sd.id, new NavPoint(sd.x, sd.row + data.workPointGap * Ppu)));
        }
        // The clay pit (as VillageVisuals.BuildClayPit): whole on dry land, half in J10 and half in K10.
        SourceDef clay = VillageDefaults.Sources().First(q => q.id == "clay_pit");
        float pitWide = num("clayPitWidth"), pitX = clay.x, pitRow = clay.row;
        Check((pitX - W / 2f) / Ppu == -4f && (H / 2f - pitRow) / Ppu == -13.5f, "the clay pit stands on the border of J10 and K10");
        for (int row = (int)pitRow - 105; row <= pitRow; row += 5) Check(pitX + pitWide * 0.5f * Ppu + 50f < banks.BankX(false, row), "the clay pit keeps half a unit from the water at row " + row);
        nav.Obstacles.Add(new NavObstacle { Name = "the clay pit", X = pitX, Y = pitRow - 0.25f * Ppu, HalfWidth = pitWide * 0.42f * Ppu, HalfHeight = 0.2f * Ppu });
        RiverSides(banks, Path.Combine(Path.GetDirectoryName(configFile), "..", "Data", "GameBalance.asset"));
        ClayPath(data, new LodgePoint((pitX - pitWide * 0.5f * Ppu - W / 2f) / Ppu, (H / 2f - pitRow) / Ppu));
        Column();
        for (int i = 0; i < spots.Count; i++)
        {
            float h = spots[i].BaseWidth * aspect * Ppu;
            float feet = H / 2f - spots[i].CenterY * Ppu + h / 2f - 0.3f * h;
            float edge = Math.Min(banks.BankX(false, (int)feet + 5), banks.BankX(false, (int)feet - 10));
            goals.Add(new KeyValuePair<string, NavPoint>("bridge " + (i + 1) + " bank", new NavPoint(edge - data.bridgeWorkGap * Ppu, feet)));
            float rightEdge = Math.Max(banks.BankX(true, (int)feet + 5), banks.BankX(true, (int)feet - 10));
            goals.Add(new KeyValuePair<string, NavPoint>("bridge " + (i + 1) + " far bank", new NavPoint(rightEdge + data.bridgeWorkGap * Ppu, feet)));
        }
        goals.Add(new KeyValuePair<string, NavPoint>("the tree", new NavPoint(forest[workTree].X + 45, forest[workTree].Row + 15)));

        Func<NavPoint, LodgePoint> toWorld = p => new LodgePoint((p.X - W / 2f) / Ppu, (H / 2f - p.Y) / Ppu);
        Func<LodgePoint, NavPoint> toMap = p => new NavPoint(p.X * Ppu + W / 2f, H / 2f - p.Y * Ppu);
        LodgePoint front = new LodgePoint((footX - W / 2f) / Ppu + doorDx, (H / 2f - footRow) / Ppu - data.lodgeFront);
        const float slack = 40f;
        int bad = 0;
        var ways = new List<LodgePoint>();
        foreach (var goal in goals)
        {
            LodgePoint end = toWorld(goal.Value);
            bool atGoalBlocked = nav.Trouble(goal.Value.X, goal.Value.Y) != null;
            Check(!atGoalBlocked, "the goal is not inside anything: " + goal.Key + " " + nav.Trouble(goal.Value.X, goal.Value.Y));
            foreach (bool outward in new[] { true, false })
            {
                LodgePoint a = outward ? front : end, b = outward ? end : front;
                Func<LodgePoint, LodgePoint, bool> free = (p, q) =>
                {
                    bool ps = Math.Abs(p.X - front.X) + Math.Abs(p.Y - front.Y) < 0.0005f || Math.Abs(p.X - end.X) + Math.Abs(p.Y - end.Y) < 0.0005f;
                    bool qs = Math.Abs(q.X - front.X) + Math.Abs(q.Y - front.Y) < 0.0005f || Math.Abs(q.X - end.X) + Math.Abs(q.Y - end.Y) < 0.0005f;
                    return nav.ClearBetween(toMap(p), toMap(q), ps ? slack : 0f, qs ? slack : 0f);
                };
                bool found = PathGraph.MapWay(data, a, b, free, ways, outward ? PathQuality.DoorSnapRadius : PathQuality.SnapRadius, outward ? PathQuality.SnapRadius : PathQuality.DoorSnapRadius);
                Check(found, "a way on the graph from the Great Lodge door to " + goal.Key + (outward ? "" : " (back)"));
                if (!found) { bad++; Console.WriteLine("FAIL map: no way on the graph " + (outward ? "to " : "from ") + goal.Key + " at (" + end.X.ToString("0.0") + "," + end.Y.ToString("0.0") + ")"); continue; }
                // The ends of the way off the graph: from the point in front of the door to the first node, and from the last node to the goal, are short (a node stands at every goal).
                if (outward && ways.Count >= 3)
                {
                    float head = PathGraph.Distance(ways[0], ways[1]), tail = PathGraph.Distance(ways[ways.Count - 2], ways[ways.Count - 1]);
                    Check(head <= PathQuality.DoorSnapRadius && tail <= PathQuality.MaxOffGraph, "the way to " + goal.Key + " keeps to the graph: " + head.ToString("0.00") + " at the start, " + tail.ToString("0.00") + " at the goal");
                }
                float turnMax = PathQuality.MaxTurn(ways); string why = turnMax > PathQuality.MaxTurnDegrees ? "turns by " + turnMax.ToString("0") + " degrees" : null;
                Check(why == null, "the way to " + goal.Key + " has no zigzag: " + why);
                if (why != null) Console.WriteLine("FAIL map: the way to " + goal.Key + " " + why);
                // Not much longer than the way the NavMap finds (the shortest round the obstacles).
                List<NavPoint> best = nav.Path(toMap(a), toMap(b));
                float graphLength = PathQuality.Length(ways) * Ppu, bestLength = NavMap.Length(best);
                Check(graphLength <= bestLength * PathQuality.MaxDetour + 5f, "the way to " + goal.Key + " is at most 1.3 times the shortest: " + graphLength.ToString("0") + " against " + bestLength.ToString("0"));
                if (graphLength > bestLength * PathQuality.MaxDetour + 5f) { var sb = new System.Text.StringBuilder("FAIL map: the way " + (outward ? "to " : "from ") + goal.Key + " is " + (graphLength / bestLength).ToString("0.00") + " times the shortest:"); foreach (LodgePoint q in ways) sb.Append(" (" + q.X.ToString("0.0") + "," + q.Y.ToString("0.0") + ")"); sb.Append(" | best:"); foreach (NavPoint q in best) sb.Append(" (" + ((q.X - W / 2f) / Ppu).ToString("0.0") + "," + ((H / 2f - q.Y) / Ppu).ToString("0.0") + ")"); Console.WriteLine(sb.ToString()); }
            }
        }
        Console.WriteLine("map routes: " + goals.Count + " goals, " + bad + " without a way");
    }

    static float[] vecOf(string key) { var m = Regex.Match(cfg, key + @": \{x: (-?\d+), y: (\d+)\}"); return new[] { float.Parse(m.Groups[1].Value), float.Parse(m.Groups[2].Value) }; }
}
