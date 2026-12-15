using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BeaverTown;

// Slower walking, and the bridge signs that only scale with the map.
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
        Signs(Path.Combine(Path.GetDirectoryName(configPath), "..", "Scripts"), config);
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
        Check(AnimalMath.Places(4, factor) == 7 && AnimalMath.Places(6, factor) == 10 && AnimalMath.Places(4, 1f) == 4 && AnimalMath.Places(6, 0.5f) == 12, "more places when slower");
        Check(AnimalMath.MayAppear(6, 9, 6, factor) && !AnimalMath.MayAppear(7, 9, 6, factor) && !AnimalMath.MayAppear(6, 10, 6, factor), "7 on a bridge, 10 on the map at the speed of the game");
        Check(AnimalMath.MayAppear(3, 5, 6) && !AnimalMath.MayAppear(4, 5, 6), "full speed: 4 on a bridge");
    }

    // A sign is a thing of the map like the house: nothing scales it, so its size against the map is the same at
    // every zoom. The sign is built by Unity code, so what is checked is that no code gives it a scale of its own.
    static void Signs(string scripts, string config)
    {
        string visuals = File.ReadAllText(Path.Combine(scripts, "BridgeVisuals.cs"));
        Check(!Regex.IsMatch(visuals, @"\bsign(Label)?(\.transform)?\.localScale\b"), "no code changes the scale of a sign or its text");
        Check(!Regex.IsMatch(visuals, @"\bsign(Label)?\.(gameObject\.)?AddComponent<KeepScreenSize>"), "a sign does not keep its screen size");
        Check(visuals.Contains("TextAnchor.MiddleCenter, 10, \"\", false)"), "the text of a sign zooms with the map");
        foreach (string file in Directory.GetFiles(scripts, "*.cs"))
            Check(!Regex.IsMatch(File.ReadAllText(file), "GrowSign|SignGrow|signGrow|signMaxScale|signFullSizeZoom"), "no extra sign scale in " + Path.GetFileName(file));
        Check(!Regex.IsMatch(config, "signGrow|signMaxScale|signFullSizeZoom"), "no extra sign scale in the settings");
    }
}
