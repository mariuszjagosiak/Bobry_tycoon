using System;
using System.Collections.Generic;
using System.IO;
using BeaverTown;

static class Tests
{
    static int checks, failed;
    // The real map: its river, the house, the forest and the places the beavers walk to.
    static void NavTests(string data)
    {
        const int W = 1536, H = 1024;
        // water = 1 for every blue pixel of the map (map.bin: RGB, the top row first)
        byte[] rgb = File.ReadAllBytes(Path.Combine(data, "map.bin"));
        var mask = new byte[W * H];
        for (int i = 0; i < mask.Length; i++) mask[i] = WorldMapMath.IsWater(rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]) ? (byte)1 : (byte)0;
        RiverBanks banks = RiverBanks.Find((x, y) => mask[y * W + x] != 0, W, H);
        Func<float, float, bool> water = (x, row) =>
        {
            int r = (int)Math.Round(row);
            return x > banks.BankX(false, r) && x < banks.BankX(true, r);
        };
        var house = new NavPoint(banks.LandX(false, 630, 645) - 225, 640);
        float[] trees = { 10, 735, -130, 640, -250, 700, -90, 540, -230, 560, -160, 790, -190, 930, -270, 860, -420, 620, -400, 780, -330, 500 };
        var map = new NavMap(water);
        var houseShape = new NavObstacle { Name = "the house", X = house.X, Y = house.Y - 35, HalfWidth = 100, HalfHeight = 35 };
        map.Obstacles.Add(houseShape);
        for (int i = 0; i < trees.Length; i += 2)
        {
            float x = Math.Min(trees[i], banks.LandX(false, (int)trees[i + 1] - 10, (int)trees[i + 1] + 5) - 60);
            map.Obstacles.Add(new NavObstacle { Name = "a tree trunk", X = x, Y = trees[i + 1], HalfWidth = 22 * 1.15f, HalfHeight = 22 * 0.6f * 1.15f, Ellipse = true });
        }
        var door = new NavPoint(house.X - 37, house.Y + 10);
        var front = new NavPoint(house.X - 37, house.Y + 34);
        Check(map.Trouble(door.X, door.Y) == null && !map.Blocked(front.X, front.Y), "door and the point before it are free");
        Check(map.Trouble(house.X, house.Y - 20) == "inside the house" && map.Trouble(10, 735) == "inside a tree trunk", "trouble names the obstacle");
        float river = banks.BankX(false, 600);
        Check(map.Trouble(river + 30, 600).Contains("water"), "trouble in the river");
        map.AddDeck(river - 20, 580, river + 400, 620);
        Check(map.Trouble(river + 30, 600) == null, "not on a bridge deck");

