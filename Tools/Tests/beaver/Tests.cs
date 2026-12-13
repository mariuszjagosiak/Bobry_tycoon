using System;
using System.IO;
using System.Linq;
using BeaverTown;

static class Tests
{
    static int checks, failed;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failed++; Console.WriteLine("FAIL: " + what); }
    }

    static BeaverFrame F(BeaverState s, float x, float y, double t = 0) => BeaverFrames.Choose(s, x, y, t);

    static int Main(string[] args)
    {
        // Directions and mirroring.
        var states = new[] { BeaverState.Idle, BeaverState.Walk, BeaverState.Chop, BeaverState.Carry, BeaverState.Hold };
        foreach (var s in states)
        {
            Check(F(s, 1, 0).Sheet == BeaverSheet.Side && !F(s, 1, 0).FlipX, s + " right");
            Check(F(s, -1, 0).Sheet == BeaverSheet.Side && F(s, -1, 0).FlipX, s + " left mirrored");
            Check(F(s, 0, -1).Sheet == BeaverSheet.Front && !F(s, 0, -1).FlipX, s + " down front");
            Check(F(s, 0, 1).Sheet == BeaverSheet.Back && !F(s, 0, 1).FlipX, s + " up back");
            Check(F(s, -2.65f, 0.25f).Sheet == BeaverSheet.Side && F(s, -2.65f, 0.25f).FlipX, s + " mostly left");
            Check(F(s, 1, -0.99f).Sheet == BeaverSheet.Side && F(s, 1, 1).Sheet == BeaverSheet.Side, s + " diagonal = side");
            Check(F(s, -0.3f, -1f).Sheet == BeaverSheet.Front && F(s, 0.3f, 1f).Sheet == BeaverSheet.Back && !F(s, -0.3f, 1f).FlipX, s + " mostly vertical");
            Check(F(s, 0, 0).Sheet == BeaverSheet.Front && F(s, float.NaN, float.NaN).Sheet == BeaverSheet.Front, s + " no direction");
        }

        // Walk 1,2,3,2 at 8 per second (cells 0,1,2,1), looping.
        int[] walk = Enumerable.Range(0, 12).Select(i => F(BeaverState.Walk, 1, 0, (i + 0.5) / 8).Cell).ToArray();
        Check(walk.SequenceEqual(new[] { 0, 1, 2, 1, 0, 1, 2, 1, 0, 1, 2, 1 }), "walk loop " + string.Join("", walk));
        int[] chop = Enumerable.Range(0, 6).Select(i => F(BeaverState.Chop, 1, 0, (i + 0.5) / 3).Cell).ToArray();
        Check(chop.SequenceEqual(new[] { 3, 4, 3, 4, 3, 4 }), "chop");
        Check(Enumerable.Range(0, 50).All(i => F(BeaverState.Idle, 1, 0, i * 0.13).Cell == 1 && F(BeaverState.Carry, 1, 0, i * 0.13).Cell == F(BeaverState.Walk, 1, 0, i * 0.13).Cell), "idle and carry");
        Check(new[] { 0, 1, 2, 3, 4, 5, 6, 7 }.Select(i => F(BeaverState.Carry, 1, 0, (i + 0.5) / 8).Cell).SequenceEqual(new[] { 0, 1, 2, 1, 0, 1, 2, 1 }), "carry 1,2,3,2 at 8 fps");
        Check(F(BeaverState.Carry, -1, 0, 0).FlipX && F(BeaverState.Carry, -1, 0, 0).Sheet == BeaverSheet.Side && F(BeaverState.Carry, 0, -1, 0).Sheet == BeaverSheet.Front && F(BeaverState.Carry, 0, 1, 0).Sheet == BeaverSheet.Back, "carry sides");
        Check(Enumerable.Range(0, 100).All(i => F(BeaverState.Carry, 1, 0, i * 0.011).Lift == 0), "bob off by default");
        var lifts = Enumerable.Range(0, 200).Select(i => BeaverFrames.Choose(BeaverState.Carry, 1, 0, i * 0.011, BeaverFrames.CarryLift).Lift).ToArray();
        Check(lifts.All(l => l >= 0 && l <= BeaverFrames.CarryLift) && lifts.Max() > 0.03f && lifts.Min() < 0.005f, "carry bobs");
        Check(Enumerable.Range(0, 50).All(i => BeaverFrames.Choose(BeaverState.Hold, 0, -1, i * 0.13, BeaverFrames.CarryLift).Cell == BeaverFrames.CarryStandCell
                                               && BeaverFrames.Choose(BeaverState.Hold, 0, -1, i * 0.13, BeaverFrames.CarryLift).Lift == 0), "waiting with logs stands still");
        Check(Math.Abs(BeaverFrames.WalkSpeed(3f, 1.5f, 0.6f) - 1.2f) < 0.0001f && BeaverFrames.WalkSpeed(3f, 1.5f, 1f) == 2f, "walks at 0.6 of the speed");
        Check(Math.Abs(BeaverFrames.WalkSpeed(0.01f, 1.5f, 0.6f) - 0.12f) < 0.0001f, "a very short way");
        Check(F(BeaverState.Walk, 1, 0, 3).Lift == 0 && F(BeaverState.Chop, 1, 0, 3).Lift == 0, "no bob else");

        // Never outside the sheet, whatever the time.
        var rng = new Random(3);
        double[] odd = { -1, -0.0001, double.NaN, double.PositiveInfinity, double.NegativeInfinity, 1e18, double.MaxValue, 0 };
        for (int i = 0; i < 20000; i++)
        {
            double t = i < odd.Length ? odd[i] : rng.NextDouble() * 100000 - 100;
            var f = F(states[i % 4], rng.Next(-2, 3), rng.Next(-2, 3), t);
            Check(f.Cell >= 0 && f.Cell < SpriteSheetMath.BeaverCells && !float.IsNaN(f.Lift), "range " + t + " " + f.Cell);
        }

        // Cells.
        for (int i = 0; i < 6; i++)
        {
            var c = SpriteSheetMath.Cell(3072, 512, i, 6);
            Check(c.X == i * 512 && c.Y == 0 && c.Width == 512 && c.Height == 512, "cell " + i);
        }
        Check(Throws(() => SpriteSheetMath.Cell(3072, 512, 6, 6)) && Throws(() => SpriteSheetMath.Cell(3072, 512, -1, 6)), "bad cell");

        // Feet line on a tiny picture: 2 cells of 3x4, bottom row first.
        var a = new byte[24];
        a[1 * 6 + 1] = 255; a[2 * 6 + 2] = 255; a[0 * 6 + 0] = 100; a[3 * 6 + 3] = 200;
        var left = SpriteSheetMath.Cell(6, 4, 0, 2); var right = SpriteSheetMath.Cell(6, 4, 1, 2);
        Check(SpriteSheetMath.TryMeasure(a, 6, left, 128, out int b, out int top) && b == 1 && top == 3, "measure left (faint pixel ignored)");
        Check(SpriteSheetMath.TryMeasure(a, 6, right, 128, out b, out top) && b == 3 && top == 4, "measure right");
        Check(!SpriteSheetMath.TryMeasure(new byte[24], 6, left, 128, out _, out _), "empty cell");
        Check(SpriteSheetMath.PivotY(128, 512) == 0.25f && SpriteSheetMath.PivotY(1, 0) == 0f, "pivot");

        // The real sheets.
        foreach (string name in new[] { "side", "front", "back" })
        {
            byte[] alpha = File.ReadAllBytes(Path.Combine(args[0], name + ".bin"));
            Check(alpha.Length == 3072 * 512, name + " size");
            var stand = SpriteSheetMath.Cell(3072, 512, SpriteSheetMath.StandCell, 6);
            Check(SpriteSheetMath.TryMeasure(alpha, 3072, stand, 128, out int feet, out int standTop), name + " stand");
            float ppu = SpriteSheetMath.PixelsPerUnitFor(feet, standTop, SpriteSheetMath.BeaverHeight);
            Check(Math.Abs((standTop - feet) / ppu - 47f / 48f) < 0.001f, name + " height");
            var info = name + ": feet " + feet + " height " + (standTop - feet) + " ppu " + ppu.ToString("0") + " cells";
            for (int i = 0; i < 6; i++)
            {
                Check(SpriteSheetMath.TryMeasure(alpha, 3072, SpriteSheetMath.Cell(3072, 512, i, 6), 128, out int bottom, out int t2), name + " cell " + i);
                info += " " + (bottom - feet) + "/" + ((t2 - feet) / ppu).ToString("0.00") + "u";
                // Every pose stands on the line of the standing pose (a few pixels; the front axe goes a bit lower).
                Check(Math.Abs(bottom - feet) <= (name == "front" && i == 4 ? 12 : 2), name + " feet line of cell " + i);
            }
            Console.WriteLine(info);
        }

        // The same view as the Pixel Perfect Camera had.
        Check(SpriteSheetMath.OrthographicSize(1920, 1080) == 2.8125f && SpriteSheetMath.OrthographicSize(480, 270) == 2.8125f, "full hd");
        Check(Math.Abs(SpriteSheetMath.OrthographicSize(2688, 1242) - 1242f / 384f) < 1e-4f, "2688x1242");
        Check(SpriteSheetMath.OrthographicSize(320, 200) > 0 && SpriteSheetMath.OrthographicSize(0, 0) > 0, "tiny");

        Console.WriteLine(failed == 0 ? "ALL TESTS PASSED (" + checks + " checks)" : failed + " of " + checks + " FAILED");
        return failed == 0 ? 0 : 1;
    }

    static bool Throws(Action a)
    {
        try { a(); return false; }
        catch (ArgumentOutOfRangeException) { return true; }
    }
}
