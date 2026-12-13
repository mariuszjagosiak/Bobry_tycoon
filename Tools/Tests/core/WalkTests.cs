using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BeaverTown;

// Slower walking and the smooth scale of the bridge signs.
static class WalkTests
{
    public static int checks, failed;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failed++; Console.WriteLine("FAIL: " + what); }
    }

    public static void Run(string configPath)
    {
        string config = File.ReadAllText(configPath).Replace("\r\n", "\n");
        float Number(string name)
        {
            string line = config.Split('\n').First(l => l.StartsWith("  " + name + ": "));
            return float.Parse(line.Substring(line.IndexOf(':') + 1), CultureInfo.InvariantCulture);
        }

        float factor = Number("walkSpeedMultiplier");
        Check(factor == 0.6f, "asset walk speed multiplier 0.6");
        Animals(factor);
        Signs(Number("minZoom"), Number("maxZoom"), Number("startZoom"), Number("signGrowFromZoom"));
    }

    static void Animals(float factor)
    {
        var s = new AnimalSettings();
        var path = new AnimalPath(new[] { 10f, 3f, 0f, -3f, -10f }, new float[5], 1, 3);
        float slow = s.walkSpeed * factor;
        foreach (float t in new[] { 1f, 4f, 6f })
        {
            AnimalStep full = AnimalMath.At(s, path, t), walked = AnimalMath.At(s, path, t, factor);
            Check(Math.Abs(walked.Distance - t * slow) < 0.001f && Math.Abs(walked.Distance - full.Distance * factor) < 0.001f, "slower on the map at " + t);
            Check(walked.Cell == full.Cell, "the walk pictures keep their pace at " + t);
        }
        float toPay = path.PayAt / slow;
        Check(!AnimalMath.At(s, path, toPay - 0.01f, factor).Paying && AnimalMath.At(s, path, toPay + 0.01f, factor).Paying, "pays in the middle");
        float total = path.Length / slow + s.paySeconds;
        Check(!AnimalMath.At(s, path, total - 0.01f, factor).Done && AnimalMath.At(s, path, total + 0.01f, factor).Done, "goes to the end of its way");
        Check(AnimalMath.Places(3, factor) == 5 && AnimalMath.Places(6, factor) == 10 && AnimalMath.Places(3, 1f) == 3 && AnimalMath.Places(6, 0.5f) == 12, "more places when slower");
        Check(AnimalMath.MayAppear(4, 9, 6, factor) && !AnimalMath.MayAppear(5, 9, 6, factor) && !AnimalMath.MayAppear(4, 10, 6, factor), "5 on a bridge, 10 on the map");
        Check(AnimalMath.MayAppear(2, 5, 6) && !AnimalMath.MayAppear(3, 5, 6), "full speed: 3 on a bridge");
    }

    static void Signs(float min, float max, float start, float from)
    {
        foreach (float top in new[] { 1.165f, 1.2f })
        {
            var scales = new List<float>();
            for (int i = 0; min + i * 0.005f <= max + 0.0001f; i++) scales.Add(ZoomMath.SignGrow(min + i * 0.005f, start, from, top));
            for (int i = 1; i < scales.Count; i++)
            {
                string at = " at " + (min + i * 0.005f) + " up to " + top;
                Check(Math.Abs(scales[i] / scales[i - 1] - 1f) <= 0.01f, "sign scale changes 1 % at most" + at);
                Check(scales[i] <= scales[i - 1] + 0.00001f, "sign scale only gets smaller closer in" + at);
                // No corner: the step itself changes slowly too.
                if (i > 1) Check(Math.Abs(scales[i] - 2 * scales[i - 1] + scales[i - 2]) < 0.0004f, "no corner" + at);
            }
            Check(scales[0] == top && ZoomMath.SignGrow(start, start, from, top) == top, "full size at the start zoom and farther out");
            Check(Math.Abs(scales[scales.Count - 1] - 1f) < 0.00001f && Math.Abs(ZoomMath.SignGrow(from, start, from, top) - 1f) < 0.00001f, "normal size from zoom " + from);
        }
        Check(ZoomMath.SignGrow(0.3f, start, from, 1f) == 1f, "no room: no growing");
    }
}