        var goals = new (string, NavPoint)[]
        {
            ("builder 1", new NavPoint(472, 539)), ("builder 2", new NavPoint(313, 834)), ("tree", new NavPoint(55, 750)),
            ("behind", new NavPoint(house.X, 500)), ("behind left", new NavPoint(house.X - 180, 520)), ("behind right", new NavPoint(house.X + 170, 520)),
            ("left", new NavPoint(house.X - 180, 605)), ("right", new NavPoint(house.X + 170, 605)), ("front", new NavPoint(house.X, 790)),
            ("far", new NavPoint(-350, 640))
        };
        foreach (var (name, goal) in goals)
        {
            foreach (bool home in new[] { false, true })
            {
                List<NavPoint> way = home ? map.Home(goal, front, door) : map.Out(door, front, goal);
                string at = (home ? "home from " : "to ") + name;
                NavPoint first = way[0], last = way[way.Count - 1];
                Check(first.DistanceTo(home ? goal : door) < 0.1f && last.DistanceTo(home ? door : goal) < 0.1f, "ends " + at);
                NavPoint beforeDoor = home ? way[way.Count - 2] : way[1];
                Check(beforeDoor.DistanceTo(front) < 0.1f && front.Y > door.Y, "through the front of the door " + at);
                int hits = 0, close = 0;
                for (float d = 0; d <= NavMap.Length(way); d += 1f)
                {
                    NavPoint p = NavMap.Along(way, d, out _, out _);
                    if (map.Trouble(p.X, p.Y) != null) hits++;
                    // away from the door and the goal the margin is kept (a little less at a corner of the grid)
                    if (p.DistanceTo(door) > 40 && p.DistanceTo(goal) > 40 && houseShape.Contains(p.X, p.Y, map.Margin - 2)) close++;
                }
                Check(hits == 0, "crosses nothing " + at + " (" + hits + ")");
                Check(close == 0, "keeps from the house " + at + " (" + close + ")");
                Check(NavMap.Length(way) < 2.5f * door.DistanceTo(goal) + 300, "not a long way round " + at + " " + NavMap.Length(way));

                // the walking picture on the way: never two changes within the hold time
                var facing = new WalkFacing();
                float length = NavMap.Length(way), changedAt = -1f, now = 0f;
                int changes = 0;
                bool tooSoon = false, wrong = false;
                for (float d = 0; d < length; d += 2.2f, now += 1f / 60f)
                {
                    NavMap.Along(way, d, out float dx, out float dy);
                    if (!facing.Turn(dx, -dy, now, 1.3f)) continue;
                    if (changedAt >= 0 && now - changedAt < WalkFacing.Hold - 0.001f) tooSoon = true;
                    if (facing.X * dx + facing.Y * -dy <= 0) wrong = true;
                    changedAt = now;
                    changes++;
                }
                Check(!tooSoon && !wrong && changes >= 1 && changes <= way.Count + 1, "picture on the way " + at + " changes " + changes);
                Console.WriteLine(at + ": " + way.Count + " corners, " + (int)NavMap.Length(way) + " px (straight " + (int)door.DistanceTo(goal) + "), picture changes " + changes);
            }
        }
        Check(map.Path(new NavPoint(-300, 900), new NavPoint(-200, 900)).Count == 2, "straight when nothing is between");
        Check(!map.Clear(new NavPoint(house.X - 200, 610), new NavPoint(house.X + 200, 610)), "the house is in the way");

        // drawing order by the feet: behind the house (higher on the map) is under it, in front of it over it
        Func<float, int, int> order = (row, rank) => DepthOrder.Of((512 - row) / 100f, rank);
        Check(order(house.Y - 80, 8) < order(house.Y, 2), "a beaver behind the house is hidden by it");
        Check(order(door.Y, 8) > order(house.Y, 2) && order(front.Y, 8) > order(house.Y, 5), "a beaver before the door is drawn over the house");

