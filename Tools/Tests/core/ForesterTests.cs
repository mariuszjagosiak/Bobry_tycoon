using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BeaverTown;

// The levels of the Forester's Nursery: the numbers, building and upgrading, what a trip gets, the save.
static class ForesterTests
{
    public static int checks, failed;
    static readonly GameBalanceData B = new GameBalanceData();

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failed++; Console.WriteLine("FAIL: " + what); }
    }

    static bool Near(double a, double b) => Math.Abs(a - b) < 1e-9;

    static ResourceWallet Full(int level)
    {
        var wallet = new ResourceWallet();
        wallet.CapacityProvider = t => B.StorageCapacity(t, level);
        wallet.AddUpToLimit(ResourceType.Wood, 1e9);
        wallet.AddUpToLimit(ResourceType.Clay, 1e9);
        return wallet;
    }

    public static void Run(string balancePath, string configPath)
    {
        Numbers(balancePath);
        Building();
        Trips();
        Saves();
        Files(configPath);
    }

    static void Numbers(string balancePath)
    {
        ForesterRules r = B.GetForesterRules();
        Check(r.MaxLevel == 5, "five levels");
        Check(r.Workplaces.SequenceEqual(new[] { 2, 3, 4, 5, 6 }), "workplaces");
        Check(r.WoodFactors.SequenceEqual(new[] { 1.10, 1.25, 1.40, 1.60, 1.85 }), "wood factors");
        Check(r.TimeFactors.SequenceEqual(new[] { 0.95, 0.85, 0.75, 0.65, 0.55 }), "time factors");
        Check(ForesterLogic.Problems(r, B.StorageCapacity).Count == 0, string.Join("; ", ForesterLogic.Problems(r, B.StorageCapacity)));
        for (int level = 1; level <= 5; level++)
        {
            List<OrderRequirement> cost = r.Cost(level);
            foreach (OrderRequirement c in cost)
                Check(c.amount > 0 && c.amount <= B.StorageCapacity(c.resource, r.PlayerLevels[level - 1]), "level " + level + ": the store of player level " + r.PlayerLevels[level - 1] + " holds " + c.amount + " " + c.resource);
            Check(cost.Any(c => c.resource == ResourceType.Wood) && cost.Any(c => c.resource == ResourceType.Clay) == level >= 3 && cost.All(c => c.resource == ResourceType.Wood || c.resource == ResourceType.Clay),
                  "level " + level + ": wood, and clay from level 3");
            Check(r.Seconds(level) <= B.maxBuildSeconds && (level == 1 || r.Seconds(level) > r.Seconds(level - 1)), "level " + level + ": a longer time, inside the limit");
        }
        Check(ForesterLogic.Picture(1) == 1 && ForesterLogic.Picture(2) == 1 && ForesterLogic.Picture(3) == 2 && ForesterLogic.Picture(4) == 2 && ForesterLogic.Picture(5) == 3, "the pictures of the levels");
        // The check of the numbers finds what is wrong.
        ForesterRules bad = B.GetForesterRules();
        bad.WoodCosts = new double[] { 201, 160, 240, 340, 460 };
        Check(ForesterLogic.Problems(bad, B.StorageCapacity).Count == 1, "a cost over the store is found");
        // The asset has no own (older) numbers for it: the ones of the code count.
        Check(!File.ReadAllText(balancePath).Contains("forester"), "GameBalance.asset: if it has numbers of the nursery now, this test must read them");
    }

    static void Building()
    {
        ForesterRules r = B.GetForesterRules();
        var d = new ForesterData();
        Check(!d.IsUsable && ForesterLogic.WhyNot(d, r, new ResourceWallet(), 1) == "resources", "no wood, no building");
        long now = 1000;
        for (int level = 1; level <= 5; level++)
        {
            int player = r.PlayerLevels[level - 1];
            if (player > 1) Check(ForesterLogic.WhyNot(d, r, Full(player - 1), player - 1) == "player level", "level " + level + " waits for player level " + player);
            ResourceWallet wallet = Full(player);
            double wood = wallet.Get(ResourceType.Wood), clay = wallet.Get(ResourceType.Clay);
            Check(ForesterLogic.TryStart(d, r, wallet, player, now, out string error), "level " + level + " starts with a full store: " + error);
            Check(Near(wood - wallet.Get(ResourceType.Wood), r.WoodCosts[level - 1]) && Near(clay - wallet.Get(ResourceType.Clay), r.ClayCosts[level - 1]), "level " + level + ": the cost is taken");
            Check(!d.IsUsable && d.State == (level == 1 ? BuildingState.Building : BuildingState.Upgrading), "level " + level + ": not usable while it is built");
            Check(ForesterLogic.Workplaces(d, r) == 0 && ForesterLogic.WoodFactor(d, r) == 1.0 && ForesterLogic.TimeFactor(d, r) == 1.0, "level " + level + ": no bonus while it is built");
            Check(!ForesterLogic.TryStart(d, r, Full(player), player, now, out _), "not twice at the same time");
            Check(!ForesterLogic.Finish(d, now + r.Seconds(level) - 1), "not before its time");
            Check(!ForesterLogic.Finish(d, now + r.Seconds(level), _ => false) && d.Working, "a long time waits for the network");
            Check(ForesterLogic.Remaining(d, now + 1e9) == 0.0, "never less than nothing left");
            now += r.Seconds(level);
            Check(ForesterLogic.Finish(d, now) && d.level == level && d.IsUsable && !d.Working, "level " + level + " stands");
            Check(ForesterLogic.Workplaces(d, r) == r.Workplaces[level - 1] && ForesterLogic.WoodFactor(d, r) == r.WoodFactors[level - 1] && ForesterLogic.TimeFactor(d, r) == r.TimeFactors[level - 1], "level " + level + ": its numbers");
        }
        Check(ForesterLogic.Next(d, r) == 0 && ForesterLogic.WhyNot(d, r, Full(9), 9) == "highest level", "five is the highest");
        // A clock that went back does not make the work longer.
        var back = new ForesterData();
        ForesterLogic.TryStart(back, r, Full(1), 1, 100000, out _);
        ForesterLogic.Finish(back, 500);
        Check(back.buildEndUtc == 500 + r.Seconds(1), "clock back");
    }

    static void Trips()
    {
        ForesterRules r = B.GetForesterRules();
        var none = new ForesterData();
        Check(ForesterLogic.PlacesFor(none, r, 0, 5) == 0 && ForesterLogic.LoadFactor(none, r, 0, 10) == 1.0 && ForesterLogic.TimeFactor(none, r) == 1.0, "not built: the forest as before");
        double before = 1.0;
        for (int level = 1; level <= 5; level++)
        {
            var d = new ForesterData { level = level };
            int places = r.Workplaces[level - 1];
            Check(ForesterLogic.PlacesFor(d, r, 0, 5) == Math.Min(5, places), "level " + level + ": never more than the beavers there are");
            Check(ForesterLogic.PlacesFor(d, r, places, 3) == 0 && ForesterLogic.PlacesFor(d, r, places + 4, 3) == 0, "level " + level + ": the places are taken");
            Check(ForesterLogic.PlacesFor(d, r, places - 1, 3) == 1, "level " + level + ": one place is left");
            Check(Near(ForesterLogic.LoadFactor(d, r, 10, 10), r.WoodFactors[level - 1]), "level " + level + ": all at a workplace");
            Check(Near(ForesterLogic.LoadFactor(d, r, 5, 10), 1.0 + (r.WoodFactors[level - 1] - 1.0) / 2.0), "level " + level + ": half of them");
            double five = ForesterLogic.LoadFactor(d, r, ForesterLogic.PlacesFor(d, r, 0, 5), 5) / ForesterLogic.TimeFactor(d, r);
            Check(five > before + 0.05, "level " + level + ": clearly more wood in a minute than before (level 1: than without it)");
            before = five;
        }
        var above = new ForesterData { level = 9 };
        Check(ForesterLogic.Workplaces(above, r) == 6 && ForesterLogic.Next(above, r) == 0, "a level above the highest counts as the highest");

        // The beavers in the forest: only wood, only those still out.
        var logic = new TripLogic();
        logic.Trips.Add(new Trip { id = 1, startUtc = 0, endUtc = 100, resource = ResourceType.Wood, beaverIds = { 1, 2 } });
        logic.Trips.Add(new Trip { id = 2, startUtc = 0, endUtc = 100, resource = ResourceType.Clay, beaverIds = { 3 } });
        Check(logic.BeaversOut(ResourceType.Wood, 50) == 2 && logic.BeaversOut(ResourceType.Clay, 50) == 1 && logic.BeaversOut(ResourceType.Wood, 100) == 0, "beavers in the forest now");
    }

    static void Saves()
    {
        var save = new SaveData { lastSavedUtc = 100 };
        save.wood = 7;
        save.forester = new ForesterData { level = 2, targetLevel = 3, buildEndUtc = 5000, buildTotalSeconds = 1800 };
        string json = SaveCodec.ToJson(save);
        Check(SaveData.CurrentVersion == 15 && json.Contains("\"forester\""), "version 15 has the nursery");
        Check(SaveCodec.TryParse(json, out SaveData back, out string error) && SaveCodec.ToJson(back) == json, "round trip " + error);
        Check(back.forester.level == 2 && back.forester.targetLevel == 3 && back.forester.buildEndUtc == 5000 && back.forester.buildTotalSeconds == 1800 && !back.forester.IsUsable, "the work goes on after loading");

        // Version 14 had no nursery: it is not built, the rest is kept, and it is written as 15.
        save.forester = null;
        string plain = SaveCodec.ToJson(save);
        int from = plain.IndexOf("\"forester\"", StringComparison.Ordinal);
        string old = plain.Replace("\"version\": 15", "\"version\": 14");
        if (from >= 0) old = System.Text.RegularExpressions.Regex.Replace(old, "\\s*\"forester\": \\{[^}]*\\},?", "");
        Check(!old.Contains("forester"), "an old save without it");
        Check(SaveCodec.TryParse(old, out SaveData v14, out error) && (v14.forester == null || v14.forester.level == 0) && v14.wood == 7, "version 14 loads: " + error);
        Check(v14 != null && SaveCodec.TryParse(SaveCodec.ToJson(v14), out SaveData again, out _) && again.version == 15 && (again.forester == null || again.forester.level == 0), "written as 15, still not built");

        foreach (string bad in new[] { json.Replace("\"level\": 2, \"targetLevel\": 3", "\"level\": -1, \"targetLevel\": 3"), json.Replace("\"buildEndUtc\": 5000", "\"buildEndUtc\": \"x\"") })
            Check(bad != json && !SaveCodec.TryParse(bad, out _, out _), "a broken nursery is refused");
    }

    static void Files(string configPath)
    {
        string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(configPath), "..", "..", ".."));
        string scripts = Path.Combine(root, "Assets", "_Game", "Scripts"), art = Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Smooth");
        Func<string, string> read = name => File.ReadAllText(Path.Combine(scripts, name + ".cs"));
        Check(VillageDefaults.Sources().Any(s => s.id == "foresters_lodge") && read("ForesterManager").Contains("PlaceId = \"foresters_lodge\""), "it stands at the place of its sign");
        for (int picture = 1; picture <= ForesterLogic.Pictures; picture++)
        {
            string file = Path.Combine(art, ForesterLogic.PictureFile(picture) + ".png");
            Check(File.Exists(file) && File.Exists(file + ".meta") && File.ReadAllText(file + ".meta").Contains("isReadable: 1") && File.ReadAllText(file + ".meta").Contains("sRGBTexture: 1"), "the picture " + picture + " and its settings");
        }
        float unit = 2.2f * 47f / 48f * B.foresterPictureScale / 813f, right = B.foresterPictureShift + 1498f * unit * 0.5f;
        // The road to the forest (c1 - c2) runs right of it.
        Check(new MapPaths().nodes.Where(n => n.id == "c1" || n.id == "c2").All(n => n.x > -15f + right + 0.3f), "the road to the forest is right of the nursery: " + right);
        foreach (string key in new[] { "title", "titleLevel", "about", "workplaces", "wood", "time", "next", "playerLevel", "upgrade", "upgrading", "max", "levelUp", "send" })
            Check(Texts.Get("forester." + key) != "forester." + key && !Texts.Get("forester." + key).Any(c => "ąćęłńóśźżĄĆĘŁŃÓŚŹŻ".IndexOf(c) >= 0), "an English text: " + key);
        Check(read("DevInspector").Contains("DevNextForester"), "the button of the Dev panel");
    }
}
