using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BeaverTown;

static class BankTests
{
    public static int checks, failed;
    static void Check(bool ok, string what) { checks++; if (!ok) { failed++; Console.WriteLine("FAIL: " + what); } }
    static bool Near(double a, double b, double eps = 0.001) => Math.Abs(a - b) <= eps;

    public static void Run(string bin, string asset, string config)
    {
        // A straight river and a slanted one, 400 x 400.
        var straight = RiverBanks.Find((x, y) => x >= 100 && x < 300, 400, 400);
        Check(straight.BankX(false, 0) == 100 && straight.BankX(true, 399) == 300 && straight.Slope(200) == 0, "straight bankX");
        Check(straight.BankX(false, 500) == 100 && straight.BankX(false, -5) == 100, "rows of the mirrored copy and beyond");
        var slanted = RiverBanks.Find((x, y) => x >= 100 - y / 10 + 40 && x < 300 - y / 10 + 40, 400, 400);
        Check(Math.Abs(slanted.BankX(false, 200) - 120) <= 1 && Math.Abs(slanted.BankX(true, 100) - 330) <= 1, "slanted bankX");
        Check(Near(slanted.Slope(200), -0.1, 0.01), "slope " + slanted.Slope(200));
        Check(slanted.LandX(false, 190, 210) == slanted.BankX(false, 210) && slanted.LandX(true, 190, 210) == slanted.BankX(true, 190), "land in several rows");
        var notch = RiverBanks.Find((x, y) => x >= (y == 200 ? 160 : 100) && x < 300, 400, 400);
        Check(notch.BankX(false, 200) == 100, "a stone makes no notch");
        var gap = RiverBanks.Find((x, y) => y != 50 && y != 0 && x >= 100 && x < 300, 400, 400);
        Check(gap.BankX(false, 0) == 100 && gap.BankX(true, 50) == 300, "rows without water");
        Check(RiverBanks.Find((x, y) => false, 400, 400) == null, "no river");

        var place = BridgeRows.At(straight, 200, 0.12f, 0, 6, 0.17f);
        Check(place.Tilt == 0 && Near(place.Left, 76) && Near(place.Right, 324) && place.Uneven < 0.01f && place.Scale == 1, "bridge over a straight river");
        place = BridgeRows.At(straight, 200, 0.12f, 40, 6, 0.17f);
        Check(Near(place.Left, 60) && Near(place.Right, 340), "at least 40 px onto each bank");
        place = BridgeRows.At(slanted, 200, 0.12f, 0, 6, 0.17f);
        Check(Near(place.Tilt, -5.71, 0.2) && place.Uneven < 3, "tilt follows the river " + place.Tilt + " " + place.Uneven);
        Check(Near(BridgeRows.At(slanted, 200, 0.12f, 0, 2, 0.17f).Tilt, -2) && BridgeRows.At(slanted, 200, 0.12f, 0, 0, 0.17f).Tilt == 0, "tilt is limited");

        // Flat bridges: the banks are read where the ends touch the ground, a little under the middle.
        var flat = BridgeRows.At(slanted, 200, 0.12f, 0, 0, 0.17f);
        int down = (int)Math.Round(flat.Width * 0.17f * BridgeRows.Ground);
        Check(flat.Tilt == 0 && Math.Abs((slanted.BankX(false, 200 + down) - flat.Left) - (flat.Right - slanted.BankX(true, 200 + down))) < 0.01f, "flat bridge, equal ends on a slanted river");

        // Two bridges: one base size, each scaled within the limits, always reaching far enough.
        var wide = RiverBanks.Find((x, y) => x >= 100 && x < (y >= 300 ? 360 : 300), 400, 400);
        var pair = BridgeRows.Fit(wide, new[] { 100, 340 }, 0.12f, 20, 0.85f, 1.15f, 0, 0.17f);
        Check(pair[0].BaseWidth == pair[1].BaseWidth && Near(pair[0].BaseWidth, (pair[0].Width + pair[1].Width) / 2), "one base size");
        Check(pair.All(p => p.Scale > 0.849f && p.Scale < 1.151f) && pair[1].Width > pair[0].Width, "scaled to their rivers " + pair[0].Scale + " " + pair[1].Scale);
        Check(Near(100 - pair[0].Left, pair[0].Right - 300) && Near(100 - pair[1].Left, pair[1].Right - 360) && 100 - pair[0].Left >= 20, "equal reach");
        var tight = BridgeRows.Fit(wide, new[] { 100, 340 }, 0.12f, 20, 0.99f, 1.01f, 0, 0.17f);
        Check(100 - tight[0].Left >= 19.99f && 100 - tight[1].Left >= 19.99f && Near(100 - tight[1].Left, tight[1].Right - 360), "limits never leave an end in the water");
        Check(BridgeRows.Trouble(pair, 0.35f, 200) == null && BridgeRows.Trouble(pair, 0.08f, 200).Contains("differ") && BridgeRows.Trouble(pair, 0.35f, 250).Contains("close"), "trouble with the rows");
        Check(BridgeRows.PictureScale(5.3f, 14.41f) == 5.3f / 14.41f, "picture scale");

        // Drawing order: lower feet are nearer and drawn over; the ranks keep the parts of one object in order.
        Check(DepthOrder.Of(-1, 3) > DepthOrder.Of(0, 3) && DepthOrder.Of(0, 3) > DepthOrder.Of(1, 3), "lower = over");
        Check(DepthOrder.Of(0, 4) == DepthOrder.Of(0, 3) + 1 && DepthOrder.Of(-0.01f, 0) > DepthOrder.Of(0, 9), "animals over their bridge, the nearer object over everything of the farther");
        Check(DepthOrder.Of(5.12f, 0) > -99 && DepthOrder.Of(-15.36f, 9) <= DepthOrder.Highest && DepthOrder.Of(-15.36f, 0) < DepthOrder.Floating && DepthOrder.Floating < DepthOrder.Texts && DepthOrder.Texts < 32767, "inside the limits");
        Check(Enumerable.Range(0, 10).All(k => DepthOrder.RankOf(DepthOrder.Of(-3.7f, k)) == k && DepthOrder.RankOf(k) == k), "the rank is kept");
        Check(DepthOrder.RankOf(-100) < 0 && DepthOrder.RankOf(DepthOrder.Floating) < 0, "background and icons are left alone");

        var list = new System.Collections.Generic.List<TapCandidate>
        {
            new TapCandidate(5, true, "bridge"), new TapCandidate(9, false, "miss"), new TapCandidate(8, true, "tree"), new TapCandidate(8, true, "second")
        };
        Check((string)TapPick.Top(list) == "tree", "the highest hit object");
        Check(TapPick.Top(new System.Collections.Generic.List<TapCandidate> { new TapCandidate(1, false, "a") }) == null, "nothing hit");
        var pic = new byte[20 * 20];
        for (int y = 5; y < 8; y++) for (int x = 2; x < 18; x++) pic[y * 20 + x] = 255; // a thin deck
        var whole = new PixelBox { X = 0, Y = 0, Width = 20, Height = 20 };
        Check(TapPick.OnPicture(pic, 20, whole, 10, 6, 0) && !TapPick.OnPicture(pic, 20, whole, 10, 12, 1) && TapPick.OnPicture(pic, 20, whole, 10, 9, 3), "only the visible strip, with a little reach");
        Check(!TapPick.OnPicture(pic, 20, whole, -30, 6, 2) && !TapPick.OnPicture(pic, 20, new PixelBox { X = 0, Y = 10, Width = 20, Height = 10 }, 10, 1, 1), "outside the box");

        var spots2 = new System.Collections.Generic.List<ForestSpot> { new ForestSpot { X = 0, Row = 0 }, new ForestSpot { X = 50, Row = 80 }, new ForestSpot { X = 300, Row = 0 } };
        Check(ForestMath.Nearest(spots2, 60, 90) == 1 && ForestMath.Nearest(spots2, 280, 10) == 2 && ForestMath.Nearest(new ForestSpot[0], 0, 0) == -1, "working tree");
        Check(ForestMath.AwayFromWater(500, 520, 60) == 460 && ForestMath.AwayFromWater(100, 520, 60) == 100, "distance from the water");
        Check(ForestMath.Variation(3, 1, 2).Scale == ForestMath.Variation(3, 1, 2).Scale, "same every start");

        Check(ZoomMath.Clamp(0.1f, 0.7f, 2) == 0.7f && ZoomMath.Clamp(9, 0.7f, 2) == 2 && ZoomMath.Clamp(float.NaN, 0.7f, 2) == 0.7f && ZoomMath.Clamp(1.3f, 0.7f, 2) == 1.3f, "zoom limits");
        float cam2 = ZoomMath.Around(10, 14, 1, 2);
        Check(Math.Abs(cam2 - 12) < 1e-4 && Math.Abs((14 - cam2) * 2 - 4) < 1e-4, "zoom around the fingers");
        float z = 1; for (int i = 0; i < 200; i++) z = ZoomMath.Ease(z, 2, 12, 0.016f);
        Check(z == 2 && ZoomMath.Ease(1, 2, 12, 0.016f) > 1 && ZoomMath.Ease(1, 2, 12, 0.016f) < 2, "smooth zoom");
        var pan = new PanCamera();
        foreach (float zz in new[] { 0.7f, 1f, 2f })
        {
            float hw = 5 / zz, hh = 2.8125f / zz;
            pan.X = -1000; pan.Y = 1000;
            pan.SetBounds(-23.04f, 23.04f, -15.36f, 5.12f, hw, hh);
            Check(Math.Abs(pan.X - hw + 23.04f) < 1e-3 && Math.Abs(pan.Y + hh - 5.12f) < 1e-3, "corner at zoom " + zz);
            pan.X = 1000; pan.Y = -1000;
            pan.SetBounds(-23.04f, 23.04f, -15.36f, 5.12f, hw, hh);
            Check(Math.Abs(pan.X + hw - 23.04f) < 1e-3 && Math.Abs(pan.Y - hh + 15.36f) < 1e-3, "other corner at zoom " + zz);
        }
        string zc = File.ReadAllText(config).Replace("\r\n", "\n");
        foreach (string line in new[] { "minZoom: 0.4", "maxZoom: 2", "startZoom: 0.57", "treeWaterMargin: 60" })
            Check(zc.Contains("\n  " + line + "\n"), "asset " + line);

        // Text that must stay on a sign.
        Check(TextFit.Size(10, 100, 20, 50, 20, 4, 14) == 5 && TextFit.Size(10, 25, 40, 50, 20, 4, 14) == 5, "shrinks to the tighter side");
        Check(TextFit.Size(10, 10, 5, 50, 20, 4, 14) == 14 && TextFit.Size(10, 900, 20, 50, 20, 4, 14) == 4 && TextFit.Size(10, 0, 0, 50, 20, 4, 14) == 14, "within the limits");
        // Rows of the resource counter.
        var rows = HudRows.Layout(new float[] { 100, 100, 100 }, 250, 20);
        Check(rows[0].Row == 0 && rows[1].Row == 0 && rows[2].Row == 1 && rows[0].X == -60 && rows[1].X == 60 && rows[2].X == 0, "centred rows");
        Check(HudRows.Layout(new float[0], 250, 20).Length == 0 && HudRows.Layout(new float[] { 400 }, 250, 20)[0].Row == 0, "edge cases");
        // Texts of the interface.
        Check(Texts.Get("hud.level", 3) == "Level 3" && Texts.Get("market.button") == "Market" && Texts.Get("no.such") == "no.such", "texts");
        var used = new System.Collections.Generic.HashSet<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(Path.GetDirectoryName(config), "..", "Scripts"), "*.cs"))
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), @"Texts\.Get\(([^;]*)"))
            {
                // Only the first argument holds keys (it may choose between two).
                string argument = System.Text.RegularExpressions.Regex.Match(m.Groups[1].Value, @"^(""[^""]*""|[^,)]*\?\s*""[^""]*""\s*:\s*""[^""]*"")").Value;
                foreach (System.Text.RegularExpressions.Match k in System.Text.RegularExpressions.Regex.Matches(argument, @"""([a-z]+\.[A-Za-z]+)""")) used.Add(k.Groups[1].Value);
            }
        foreach (string key in used) Check(Texts.Has(key), "text key " + key);
        Check(used.Count > 45, "keys found " + used.Count);

        // Market: one number under an icon, none for a locked resource.
        Check(MarketLogic.CellNumber(true, false, 12, 0, false, 1) == "" && MarketLogic.CellNumber(false, false, 12, 6, true, 3) == "", "locked: no numbers at all");
        Check(MarketLogic.CellNumber(true, true, 12, 0, false, 1) == "12", "give: what you own");
        Check(MarketLogic.CellNumber(false, true, 99, 2, false, 5) == "2" && MarketLogic.CellNumber(false, true, 99, 2, true, 5) == "10", "get: what you receive");
        Check(MarketLogic.CellNumber(false, true, 99, 0, false, 1) == "", "get: nothing without a trade");

        var queue = new MessageQueue(3, 0.25f);
        Check(queue.Tick(0.1f) == 0 && queue.Current == null, "no message");
        queue.Add("a"); queue.Add("b"); queue.Add("");
        float first = queue.Tick(0);
        Check(queue.Current == "a" && first < 0.3f && queue.Tick(0.5f) == 1, "fades in, one at a time");
        float t = 0; while (queue.Current == "a" && t < 5) { queue.Tick(0.05f); t += 0.05f; }
        Check(queue.Current == "b" && t < 1.7f, "the next one, sooner when others wait");
        float last = 1; for (int i = 0; i < 57; i++) last = queue.Tick(0.05f);
        Check(queue.Current == "b" && last < 0.7f, "fades out " + last);
        for (int i = 0; i < 10; i++) queue.Tick(0.05f);
        Check(queue.Current == null, "gone");

        // Tree and house.
        Check(VillageLayout.HouseX(185, 119, 436, 125, 268, 0.15f) == 436 - 125 - 0.15f * 268 - 119, "house moves left");
        float house = VillageLayout.HouseX(185, 119, 436, 125, 268, 0.15f);
        Check(436 - 125 - (house + 119) >= 0.15f * 268 - 0.001f, "gap of 15% of the tree width");
        Check(VillageLayout.HouseX(50, 119, 436, 125, 268, 0.15f) == 50, "far enough already");
        Check(VillageLayout.HouseX(185, 119, 436, 125, 268, -1) == 185 || VillageLayout.HouseX(185, 119, 436, 125, 268, -1) == 436 - 125 - 119, "no negative gap");
        string world = File.ReadAllText(config).Replace("\r\n", "\n");
        foreach (string line in new[] { "maxBridgeTilt: 0", "bridgeScaleMin: 0.85", "messageGap: 60", "minWorldLabelPixels: 14", "bridgeScaleMax: 1.15", "bridgeWidthTolerance: 0.08", "bridgeMinReach: 40", "minBridgeSpacing: 230", "minTreeHouseGap: 0.15", "treeBankGap: 40" })
            Check(world.Contains("\n  " + line + "\n"), "asset " + line);

        var ramp = new BridgeRamp(0.2f);
        Check(BridgeDeck.Rise(ramp, 0) == 0 && BridgeDeck.Rise(ramp, 1) == 0 && Near(BridgeDeck.Rise(ramp, 0.1f), 0.5) && Near(BridgeDeck.Rise(ramp, 0.2f), 1)
              && BridgeDeck.Rise(ramp, 0.5f) == 1 && Near(BridgeDeck.Rise(ramp, 0.9f), 0.5), "ramp profile");
        Check(BridgeDeck.Rise(ramp, -0.3f) == 0 && BridgeDeck.Rise(ramp, 1.3f) == 0, "on land past the ends");
        Check(BridgeDeck.Rise(null, 0) == 1 && BridgeDeck.Rise(new BridgeRamp(0), 0) == 1, "no ramp");
        Check(Near(BridgeDeck.Above(80, ramp, 0.5f), 80) && Near(BridgeDeck.Above(80, ramp, 0.1f), 40) && BridgeDeck.Above(80, ramp, 0) == 0, "deck over the ground");
        var ramps = new[] { ramp, new BridgeRamp(0.1f) };
        Check(DeckProfile.ForLevel(ramps, 1) == ramp && DeckProfile.ForLevel(ramps, 2) == ramps[1] && DeckProfile.ForLevel(ramps, 9) == ramps[1] && DeckProfile.ForLevel(ramps, 0) == ramp && DeckProfile.ForLevel(null, 1) == null, "ramp of a level");

        string c = File.ReadAllText(config);
        var values = Regex.Matches(c, @"rampLength: ([\d.]+)").Cast<Match>().Select(m => new BridgeRamp(float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))).ToArray();
        Check(values.Length == 5 && !c.Contains("rampDrop"), "five ramps in the asset");
        Check(values.Select(r => r.rampLength).SequenceEqual(new[] { 0.27f, 0.25f, 0.15f, 0.18f, 0.16f }), "asset ramps");
        var levels = BridgeDefaults.Levels();
        Check(levels.Select(l => l.deckHeight).SequenceEqual(new[] { 96f, 84f, 42f, 44f, 72f }), "deck height of each level");
        Check(levels.Select(l => l.groundLine).SequenceEqual(new[] { 14f, 13f, 34f, 45f, 30f }), "ground line of each level");
        Check(levels.Select(l => l.frontHeight).SequenceEqual(new[] { 0f, 0f, 0f, 46f, 70f }), "only levels 4 and 5 have a front rail");
        // The pictures changed, the game of the bridges did not.
        Check(string.Join(" ", levels.Select(l => l.woodCost + "/" + l.buildSeconds + "/" + l.maxBuilders + "/" + l.xpReward + "/" + l.tollIntervalSeconds + "/" + l.tollPerCrossing.ToString(System.Globalization.CultureInfo.InvariantCulture)))
              == "50/240/5/30/20/0.6 120/480/5/50/15/0.5 200/900/8/80/15/0.44 500/1800/5/120/15/0.47 1200/3600/5/200/12/0.4", "bridge logic unchanged");
        const float drop = 12f; // the feet drop (0.04 units) in picture pixels
        for (int i = 0; i < 5; i++)
        {
            BridgeLevel level = levels[i];
            byte[] alpha = File.ReadAllBytes(Path.Combine(bin, "bridge" + (i + 1) + ".bin"));
            WorldMapMath.TryBoundingBox(alpha, 1536, 1024, 40, out PixelBox box);
            // The feet are always on the picture, on the flat deck and on both ramps.
            bool solid = true, seen = true;
            for (int k = 2; k <= 98; k++)
            {
                float u = k / 100f, above = BridgeDeck.Above(level.deckHeight, values[i], u);
                int x = box.X + box.Width * k / 100;
                foreach (float at in new[] { above - 2, above - drop })
                {
                    int y = box.Y + (int)(level.groundLine + Math.Max(at, 2 - level.groundLine));
                    solid &= alpha[y * 1536 + x] > 40;
                }
                if (u >= BridgeDeck.Buried && u <= 1 - BridgeDeck.Buried) seen &= BridgeDeck.Cover(u, above, level.groundLine) == 1;
                seen &= u < 0.02f || u > 0.98f || BridgeDeck.Cover(u, above + 6, level.groundLine) == 1;
            }
            Check(solid, "feet on the picture " + (i + 1));
            Check(seen, "the walking surface is never under the bank " + (i + 1));
            Check(level.groundLine > 0 && level.groundLine + level.deckHeight < box.Height, "deck inside the picture " + (i + 1));
            // The very ends go under the ground, the middle does not.
            Check(BridgeDeck.Cover(0.001f, -level.groundLine + 1, level.groundLine) == 0 && BridgeDeck.Cover(0.999f, -level.groundLine + 1, level.groundLine) == 0
                  && BridgeDeck.Cover(0.5f, -level.groundLine + 1, level.groundLine) == 1, "the bank covers the ends " + (i + 1));
            // The front rail is over the feet of the flat deck, never over the whole walker, never on the ramps.
            float feet = level.deckHeight - drop;
            Check(BridgeDeck.Front(0.5f, values[i], feet - 1, level.frontHeight) == (level.frontHeight > 0 ? 1 : 0)
                  && BridgeDeck.Front(0.5f, values[i], level.deckHeight + 10, level.frontHeight) == 0
                  && BridgeDeck.Front(0.05f, values[i], 0, level.frontHeight) == 0, "front rail " + (i + 1));
        }

        TollDisplay.Clear();
        int changes = 0;
        Action count = () => changes++;
        TollDisplay.Changed += count;
        var pay = new double[ResourceWallet.TypeCount]; pay[(int)ResourceType.Nuts] = 3;
        Check(TollDisplay.Shown(ResourceType.Nuts, 10) == 10, "nothing held");
        TollDisplay.Hold(pay); TollDisplay.Hold(pay);
        Check(TollDisplay.Shown(ResourceType.Nuts, 10) == 4 && TollDisplay.Shown(ResourceType.Wood, 10) == 10, "waits for the animals");
        Check(TollDisplay.Shown(ResourceType.Nuts, 2) == 0, "never below zero");
        TollDisplay.Release(pay);
        Check(TollDisplay.Shown(ResourceType.Nuts, 10) == 7, "one has paid");
        TollDisplay.Release(pay); TollDisplay.Release(pay);
        Check(TollDisplay.Shown(ResourceType.Nuts, 10) == 10 && changes == 5, "all paid");
        TollDisplay.Hold(pay); TollDisplay.Clear(); TollDisplay.Hold(null);
        Check(TollDisplay.Shown(ResourceType.Nuts, 10) == 10, "cleared");
        TollDisplay.Changed -= count;
    }
}