        // turns
        var f = new WalkFacing();
        Check(f.Turn(1, 0, 0, 1.3f) && f.X == 1 && f.Y == 0, "right: side");
        Check(!f.Turn(1, -1.2f, 1, 1.3f) && f.X == 1, "a little more down than sideways: stays side");
        Check(f.Turn(0.4f, -1, 2, 1.3f) && f.Y == -1, "clearly down: front");
        Check(!f.Turn(1.2f, -1, 3, 1.3f) && f.Y == -1, "a little more sideways: stays front");
        Check(f.Turn(0, 1, 4, 1.3f) && f.Y == 1, "up: back");
        Check(f.Turn(-1, 0.1f, 5, 1.3f) && f.X == -1, "left: side");
        Check(!f.Turn(1, 0, 5.05f, 1.3f) && f.X == -1, "not twice in a short time");
        Check(f.Turn(1, 0, 5.3f, 1.3f) && f.X == 1, "later it turns");
        Check(!f.Turn(0, 0, 6, 1.3f), "standing changes nothing");
        int flips = 0;
        for (int i = 0; i < 100; i++) if (f.Turn(1, i % 2 == 0 ? -1.05f : -0.95f, 7 + i * 0.2f, 1.3f)) flips++;
        Check(flips == 0, "no flicker around 45 degrees");
    }

    static void Check(bool ok, string what) { checks++; if (!ok) { failed++; Console.WriteLine("FAIL: " + what); } }
    static bool Near(float a, float b, float e = 0.01f) => Math.Abs(a - b) <= e;

    static int Main(string[] args)
    {
        // A 1920 x 1080 screen with margins, the level panel top left.
        var safe = new ScreenBox(20, 175, 1880, 765);
        var panel = new ScreenBox(0, 832, 496, 248);
        var above = new ScreenBox(800, 500, 200, 150);
        var side = new ScreenBox(1000, 400, 200, 150);
        var p = ListPlacement.Place(above, side, safe, panel);
        Check(p.X == 800 && p.Y == 500, "usual place over the tree");
        p = ListPlacement.Place(new ScreenBox(-60, 500, 200, 150), new ScreenBox(120, 400, 200, 150), safe, panel);
        Check(p.X == 120 && p.Y == 400, "tree at the left edge: list on the right of the tree");
        p = ListPlacement.Place(new ScreenBox(800, 900, 200, 150), side, safe, panel);
        Check(p.X == 1000 && p.Y == 400, "tree at the top: beside it");
        p = ListPlacement.Place(new ScreenBox(-500, 2000, 200, 150), new ScreenBox(-300, 1900, 200, 150), safe, panel);
        Check(p.Inside(safe) && !p.Overlaps(panel), "tree far off screen: still all visible, not under the panel");
        p = ListPlacement.Place(new ScreenBox(100, 850, 200, 80), new ScreenBox(300, 820, 200, 80), safe, panel);
        Check(p.Inside(safe) && !p.Overlaps(panel), "over the panel: moved away");
        p = ListPlacement.Place(new ScreenBox(5000, -900, 200, 150), new ScreenBox(5200, -900, 200, 150), safe, panel);
        Check(p.X == 1700 && p.Y == 175, "bottom right corner");
        var random = new Random(1);
        bool all = true;
        for (int i = 0; i < 20000; i++)
        {
            var a = new ScreenBox(random.Next(-3000, 5000), random.Next(-3000, 3000), random.Next(60, 500), random.Next(40, 260));
            var b = new ScreenBox(a.X + 250, a.Y - 150, a.Width, a.Height);
            var r = ListPlacement.Place(a, b, safe, panel);
            all &= r.Inside(safe) && !r.Overlaps(panel) && r.Width == a.Width && r.Height == a.Height;
        }
        Check(all, "any position: inside the safe area, never under the panel");
        p = new ScreenBox(50, 50, 3000, 2000).MovedInto(safe);
        Check(p.X == safe.X && p.Y == safe.Y, "a box bigger than the area");

        // Sizes on a 2688 x 1242 screen.
        Check(Near(Readability.PixelsPerUnit(2688, 1242, 1), 192) && Near(Readability.UiScale(2688, 1242), 1.269f, 0.001f), "screen scales");
        Check(Readability.MinCanvasSize(22) == 18 && 18 * Readability.UiScale(2688, 1242) >= 22, "interface text");
        Check(12 * Readability.PixelsPerUnit(2688, 1242, 1) / 48 >= 22, "world texts of size 12");

        // The sign at the smallest allowed zoom.
        float scale = 1.25f, height = 1.3f * scale, width = height * 1230f / 1100f;
        float fieldW = width * (0.85f * 1220f / 1230f) * 48, fieldH = height * (0.70f * 475f / 1100f) * 48;
        float min = Readability.MinWorldSize(22, 0.7f);
        float size = Readability.SignFontSize(fieldW, fieldH, 5f, min); // "Bridge 1", "Upgrading": about 5 sizes wide
        Check(size * Readability.PixelsPerUnit(2688, 1242, 0.7f) / 48 >= 22, "sign text at minZoom " + size * 2.8f);
        Check(size * Readability.SignBlock <= fieldH + 0.01f && size * Readability.SignBlock >= 0.7f * fieldH && size * 5 <= fieldW, "three lines fill the field " + size);
        Check(Readability.SignFontSize(fieldW, fieldH, 1000, min) == min, "never under the smallest size");

        // Outline and contrast.
        float outline = Readability.OutlinePixels(0.35f, 12, 60, 22);
        Check(outline >= 1.5f, "outline visible " + outline);
        float dark = Readability.Contrast(0.27f, 0.13f, 0.03f, 0.971f, 0.688f, 0.263f);
        float light = Readability.Contrast(1f, 0.94f, 0.76f, 0.971f, 0.688f, 0.263f);
        Check(dark > 7 && light < 2, "dark letters on the wood " + dark + " / " + light);

        // "Locked" on a dark slot: white in a dark outline of 2 pixels or more at the smallest letters.
        float thick = Readability.OutlinePixels(Readability.LockedOutlineWidth, 12, 60, 22);
        Check(thick >= 2f, "locked outline " + thick);
        Check(Readability.LockedFontSize >= Readability.MinCanvasSize(22), "locked font size");
        float[] white = Readability.LockedText, edge = Readability.LockedOutline, slot = { 0.235f, 0.231f, 0.227f }; // the lightest of the middle of the Off slot picture
        float onSlot = Readability.Contrast(white[0], white[1], white[2], slot[0], slot[1], slot[2]);
        float onEdge = Readability.Contrast(white[0], white[1], white[2], edge[0], edge[1], edge[2]);
        Check(onSlot >= 4.5f, "locked on the slot " + onSlot);
        Check(onEdge >= 4.5f, "locked on its outline " + onEdge);
        Console.WriteLine("locked: outline " + thick + " px, contrast " + onSlot + " on the slot, " + onEdge + " on the outline");

        // Slider against the parchment: the dark outline of the buttons is around the track; the green fill and the
        // golden ring of the track show on its brown.
        float[] paper = SliderLook.Paper;
        Check(SliderLook.Contrast(SliderLook.Outline, paper) >= 3, "outline on paper " + SliderLook.Contrast(SliderLook.Outline, paper));
        Check(SliderLook.Contrast(SliderLook.Track, paper) >= 3, "track on paper " + SliderLook.Contrast(SliderLook.Track, paper));
        foreach (float[] green in new[] { SliderLook.FillTop, SliderLook.FillMiddle, SliderLook.FillBottom })
            Check(SliderLook.Contrast(green, SliderLook.Track) >= 3, "fill on the track " + SliderLook.Contrast(green, SliderLook.Track));
        Check(SliderLook.Contrast(SliderLook.Ring, SliderLook.Track) >= 3, "ring on the track " + SliderLook.Contrast(SliderLook.Ring, SliderLook.Track));
        Check(SliderLook.Contrast(SliderLook.Outline, SliderLook.Ring) >= 3, "outline and ring");

        // Debug: the same amount of every resource, also of one added later (the tests have an extra one).
        var wallet = new ResourceWallet();
        wallet.Add(ResourceType.Wood, 7);
        wallet.AddToAll(500);
        bool given = true;
        foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
            given &= wallet.Get(type) == (type == ResourceType.Wood ? 507 : 500);
        Check(given, "+500 of every resource");

        // a) animal on a bridge x -2..2, deck at y 1, river -1.5..1.5
        Func<float, float, bool, string> animal = (x, y, picture) => DevChecks.AnimalFeet(x, y, -2f, 2f, 1f, picture, -1.5f, 1.5f, 0.06f);
        Check(animal(0f, 1.03f, true) == null && animal(1.9f, 0.96f, true) == null, "a: on the deck");
        Check(animal(0f, 1.2f, true).StartsWith("in the air"), "a: above the deck");
        Check(animal(0f, 0.7f, true).StartsWith("in the water"), "a: under the deck over the river");
        Check(animal(1.8f, 0.7f, true).StartsWith("under the deck"), "a: under the deck over land");
        Check(animal(0f, 1f, false).Contains("no bridge picture") && animal(1.8f, 1f, false) == null, "a: hole in the picture over water only");
        Check(animal(2.5f, 1f, false) == null && DevChecks.AnimalFeet(0f, 1f, 1f, 2f, 1f, true, -1.5f, 1.5f, 0.06f).Contains("off the bridge"), "a: off the bridge");
        var shown = new ScreenBox(0, 0, 1920, 1080);
        Check(DevChecks.AnimalInView(new ScreenBox(10, 10, 40, 60), shown, "fades").Contains("inside the view"), "a: an animal that fades in view");
        Check(DevChecks.AnimalInView(new ScreenBox(1900, 1070, 40, 60), shown, "vanishes") != null, "a: at the edge of the screen");
        Check(DevChecks.AnimalInView(new ScreenBox(10, 1080, 40, 60), shown, "appears") == null && DevChecks.AnimalInView(new ScreenBox(-60, 10, 40, 60), shown, "appears") == null, "a: outside the view");
        // b)
        Check(DevChecks.BeaverFeet(-3f, -2f, 2f, 0.02f) == null && DevChecks.BeaverFeet(-1.99f, -2f, 2f, 0.02f) == null, "b: land and the edge");
        Check(DevChecks.BeaverFeet(-1.5f, -2f, 2f, 0.02f) != null && DevChecks.BeaverFeet(0f, -2f, 2f, 0.02f) != null, "b: water");
        Check(DevChecks.BeaverFeet(2.5f, -2f, 2f, 0.02f) == null, "b: the other bank is land");
        // c)
        Check(DevChecks.FrameJump(0f, 0.02f, 0.98f, 0.99f, 0.04f, 0.2f) == null, "c: quiet");
        Check(DevChecks.FrameJump(0f, 0.08f, 0.98f, 0.98f, 0.04f, 0.2f).StartsWith("feet jump"), "c: jump up");
        Check(DevChecks.FrameJump(0.08f, 0f, 0.98f, 0.98f, 0.04f, 0.2f).StartsWith("feet jump"), "c: jump down");
        Check(DevChecks.FrameJump(0f, 0f, 0.98f, 1.3f, 0.04f, 0.2f).StartsWith("height"), "c: size change");
        Check(DevChecks.FrameJump(0f, 0f, 0.98f, 1.3f, 0.04f, 0f) == null, "c: the axe may go up");
        // d)
        Check(DevChecks.Bridge(-2.3f, 2.3f, -2f, 2f, 0f, 0.3f, 0.1f) == null, "d: even");
        Check(DevChecks.Bridge(-2.6f, 2.1f, -2f, 2f, 0f, 0.3f, 0.1f).StartsWith("uneven"), "d: uneven");
        Check(DevChecks.Bridge(-1.9f, 2.3f, -2f, 2f, 0f, 0.3f, 0.1f).StartsWith("does not reach"), "d: short");
        Check(DevChecks.Bridge(-2.3f, 2.3f, -2f, 2f, 2f, 0.3f, 0.1f).StartsWith("not level") && DevChecks.Bridge(-2.3f, 2.3f, -2f, 2f, 358f, 0.3f, 0.1f).StartsWith("not level"), "d: tilted");
        var counterBox = new ScreenBox(800, 1000, 300, 60);
        var panelBox = new ScreenBox(0, 900, 600, 342);
        Check(DevChecks.Covers(new ScreenBox(900, 980, 500, 100), counterBox, panelBox).Contains("counter"), "d: under the counter");
        Check(DevChecks.Covers(new ScreenBox(100, 880, 300, 60), counterBox, panelBox).Contains("panel"), "d: under the panel");
        Check(DevChecks.Covers(new ScreenBox(900, 400, 500, 100), counterBox, panelBox) == null, "d: free");
        // e)
        Check(DevChecks.Trunk(-3f, -2f, 0.6f) == null && DevChecks.Trunk(-2.6f, -2f, 0.6f) == null, "e: dry");
        Check(DevChecks.Trunk(-2.4f, -2f, 0.6f) != null && DevChecks.Trunk(-1f, -2f, 0.6f) != null, "e: too near the water");
        var house = new ScreenBox(0, 0, 2, 2);
        Check(DevChecks.TreeOnHouse(new ScreenBox(1.5f, 0.5f, 2, 2), house, 0.15f) != null, "e: on the house");
        Check(DevChecks.TreeOnHouse(new ScreenBox(1.9f, 0, 2, 2), house, 0.15f) == null && DevChecks.TreeOnHouse(new ScreenBox(5, 0, 2, 2), house, 0.15f) == null, "e: beside it");
        // f)
        var screenBox = new ScreenBox(0, 0, 2688, 1242);
        Check(Math.Abs(DevChecks.MinWorldPixels(22f, 2688, 1242) - 22f) < 0.05f && DevChecks.MinWorldPixels(22f, 1344, 621) < 16f, "f: world texts follow the camera " + DevChecks.MinWorldPixels(22f, 1344, 621));
        float minPx = DevChecks.MinPixels(22f, 2688, 1242);
        Check(Math.Abs(minPx - 22f) < 0.05f && Math.Abs(DevChecks.MinPixels(22f, 1344, 621) - 11f) < 0.05f, "f: the limit follows the screen " + minPx);
        Func<float, float, float, bool, string> words = (px, x, y, below) => DevChecks.Text(px, 22f, new ScreenBox(x, y, 200, 40), screenBox, panelBox, below);
        Check(words(23f, 1000, 500, true) == null, "f: fine");
        Check(words(18f, 1000, 500, true).StartsWith("too small"), "f: small");
        Check(words(23f, 2600, 500, true).Contains("out of the screen"), "f: cut by the edge");
        Check(words(23f, 3000, 500, true) == null, "f: not on the screen at all");
        Check(words(23f, 100, 950, true).Contains("panel") && words(23f, 100, 950, false) == null, "f: under the panel");

        // counter of the last 60 s and the sheets
        var log = new ViolationLog();
        Check(log.Add("k", 0, 1) && !log.Add("k", 0.5, 1) && log.Add("k", 1.5, 1) && log.Add("k", 1.5, 0), "log: how often");
        Check(log.Recent(30) == 3 && log.Recent(60.5) == 2 && log.Recent(100) == 0, "log: last 60 s");
        Check(CaptureMath.Frames(6, 10) == 60 && CaptureMath.Sheets(60, 4, 5) == 3 && CaptureMath.Frames(4, 20) == 80 && CaptureMath.Sheets(80, 5, 8) == 2, "sheets");
        CaptureMath.Cell(0, 4, 5, 400, 240, out int s0, out int x0, out int y0);
        CaptureMath.Cell(27, 4, 5, 400, 240, out int s1, out int x1, out int y1);
        Check(s0 == 0 && x0 == 0 && y0 == 960 && s1 == 1 && x1 == 1200 && y1 == 720, "cells: left to right, top to bottom");
        CaptureMath.Fit(2688, 1242, 400, 240, out int fw, out int fh);
        Check(fw == 400 && fh == 184, "fit " + fw + "x" + fh);
        Check(CaptureMath.CropStart(10, 400, 2688) == 0 && CaptureMath.CropStart(2680, 400, 2688) == 2288 && CaptureMath.CropStart(1000, 400, 2688) == 800, "crop stays on the screen");
        Check(CaptureMath.Nearest(new float[] { 0, 90, 500 }, new float[] { 0, 90, 500 }, 100, 100) == 1 && CaptureMath.Nearest(new float[0], new float[0], 0, 0) == -1, "nearest");
        Check(CaptureMath.Label(27, 2.7f) == "#27 2.70s", "label " + CaptureMath.Label(27, 2.7f));
        var sheetBytes = new byte[400 * 240 * 4];
        var picture = new byte[200 * 100 * 4];
        for (int i = 0; i < picture.Length; i++) picture[i] = 128;
        CaptureMath.Paste(sheetBytes, 400, picture, 200, 100, 100, 50);
        CaptureMath.DrawLabel(sheetBytes, 400, 4, 236, CaptureMath.Label(27, 2.7f), 3);
        Check(sheetBytes[(50 * 400 + 100) * 4] == 128 && sheetBytes[(50 * 400 + 100) * 4 + 3] == 255 && sheetBytes[(50 * 400 + 99) * 4] == 0, "paste");
        CaptureMath.DrawLabel(sheetBytes, 400, 390, 236, "88", 3); // over the edge: cut, no error

        // Zooming out: never a view larger than the world (46.08 x 20.48), never outside it.
        const float WorldW = 46.08f, WorldH = 20.48f;
        var screens = new[] { new[] { 2688, 1242 }, new[] { 1920, 1080 }, new[] { 2400, 1080 }, new[] { 1280, 720 }, new[] { 2048, 1536 },
                              new[] { 2732, 2048 }, new[] { 2360, 1640 }, new[] { 5120, 1440 }, new[] { 900, 530 }, new[] { 800, 600 }, new[] { 1080, 2400 } };
        foreach (int[] s in screens)
        {
            float half = SpriteSheetMath.OrthographicSize(s[0], s[1]), halfW = half * s[0] / s[1];
            float zoom = ZoomMath.Smallest(0.3f, halfW, half, WorldW, WorldH);
            string at = s[0] + "x" + s[1] + " zoom " + zoom;
            Check(zoom >= 0.3f && 2 * halfW / zoom <= WorldW + 0.001f && 2 * half / zoom <= WorldH + 0.001f, "view inside the world " + at);
            Check(zoom == 0.3f || Math.Abs(2 * halfW / zoom - WorldW) < 0.01f || Math.Abs(2 * half / zoom - WorldH) < 0.01f, "as far out as the world allows " + at);
            var pan = new PanCamera();
            foreach (float x in new[] { -100f, 0f, 100f })
                foreach (float y in new[] { -100f, 0f, 100f })
                {
                    pan.X = x; pan.Y = y;
                    pan.SetBounds(-23.04f, 23.04f, -15.36f, 5.12f, halfW / zoom, half / zoom);
                    Check(pan.X - halfW / zoom >= -23.041f && pan.X + halfW / zoom <= 23.041f && pan.Y - half / zoom >= -15.361f && pan.Y + half / zoom <= 5.121f, "camera stays on the map " + at);
                }
            if (s[0] >= 960 && s[1] >= 540 && s[0] > s[1]) Check(zoom <= 0.5f, "landscape devices reach 0.5 " + at);
            if (zoom > 0.5f) Console.WriteLine("window too small to reach 0.5: " + at);
        }
        Check(Math.Abs(ZoomMath.Smallest(0.3f, 7f, 3.23f, WorldW, WorldH) - 6.46f / WorldH) < 0.001f, "a phone goes out to the height of the world");
        Check(ZoomMath.Smallest(0.3f, 5f, 2.8125f, WorldW, WorldH) == 0.3f, "a 16:9 screen reaches 0.3");
        Check(ZoomMath.Fit(7f, 3f, 0f, 0f) == 0f, "no world: no limit");
        Check(ZoomMath.Grow(1f, 0.7f) == 1f && ZoomMath.Grow(0.7f, 0.7f) == 1f && Math.Abs(ZoomMath.Grow(0.4f, 0.7f) - 1.75f) < 0.001f, "signs grow below 0.7");
        foreach (float z in new[] { 0.4f, 0.5f, 0.69f })
        {
            float font = Readability.MinWorldSize(22f, 0.7f) * ZoomMath.Grow(z, 0.7f);
            Check(font * Readability.PixelsPerUnit(2688, 1242, z) / 48 >= 21.99f, "grown sign text stays readable at " + z);
        }

        NavTests(args[1]);

        string config = File.ReadAllText(args[0]).Replace("\r\n", "\n");
        foreach (string line in new[] { "minTextPixels: 22", "signScale: 1.25", "tripListMarginLeft: 20", "tripListMarginRight: 20",
                                        "tripListMarginTop: 140", "tripListMarginBottom: 175", "minZoom: 0.3", "signFullSizeZoom: 0.7", "smallLabelsMinZoom: 0.55" })
            Check(config.Contains("\n  " + line + "\n"), "asset " + line);
        Check(config.Contains("cameraStart: {x: -130, y: 640}"), "asset camera");

        Console.WriteLine("sign text " + (size * 2.8f) + " px at minZoom, outline " + outline + " px");
        Console.WriteLine(failed == 0 ? "ALL TESTS PASSED (" + checks + " checks)" : failed + " of " + checks + " FAILED");
        return failed;
    }
}
