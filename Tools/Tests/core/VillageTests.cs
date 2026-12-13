using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BeaverTown;

static class VillageTests
{
    public static int checks, failed;
    const float Beaver = (float)SpriteSheetMath.BeaverHeight;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failed++; Console.WriteLine("FAIL: " + what); }
    }

    static bool Near(float a, float b, float eps = 0.001f) => Math.Abs(a - b) <= eps;

    public static void Run(string bin, string config)
    {
        Door();
        Smoke();
        Shake();
        Leaves();
        Sheets(bin);
        Icons(bin);
        Animals();
        Pictures(bin);
        Config(config);
        Carry(bin, config);
    }

    static void Carry(string bin, string config)
    {
        var a = new byte[12 * 5];
        Action<int, int> dot = (x, y) => a[y * 12 + x] = 255;
        dot(1, 1); dot(6, 3); dot(9, 0); dot(10, 1); // three cells of 4
        Check(SpriteCuts.TryCommonBox(a, 12, 5, 3, 40, out PixelBox c) && c.X == 1 && c.Width == 2 && c.Y == 0 && c.Height == 4, "one box for all cells " + c.X + " " + c.Width + " " + c.Height);
        Check(!SpriteCuts.TryCommonBox(new byte[12 * 5], 12, 5, 3, 40, out _), "empty sheet");
        foreach (string side in new[] { "side", "front", "back" })
        {
            byte[] alpha = File.ReadAllBytes(Path.Combine(bin, "carry_" + side + ".bin"));
            Check(alpha.Length == 1536 * 512 && alpha[0] == 0 && alpha[alpha.Length - 1] == 0, side + " transparent background");
            Check(SpriteCuts.TryCommonBox(alpha, 1536, 512, 3, 40, out PixelBox box), side + " box");
            var tops = new int[3];
            var feet = new int[3];
            for (int i = 0; i < 3; i++)
            {
                SpriteSheetMath.TryMeasure(alpha, 1536, new SheetCell { X = i * 512, Y = 0, Width = 512, Height = 512 }, 128, out feet[i], out tops[i]);
                SpriteCuts.TryBox(alpha, 1536, 512, i * 512, (i + 1) * 512, 40, out PixelBox one);
                Check(one.X - i * 512 >= box.X && one.X - i * 512 + one.Width <= box.X + box.Width && one.Y >= box.Y && one.Y + one.Height <= box.Y + box.Height, side + " frame inside the box " + i);
            }
            Check(feet.Max() - feet.Min() <= 4, side + " feet on one line " + string.Join(",", feet));
            double height = (tops[1] - feet[1]) / SpriteSheetMath.PixelsPerUnitFor(feet[1], tops[1], SpriteSheetMath.BeaverHeight);
            Check(Math.Abs(height - SpriteSheetMath.BeaverHeight) < 0.001, side + " same height as without logs");
            Console.WriteLine("carry " + side + ": box " + box.X + "+" + box.Width + " x " + box.Y + "+" + box.Height + ", feet " + string.Join(",", feet) + ", stand height " + (tops[1] - feet[1]));
        }
        string text = File.ReadAllText(config).Replace("\r\n", "\n");
        Check(text.Contains("\n  carryBob: 0\n") && text.Contains("\n  carryLift: 0.04\n"), "bob off in the asset");
    }

    static void Door()
    {
        var d = new DoorState();
        Check(!d.IsOpen(0) && !d.IsOpen(1000), "door starts closed");
        d.Pass(10, 0.8f);
        Check(d.IsOpen(10) && d.IsOpen(10.79f) && !d.IsOpen(10.81f) && !d.IsOpen(20), "open for 0.8 s, then closed");
        d.Pass(30, 0.8f); d.Pass(30.5f, 0.8f);
        Check(d.IsOpen(31.29f) && !d.IsOpen(31.31f), "a second beaver keeps it open longer");
        d.Pass(30.6f, 0.1f);
        Check(d.IsOpen(31.29f), "a shorter pass does not close it early");
        d.Pass(40, -1);
        Check(!d.IsOpen(40), "no negative time");
        d.Pass(50, 0.8f);
        Check(d.IsOpen(50.1f), "works again");
    }

    static void Smoke()
    {
        var s = new HouseSettings();
        Check(s.smokePerSecond == 0.6f && s.maxSmoke == 8 && s.smokeSeconds == 3 && s.smokeWind == 0.25f && s.chimneyX == 0.70f && s.chimneyY == 0.89f && s.doorSeconds == 0.8f, "smoke defaults");
        EffectsMath.SmokeOffset(s, 2, out float x, out float y);
        Check(Near(x, 0.5f) && Near(y, 0.6f), "wind 0.25 units a second to the right, rising");
        EffectsMath.SmokeOffset(s, -1, out x, out y);
        Check(x == 0 && y == 0, "starts at the chimney");
        Check(EffectsMath.SmokeFrame(0, 4) == 0 && EffectsMath.SmokeFrame(0.3f, 4) == 1 && EffectsMath.SmokeFrame(0.99f, 4) == 3 && EffectsMath.SmokeFrame(5, 4) == 3 && EffectsMath.SmokeFrame(-1, 4) == 0 && EffectsMath.SmokeFrame(0.5f, 0) == 0, "small to big pictures");
        Check(EffectsMath.SmokeSize(s, 0) < EffectsMath.SmokeSize(s, 1) && Near(EffectsMath.SmokeSize(s, 1), s.smokeEndSize), "grows");
        Check(EffectsMath.SmokeAlpha(s, 0) == 0 && EffectsMath.SmokeAlpha(s, 0.3f) > 0.8f && EffectsMath.SmokeAlpha(s, 0.95f) < 0.15f && EffectsMath.SmokeAlpha(s, 1) == 0, "fades out at 3 s");

        // One minute at 60 fps: the rate, and never more than the limit.
        float waiting = 1f;
        var ages = new List<float>();
        int born = 0, most = 0;
        for (int i = 0; i < 3600; i++)
        {
            for (int k = ages.Count - 1; k >= 0; k--) { ages[k] += 1f / 60; if (ages[k] >= s.smokeSeconds) ages.RemoveAt(k); }
            if (EffectsMath.SmokeDue(s, ref waiting, 1f / 60, ages.Count)) { ages.Add(0); born++; }
            most = Math.Max(most, ages.Count);
        }
        Check(born >= 35 && born <= 38 && most <= 3, "0.6 puffs a second: " + born + " " + most);
        waiting = 1f; ages.Clear();
        s.smokePerSecond = 50;
        for (int i = 0; i < 600; i++) { if (EffectsMath.SmokeDue(s, ref waiting, 1f / 60, ages.Count)) ages.Add(0); }
        Check(ages.Count == 8, "at most 8");
        waiting = 0; s.smokePerSecond = 0.6f;
        Check(EffectsMath.SmokeDue(s, ref waiting, 1000, 0) && waiting <= 1f, "no crowd after a pause");
    }

    static void Shake()
    {
        var s = new TreeEffectSettings();
        Check(EffectsMath.ShakeAngle(s, 0) == 0 && EffectsMath.ShakeScale(s, 0) == 1, "starts at rest");
        float early = 0, late = 0, max = 0, scale = 1;
        for (int i = 0; i <= 300; i++)
        {
            float t = i / 1000f, a = EffectsMath.ShakeAngle(s, t);
            max = Math.Max(max, Math.Abs(a));
            scale = Math.Max(scale, EffectsMath.ShakeScale(s, t));
            if (t < 0.1f) early = Math.Max(early, Math.Abs(a)); else if (t > 0.2f) late = Math.Max(late, Math.Abs(a));
        }
        Check(max > 1.2f && max <= 2f && scale > 1f && scale < 1.02f, "within 2 degrees " + max + " " + scale);
        Check(late < early * 0.6f, "dies down " + early + " " + late);
        foreach (float t in new[] { 0.3f, 0.5f, 100f, -1f, float.NaN })
            Check(EffectsMath.ShakeAngle(s, t) == 0 && EffectsMath.ShakeScale(s, t) == 1, "still outside the shake " + t);
    }

    static void Leaves()
    {
        var s = new TreeEffectSettings();
        Check(s.minLeaves == 2 && s.maxLeaves == 3 && s.maxActiveLeaves == 6 && s.leafSize == 0.25f && s.leafFall == 1.2f && s.leafSeconds == 1.2f, "leaf defaults");
        var counts = new HashSet<int>();
        for (int i = 0; i <= 100; i++) counts.Add(EffectsMath.LeavesPerHit(s, i / 100f, 0));
        Check(counts.SetEquals(new[] { 2, 3 }), "2 or 3 a hit");
        Check(EffectsMath.LeavesPerHit(s, 1, 5) == 1 && EffectsMath.LeavesPerHit(s, 1, 6) == 0 && EffectsMath.LeavesPerHit(s, 1, 9) == 0, "at most 6");
        int active = 0;
        for (int i = 0; i < 20; i++) active += EffectsMath.LeavesPerHit(s, 0.9f, active);
        Check(active == 6, "pool stays at 6");
        for (int p = 0; p < 7; p++)
        {
            bool ok = true;
            float previous = 0;
            for (int i = 0; i <= 100; i++)
            {
                EffectsMath.LeafOffset(s, i / 100f, p, out float x, out float y);
                ok &= Math.Abs(x) <= 2 * s.leafSway + 1e-4f && y <= previous + 1e-5f && y >= -s.leafFall - 1e-4f;
                previous = y;
            }
            Check(ok && Near(previous, -1.2f), "falls 1.2 units " + p);
        }
        Check(EffectsMath.LeafAlpha(0) == 1 && EffectsMath.LeafAlpha(0.5f) == 1 && EffectsMath.LeafAlpha(0.95f) < 0.2f && EffectsMath.LeafAlpha(1) == 0, "fades at the end");
    }

    static byte[] Read(string bin, string name, out int w, out int h)
    {
        string[] size = File.ReadAllText(Path.Combine(bin, name + ".size")).Split(' ');
        w = int.Parse(size[0]); h = int.Parse(size[1]);
        return File.ReadAllBytes(Path.Combine(bin, name + ".bin"));
    }

    static void Sheets(string bin)
    {
        // A tiny sheet of 4 parts, 4 wide each; the second figure reaches one pixel into the first part.
        var a = new byte[16 * 4];
        Action<int, int> dot = (x, y) => a[y * 16 + x] = 255;
        dot(0, 0); dot(1, 2); dot(3, 0); dot(4, 0); dot(5, 1); dot(9, 1); dot(13, 2);
        int[] borders = SpriteCuts.Borders(a, 16, 4, 4, 40, 3);
        Check(borders.SequenceEqual(new[] { 0, 2, 7, 12, 16 }) || (borders[0] == 0 && borders[4] == 16 && borders[1] == 2), "border moves off the figure: " + string.Join(",", borders));
        Check(SpriteCuts.TryBox(a, 16, 4, 4, 8, 40, out PixelBox box) && box.X == 4 && box.Y == 0 && box.Width == 2 && box.Height == 2, "trimmed box");
        Check(!SpriteCuts.TryBox(a, 16, 4, 14, 16, 40, out _), "empty part");

        foreach (string name in new[] { "animal_mouse", "animal_squirrel", "animal_hedgehog", "animal_hare" })
        {
            byte[] alpha = Read(bin, name, out int w, out int h);
            int[] b = SpriteCuts.Borders(alpha, w, h, 4, 40, 40);
            Check(b.Length == 5 && b[0] == 0 && b[4] == w && Enumerable.Range(1, 3).All(i => Math.Abs(b[i] - i * w / 4) <= 40), name + " four parts " + string.Join(",", b));
            // No figure is cut: every border is an empty column.
            Check(Enumerable.Range(1, 3).All(i => Enumerable.Range(0, h).All(y => alpha[y * w + b[i]] <= 40)), name + " borders are empty");
            var boxes = new PixelBox[4];
            for (int i = 0; i < 4; i++) Check(SpriteCuts.TryBox(alpha, w, h, b[i], b[i + 1], 40, out boxes[i]), name + " part " + i);
            var whole = SpriteCuts.Figures(alpha, w, h, 40, 32);
            Check(whole.Count == 4 && Enumerable.Range(0, 4).All(i => whole[i].X == boxes[i].X && whole[i].Width == boxes[i].Width && whole[i].Y == boxes[i].Y), name + " whole figures");
            PixelBox stand = boxes[1];
            Check(boxes.All(x => Math.Abs(x.Height - stand.Height) <= stand.Height * 0.04f), name + " same height");
            // Feet on a common line: the pivot is the lowest visible row of each part.
            Check(boxes.All(x => Enumerable.Range(x.X, x.Width).Any(c => alpha[x.Y * w + c] > 40)), name + " feet on the line");
            Console.WriteLine(name + ": borders " + string.Join(",", b) + " heights " + string.Join(",", boxes.Select(x => x.Height)) + " widths " + string.Join(",", boxes.Select(x => x.Width)));
        }
    }

    static void Icons(string bin)
    {
        byte[] alpha = Read(bin, "resource_icons", out int w, out int h);
        var icons = SpriteCuts.Figures(alpha, w, h, 40, 32);
        Check(icons.Count == 6, "six icons " + icons.Count);
        Check(icons.All(b => b.Width > 250 && b.Width < 400 && b.Height > 250 && b.Height < 420), "icon sizes");
        Check(Enumerable.Range(1, icons.Count - 1).All(i => icons[i].X > icons[i - 1].X + icons[i - 1].Width), "in order, no overlap");
        Check(((ResourceType)0).ToString() == "Wood" && ((ResourceType)1).ToString() == "Acorns" && ((ResourceType)2).ToString() == "Nuts" && ((ResourceType)3).ToString() == "Apples"
              && ((ResourceType)4).ToString() == "Mushrooms" && ((ResourceType)5).ToString() == "Carrots", "order of the resources");
    }

    static void Animals()
    {
        var s = new AnimalSettings();
        Check(AnimalMath.KindFor("mouse") == AnimalKind.Mouse && AnimalMath.KindFor("squirrel") == AnimalKind.Squirrel && AnimalMath.KindFor("hedgehog") == AnimalKind.Hedgehog
              && AnimalMath.KindFor("hare") == AnimalKind.Hare && AnimalMath.KindFor("otter") == AnimalKind.Squirrel && AnimalMath.KindFor(null) == AnimalKind.Squirrel, "animal of the guest");
        foreach (BridgeLevel level in BridgeDefaults.Levels())
            foreach (TollAnimal a in BridgeLogic.Animals(level))
                Check(AnimalMath.KindFor(a.Name).ToString().ToLowerInvariant() == a.Name, "every guest has its own animal " + a.Name);
        Check(AnimalMath.HeightInBeavers(s, AnimalKind.Mouse) == 0.35f && AnimalMath.HeightInBeavers(s, AnimalKind.Squirrel) == 0.55f
              && AnimalMath.HeightInBeavers(s, AnimalKind.Hedgehog) == 0.5f && AnimalMath.HeightInBeavers(s, AnimalKind.Hare) == 0.85f, "heights to the beaver");
        Check(AnimalMath.MayAppear(0) && AnimalMath.MayAppear(2) && !AnimalMath.MayAppear(3) && !AnimalMath.MayAppear(9), "three per bridge");

        // A straight way: 2.5 units of land, the bridge from 2.55 to -2.55, 2.5 units of land.
        const float half = 2.55f;
        var path = new AnimalPath(new[] { half + 2.5f, half, 0f, -half, -half - 2.5f }, new float[5], 1, 3);
        float x = half + 2.5f, time = 0, paid = 0;
        var cells = new List<int>();
        bool ok = true;
        AnimalStep step;
        do
        {
            step = AnimalMath.At(s, path, time);
            ok &= step.X <= x + 1e-4f && step.Alpha >= 0 && step.Alpha <= 1 && step.Cell >= 0 && step.Cell < 4 && step.Dx < 0;
            ok &= step.Paying == (step.Cell == 3) && (!step.Paying || step.X == 0);
            x = step.X;
            if (step.Paying) paid += 0.01f;
            cells.Add(step.Cell);
            time += 0.01f;
        } while (!step.Done && time < 30);
        Check(ok, "walks right to left and pays in the middle");
        Check(step.Done && Math.Abs(step.X + half + 2.5f) < 0.001f && step.Alpha == 0 && Math.Abs(paid - 0.8f) < 0.03f
              && Math.Abs(time - ((2 * half + 5f) / 1.5f + 0.8f)) < 0.05f, "pause 0.8 s, gone at the far end " + time);
        Check(AnimalMath.At(s, path, 0).Alpha == 0 && AnimalMath.At(s, path, 0.5f).Alpha == 1, "fades in on the land");
        int[] walk = Enumerable.Range(0, 8).Select(i => AnimalMath.At(s, path, (i + 0.5f) / 8f).Cell).ToArray();
        Check(walk.SequenceEqual(new[] { 0, 1, 2, 1, 0, 1, 2, 1 }), "walk 1,2,3,2 at 8 fps");
    }

    static void Pictures(string bin)
    {
        byte[] tree = Read(bin, "tree", out int w, out int h);
        Check(SpriteCuts.TryBox(tree, w, h, 0, w, 40, out PixelBox box) && box.Height > 1000 && box.Width > 1000, "tree box");
        float x = SpriteCuts.BaseX(tree, w, box, 128, 0.05f);
        Check(x > box.X + box.Width * 0.38f && x < box.X + box.Width * 0.62f, "foot of the trunk " + x);
        byte[] shut = Read(bin, "house_closed", out w, out h);
        byte[] ajar = Read(bin, "house_open", out int w2, out int h2);
        SpriteCuts.TryBox(shut, w, h, 0, w, 40, out PixelBox a);
        SpriteCuts.TryBox(ajar, w2, h2, 0, w2, 40, out PixelBox b);
        Check(w == w2 && h == h2 && Math.Abs(a.X - b.X) <= 2 && Math.Abs(a.Y - b.Y) <= 2 && Math.Abs(a.Width - b.Width) <= 3 && Math.Abs(a.Height - b.Height) <= 3, "same frame of the two houses");
        var s = new HouseSettings();
        Check(shut[(int)(s.chimneyY * h) * w + (int)(s.chimneyX * w)] > 40, "smoke starts on the chimney");
        Check(shut[(int)(0.9f * h) * w + (int)(0.85f * w)] <= 40, "and the chimney is the top there");
        float height = 2.2f * Beaver, width = height * a.Width / a.Height;
        Check(Near(height, 2.154f, 0.01f) && width > 2f && width < 2.6f, "house size " + width + " x " + height);
    }

    static void Config(string config)
    {
        string c = File.ReadAllText(config).Replace("\r\n", "\n");
        foreach (var part in new object[] { new TreeEffectSettings(), new HouseSettings(), new AnimalSettings(), new DustSettings() })
        {
            foreach (var f in part.GetType().GetFields())
            {
                Match m = Regex.Match(c, @"(?m)^    " + f.Name + @": ([\d.]+)$");
                Check(m.Success && Near(float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), Convert.ToSingle(f.GetValue(part))), "asset " + f.Name);
            }
        }
        Check(c.Contains("\n  treeHeight: 2.6\n") && c.Contains("\n  houseHeightInBeavers: 2.2\n"), "asset sizes");
    }
}
