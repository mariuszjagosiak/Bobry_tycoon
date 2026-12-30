using System.IO;
using System.Text.RegularExpressions;
using System;
using System.Collections.Generic;
using System.Linq;
using BeaverTown;

/// <summary>Willow Bend, step A: the one resource Nuts and its migration, clay and flint, plots and quests.</summary>
static class WillowTests
{
    public static int checks, failed;

    static void Check(bool ok, string what)
    {
        checks++;
        if (ok) return;
        failed++;
        Console.WriteLine("FAIL: " + what);
    }

    public static void Run(string asset, string config)
    {
        GreatLodgePlace(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(asset)))), config);
        DoorPictures(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(asset)))));
        MapSigns(asset, config);
        AssetPaths(asset);
        TwoQuests();
        Migration();
        Places(asset);
        DevTools();
        NutsMigration();
        NewSave();
        ClayAndFlint();
        Plots();
        Lodge();
        NoPlayerLevel();
        LodgeBuilding();
        BuilderRoutes();
        GreatLodgeStages();
        LodgeDustLogic();
        Quests();
    }

    static void NutsMigration()
    {
        // A save as version 12 wrote it: acorns apart, an order that gives acorns.
        var before = TripLogic.CreateNew(5, 10).ToSave(7, 100);
        before.nuts = 30;
        before.apples = 1;
        before.mushrooms = 2;
        before.carrots = 3;
        var order = new OrderSlot { slot = 0, state = OrderState.Active, animal = "mouse", xpReward = 10 };
        order.requirements.Add(new OrderRequirement { resource = ResourceType.Wood, amount = 20 });
        order.rewards.Add(new OrderRequirement { resource = ResourceType.Nuts, amount = 3 });
        before.orders = new List<OrderSlot> { order };
        string old = SaveCodec.ToJson(before).Replace("\"version\": 15", "\"version\": 12")
            .Replace("\"nuts\": 30", "\"acorns\": 12.5, \"nuts\": 30").Replace("\"resource\": \"Nuts\"", "\"resource\": \"Acorns\"");
        Check(old.Contains("\"acorns\": 12.5") && old.Contains("\"Acorns\""), "the old save is built");
        bool read = SaveCodec.TryParse(old, out SaveData data, out string error);
        Check(read, "a version 12 save is read: " + error);
        if (!read) return;
        Check(data.nuts == 42.5 && data.clay == 0 && data.flint == 0, "acorns and nuts are added up: " + data.nuts);
        Check(data.wood == 7 && data.apples == 1 && data.mushrooms == 2 && data.carrots == 3, "the rest stays");
        Check(data.orders.Count == 1 && data.orders[0].rewards[0].resource == ResourceType.Nuts, "an order that gave acorns gives nuts");
        Check(data.plots.Count == 0 && data.questsDone.Count == 0, "no plots and quests yet");
        string json = SaveCodec.ToJson(data);
        Check(SaveData.CurrentVersion == 15 && json.Contains("\"version\": 15") && !json.Contains("acorns") && !json.Contains("Acorns"),
              "written as version 14 without acorns");
        Check(SaveCodec.TryParse(json, out SaveData again, out error) && again.nuts == 42.5, "no second adding up: " + error);
    }

    static void NewSave()
    {
        TripLogic trips = TripLogic.CreateNew(5, 10);
        trips.TrySend(2, 100, 300, out _, out _, 0, int.MaxValue, ResourceType.Clay, 0.5);
        SaveData data = trips.ToSave(5, 100);
        data.clay = 11;
        data.flint = 4.5;
        data.plots = new List<PlotData> { new PlotData { id = "burrow", unlocked = true, level = 1 },
                                          new PlotData { id = "squirrel_house", unlocked = true, buildEndUtc = 500, buildTotalSeconds = 120 } };
        data.questsDone = new List<string> { "first_crossing" };
        bool ok = SaveCodec.TryParse(SaveCodec.ToJson(data), out SaveData read, out string error);
        Check(ok, "round trip: " + error);
        if (!ok) return;
        Check(read.clay == 11 && read.flint == 4.5, "clay and flint are saved");
        Check(read.plots.Count == 2 && read.plots[0].level == 1 && read.plots[0].unlocked && read.plots[1].buildEndUtc == 500
              && read.plots[1].buildTotalSeconds == 120, "plots are saved");
        Check(read.questsDone.SequenceEqual(new[] { "first_crossing" }), "quests are saved");
        Check(read.trips.Count == 1 && read.trips[0].resource == ResourceType.Clay && read.trips[0].share == 0.5 && read.trips[0].load == 10,
              "what a trip fetches is saved");
    }

    static void ClayAndFlint()
    {
        var balance = new GameBalanceData();
        Check(balance.ExpeditionShare(ResourceType.Wood) == 1 && balance.ExpeditionShare(ResourceType.Clay) == 0.5
              && balance.ExpeditionShare(ResourceType.Flint) == 0.4 && balance.ExpeditionShare(ResourceType.Nuts) == 0, "what trips can fetch");
        var sources = new ResourceSources(balance.resourceUnlockRules);
        Check(sources.IsResourceAvailable(ResourceType.Clay) && sources.IsResourceAvailable(ResourceType.Flint) && !sources.IsResourceAvailable(ResourceType.Nuts), "clay and flint from the start, without a bridge");
        sources.Unlock(SourceIds.TwigDam);
        Check(sources.IsResourceAvailable(ResourceType.Clay) && sources.IsResourceAvailable(ResourceType.Nuts), "the first bridge opens the nuts");
        var rates = new MarketRates(balance.tradeValues, balance.marketFee);
        Check(rates.Value(ResourceType.Clay) == 3 && rates.Value(ResourceType.Flint) == 4 && rates.Fee == 0.3, "traded with the same fee");

        TripLogic trips = TripLogic.CreateNew(5, 10);
        Check(trips.TrySend(2, 0, 300, out Trip trip, out _, 0, int.MaxValue, ResourceType.Flint, 0.4) && trip.load == 8, "a flint trip carries less");
        var rooms = new double[ResourceWallet.TypeCount]; // no room for wood, some for flint
        rooms[(int)ResourceType.Flint] = 5;
        TripDelivery delivery = trips.Deliver(300, rooms);
        Check(delivery.StoredBy[(int)ResourceType.Flint] == 5 && delivery.StoredBy[(int)ResourceType.Wood] == 0 && trip.load == 3,
              "flint goes into the flint store, the rest waits");
        rooms = new double[ResourceWallet.TypeCount];
        rooms[(int)ResourceType.Flint] = 100;
        delivery = trips.Deliver(301, rooms);
        Check(delivery.StoredBy[(int)ResourceType.Flint] == 3 && trips.Trips.Count == 0 && trips.FreeCount == 5, "all in");
    }

    static VillageState Village(SaveData save = null) => new VillageState(VillageDefaults.Plots(), VillageDefaults.Quests(), save);

    static void Plots()
    {
        var plots = VillageDefaults.Plots();
        Check(plots.Count == 6 && plots.All(p => p.bridgeLevel > 0), "six plots, none on the start bank");
        Check(plots.Count(p => p.bridgeLevel == 1) == 2 && plots.Count(p => p.bridgeLevel == 3) == 2 && plots.Count(p => p.bridgeLevel == 4) == 2,
              "six on the far bank, two by two");
        Check(plots.Select(p => p.id).Distinct().Count() == 6, "ids differ");
        foreach (var (bridge, open, far) in new[] { (0, 0, false), (1, 2, true), (2, 2, true), (3, 4, true), (4, 6, true), (5, 6, true) })
        {
            VillageState s = Village();
            s.Unlock(bridge);
            Check(plots.Count(p => s.Plot(p.id).unlocked) == open && s.FarBankOpen(bridge) == far, "bridge level " + bridge + ": " + open + " plots");
        }

        VillageState state = Village();
        Check(state.Unlock(0).Count == 0 && state.Unlock(1).Count == 2 && state.Unlock(1).Count == 0, "told once");
        state = Village();
        var wallet = new ResourceWallet();
        wallet.Set(ResourceType.Wood, 60);
        Check(!state.TryBuild("squirrel_house", wallet, 0, 100, out string error) && error == "locked", "not before the bridge");
        state.Unlock(1);
        Check(!state.TryBuild("burrow", wallet, 1, 100, out error) && error == "requirement", "the burrow needs the house");
        Check(!state.TryBuild("mouse_house", wallet, 1, 100, out error) && error == "locked", "the mouse house needs bridge 3");
        state.Unlock(4);
        foreach (PlotDef p in plots)
            Check(p.comingSoon == (p.id != "squirrel_house" && p.id != "burrow"), "only the house and the burrow can be built: " + p.id);
        Check(!state.TryBuild("hare_house", wallet, 4, 100, out error) && error == "coming soon", "later buildings are not built yet");
        Check(state.TryBuild("squirrel_house", wallet, 4, 100, out error) && wallet.Get(ResourceType.Wood) == 0, "the house starts: " + error);
        Check(state.Finish(219).Count == 0 && state.Finish(220).Count == 1 && state.Plot("squirrel_house").level == 1, "it takes its time");
        Check(!state.TryBuild("squirrel_house", wallet, 4, 300, out error) && error == "built", "built once");
        Check(!state.TryBuild("burrow", wallet, 4, 300, out error) && error == "resources", "the burrow costs wood and clay");
        wallet.Set(ResourceType.Wood, 40);
        wallet.Set(ResourceType.Clay, 20);
        Check(state.TryBuild("burrow", wallet, 4, 1000, out error), "the burrow starts: " + error);
        state.Finish(500); // the clock went back
        Check(state.Plot("burrow").buildEndUtc == 680, "never longer than the whole building");

        var save = new SaveData();
        state.WriteTo(save);
        VillageState loaded = Village(save);
        Check(loaded.Plot("squirrel_house").level == 1 && loaded.Plot("burrow").Building && loaded.Plot("mouse_house").unlocked,
              "the state comes back from the save");
        Check(loaded.FarBankOpen(0), "an opened far bank stays open");
    }

    static void Lodge()
    {
        var plots = VillageDefaults.Plots();
        Check(plots.Select(p => p.id).SequenceEqual(new[] { "squirrel_house", "burrow", "mouse_house", "hedgehog_house", "hare_house",
              "willow_dam" }), "the plots");
        Check(plots.Select(p => p.bridgeLevel).SequenceEqual(new[] { 1, 1, 3, 3, 4, 4 }), "what opens them");
        Check(!plots.Any(p => VillageDefaults.InLodge(p.id) || VillageDefaults.Retired(p.id)), "no plot for the lodge or a gone building");
        var chambers = VillageDefaults.Chambers();
        Check(chambers.Select(c => c.id).SequenceEqual(new[] { "academy", "workshop", "laboratory", "factory" }), "four chambers");
        Check(chambers.Select(c => c.playerLevel).SequenceEqual(new[] { 3, 5, 7, 0 }) && chambers[3].landPercent == 100, "what opens them");
        Check(!chambers[0].Open(2, 0) && chambers[0].Open(3, 0) && !chambers[1].Open(4, 0) && chambers[1].Open(5, 0)
              && !chambers[2].Open(6, 0) && chambers[2].Open(7, 0) && !chambers[3].Open(99, 99) && chambers[3].Open(1, 100), "chamber rules");
        foreach (ChamberDef c in chambers)
            Check(Texts.Get("chamber." + c.id) != "chamber." + c.id && Texts.Get("chamber." + c.id + ".about") != "chamber." + c.id + ".about", c.id + " has texts");

        // Quests still ask for buildings without a plot; asking makes none, and old plots of a save are dropped.
        var old = new SaveData();
        old.plots = new List<PlotData> { new PlotData { id = "lodge", unlocked = true } };
        VillageState state = Village(old);
        Check(!state.Met(new Requirement(RequirementKind.Building, "academy"), 5), "not built");
        var save = new SaveData();
        state.WriteTo(save);
        Check(save.plots.Count == 0, "no plot from a question");
    }

    static string Show(PlotDef p) => p.id + " " + p.x + " " + p.row + " " + p.bridgeLevel + " " + p.buildSeconds + " " + p.comingSoon + " "
        + string.Join(",", p.cost.Select(c => c.resource + ":" + c.amount)) + " "
        + string.Join(",", p.requirements.Select(r => r.kind + ":" + r.name + ":" + r.level));

    // The paths, the size factor and the walking speed are in GameBalance.asset (visible in the Inspector), with the values the code had as defaults.
    static void AssetPaths(string asset)
    {
        string[] lines = File.ReadAllText(asset).Replace("\r\n", "\n").Split('\n');
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Func<string, List<string>> block = key =>
        {
            var list = new List<string>();
            int i = Array.IndexOf(lines, "  " + key + ":");
            if (i < 0) return list;
            for (i++; i < lines.Length && lines[i].StartsWith("    "); i++) list.Add(lines[i].Substring(4));
            return list;
        };
        Func<List<string>, string, List<string>> sectionOf = (all, key) =>
        {
            var list = new List<string>();
            int i = all.IndexOf(key + ":");
            if (i < 0) return list;
            for (i++; i < all.Count && (all[i].StartsWith("- ") || all[i].StartsWith("  ")); i++) list.Add(all[i]);
            return list;
        };
        Func<List<string>, List<(string a, float x, float y)>> spots = sec =>
        {
            var r = new List<(string, float, float)>();
            for (int i = 0; i + 2 < sec.Count; i += 3) r.Add((sec[i].Substring(sec[i].IndexOf(':') + 2), float.Parse(sec[i + 1].Substring(sec[i + 1].IndexOf(':') + 2), inv), float.Parse(sec[i + 2].Substring(sec[i + 2].IndexOf(':') + 2), inv)));
            return r;
        };
        Func<List<string>, List<(string a, string b)>> edgesOf = sec =>
        {
            var r = new List<(string, string)>();
            for (int i = 0; i + 1 < sec.Count; i += 2) r.Add((sec[i].Substring(sec[i].IndexOf(':') + 2), sec[i + 1].Substring(sec[i + 1].IndexOf(':') + 2)));
            return r;
        };
        Func<List<string>, string, float> number = (all, key) => { string l = all.Find(s => s.StartsWith(key + ": ")); return l == null ? float.NaN : float.Parse(l.Substring(key.Length + 2), inv); };

        List<string> lodge = block("lodgePaths"), map = block("mapPaths");
        var lp = new LodgePaths();
        var ln = spots(sectionOf(lodge, "nodes"));
        Check(ln.Count == lp.nodes.Length && ln.Count > 0, "the asset has the nodes of lodgePaths");
        for (int i = 0; i < Math.Min(ln.Count, lp.nodes.Length); i++) Check(ln[i].a == lp.nodes[i].id && Math.Abs(ln[i].x - lp.nodes[i].x) < 1e-5f && Math.Abs(ln[i].y - lp.nodes[i].y) < 1e-5f, "asset node " + lp.nodes[i].id + " = the code");
        var le = edgesOf(sectionOf(lodge, "edges"));
        Check(le.Count == lp.edges.Length && le.Count > 0, "the asset has the edges of lodgePaths");
        for (int i = 0; i < Math.Min(le.Count, lp.edges.Length); i++) Check(le[i].a == lp.edges[i].a && le[i].b == lp.edges[i].b, "asset edge " + i + " = the code");
        var lw = spots(sectionOf(lodge, "workPoints"));
        Check(lw.Count == lp.workPoints.Length && lw.Count > 0 && Math.Abs(lw[0].y - lp.workPoints[0].y) < 1e-5f, "the asset has the work point corrections");
        var ld = spots(sectionOf(lodge, "doorSpots"));
        Check(ld.Count == lp.doorSpots.Length && ld.Count == 1 && Math.Abs(ld[0].x - lp.doorSpots[0].x) < 1e-5f && Math.Abs(ld[0].y - lp.doorSpots[0].y) < 1e-5f, "the asset has the door spots");
        Check(Math.Abs(number(lodge, "buildingScale") - lp.buildingScale) < 1e-6f && Math.Abs(number(lodge, "workPointGap") - lp.workPointGap) < 1e-6f && Math.Abs(number(lodge, "doorCloseDistance") - lp.doorCloseDistance) < 1e-6f
              && Math.Abs(number(lodge, "doorCloseDelay") - lp.doorCloseDelay) < 1e-6f && Math.Abs(number(lodge, "obstacleSlack") - lp.obstacleSlack) < 1e-6f && Math.Abs(number(lodge, "bottomMargin") - lp.bottomMargin) < 1e-6f, "the numbers of lodgePaths in the asset = the code");

        var mp = new MapPaths();
        var mn = spots(sectionOf(map, "nodes"));
        Check(mn.Count == mp.nodes.Length && mn.Count > 0, "the asset has the nodes of mapPaths");
        for (int i = 0; i < Math.Min(mn.Count, mp.nodes.Length); i++) Check(mn[i].a == mp.nodes[i].id && Math.Abs(mn[i].x - mp.nodes[i].x) < 1e-5f && Math.Abs(mn[i].y - mp.nodes[i].y) < 1e-5f, "asset map node " + mp.nodes[i].id + " = the code");
        var me = edgesOf(sectionOf(map, "edges"));
        Check(me.Count == mp.edges.Length && me.Count > 0, "the asset has the edges of mapPaths");
        for (int i = 0; i < Math.Min(me.Count, mp.edges.Length); i++) Check(me[i].a == mp.edges[i].a && me[i].b == mp.edges[i].b, "asset map edge " + i + " = the code");
        var md = spots(sectionOf(map, "lodgeDoors"));
        Check(md.Count == mp.lodgeDoors.Length && md.Count == 4, "the asset has the four doors of the Great Lodge");
        for (int i = 0; i < Math.Min(md.Count, mp.lodgeDoors.Length); i++) Check(md[i].a == mp.lodgeDoors[i].id && Math.Abs(md[i].x - mp.lodgeDoors[i].x) < 1e-5f && Math.Abs(md[i].y - mp.lodgeDoors[i].y) < 1e-5f, "asset door " + mp.lodgeDoors[i].id + " = the code");
        Check(Math.Abs(number(map, "lodgeFront") - mp.lodgeFront) < 1e-6f && Math.Abs(number(map, "workPointGap") - mp.workPointGap) < 1e-6f && Math.Abs(number(map, "bridgeWorkGap") - mp.bridgeWorkGap) < 1e-6f
              && Math.Abs(number(map, "doorCloseDistance") - mp.doorCloseDistance) < 1e-6f && Math.Abs(number(map, "doorCloseDelay") - mp.doorCloseDelay) < 1e-6f, "the numbers of mapPaths in the asset = the code");
        string speed = Array.Find(lines, l => l.StartsWith("  beaverWalkSpeed: "));
        Check(speed != null && Math.Abs(float.Parse(speed.Substring(19), inv) - 0.9f) < 1e-6f, "beaverWalkSpeed 0.9 is in the asset");
        // The graph of the map: every node has a piece, no piece is twice, the decks join the two banks, a bridge needs its own nodes.
        var ids = new HashSet<string>();
        foreach (PathNode n in mp.nodes) Check(ids.Add(n.id), "map node " + n.id + " is once");
        foreach (PathNode n in mp.nodes) Check(Array.Exists(mp.edges, e => e.a == n.id || e.b == n.id), "map node " + n.id + " has a piece");
        foreach (PathEdge e in mp.edges) Check(ids.Contains(e.a) && ids.Contains(e.b), "the piece " + e.a + " - " + e.b + " has both its ends");
        var seen = new HashSet<string> { mp.nodes[0].id };
        for (bool grown = true; grown;)
        {
            grown = false;
            foreach (PathEdge e in mp.edges)
            {
                if (seen.Contains(e.a) && seen.Add(e.b)) grown = true;
                if (seen.Contains(e.b) && seen.Add(e.a)) grown = true;
            }
        }
        Check(seen.Count == mp.nodes.Length, "the graph of the map is in one piece");
        // A way round a building on the map by the shared mechanism, and one that has no way.
        var wall = new ScreenBox(-1f, -3f, 2f, 4f);
        var wayAround = new List<LodgePoint>();
        Check(PathGraph.MapWay(new MapPaths { nodes = new[] { new PathNode("n", 0f, 4f) }, edges = new PathEdge[0] }, new LodgePoint(-3f, 0f), new LodgePoint(3f, 0f), (p, q) => !PathGraph.Crosses(p, q, wall, 0f), wayAround) && wayAround.Count == 3, "the way goes over the node round the wall");
        Check(!PathGraph.MapWay(new MapPaths { nodes = new PathNode[0], edges = new PathEdge[0] }, new LodgePoint(-3f, 0f), new LodgePoint(3f, 0f), (p, q) => !PathGraph.Crosses(p, q, wall, 0f), wayAround), "no node, no way: the NavMap is the reserve");
        // The work point of a bridge: on the bank, centred on the bridge.
        LodgePoint bank = WorkPoints.Bank(-2.7f, 1.1f, mp.bridgeWorkGap, false);
        Check(Math.Abs(bank.X - (-2.7f - mp.bridgeWorkGap)) < 1e-5f && Math.Abs(bank.Y - 1.1f) < 1e-5f && WorkPoints.Bank(1.6f, 1.1f, 0.6f, true).X > 1.6f, "the work point of a bridge: beside the water, centred on it");
    }

    // The signs on the map come from the plot list: the asset has the new one, and an old one is not used.
    static void MapSigns(string asset, string config)
    {
        string text = File.ReadAllText(asset).Replace("\r\n", "\n");
        var parsed = new List<PlotDef>();
        foreach (string part in text.Substring(text.IndexOf("\n  plots:\n")).Split(new[] { "\n  - id: " }, StringSplitOptions.None).Skip(1))
        {
            Func<string, string> get = key => Regex.Match(part, "\n    " + key + @": (\S+)").Groups[1].Value;
            var p = new PlotDef { id = part.Substring(0, part.IndexOf('\n')), x = int.Parse(get("x")), row = int.Parse(get("row")),
                bridgeLevel = int.Parse(get("bridgeLevel")), buildSeconds = int.Parse(get("buildSeconds")), comingSoon = get("comingSoon") == "1" };
            foreach (Match m in Regex.Matches(part, @"- resource: (\d+)\n\s+amount: (\d+)"))
                p.cost.Add(new OrderRequirement { resource = (ResourceType)int.Parse(m.Groups[1].Value), amount = int.Parse(m.Groups[2].Value) });
            foreach (Match m in Regex.Matches(part, @"- kind: (\d+)\n\s+name: (\w+)\n\s+level: (\d+)"))
                p.requirements.Add(new Requirement((RequirementKind)int.Parse(m.Groups[1].Value), m.Groups[2].Value, int.Parse(m.Groups[3].Value)));
            parsed.Add(p);
        }
        Check(parsed.Select(Show).SequenceEqual(VillageDefaults.Plots().Select(Show)), "asset plots = built-in");
        Check(parsed.Select(p => Texts.Get("building." + p.id)).SequenceEqual(new[] { "Squirrel's House", "Beaver Burrow", "Mouse House",
              "Hedgehog House", "Hare House", "Great Willow Dam" }), "six signs and their names");
        Check(!parsed.Any(p => VillageDefaults.InLodge(p.id)), "no sign of the lodge, academy or workshop");
        Sides(config);

        // The list the editor still had in memory: the lodge, the academy and the workshop on plots.
        var stale = new List<PlotDef> { new PlotDef { id = "lodge" }, new PlotDef { id = "academy" }, new PlotDef { id = "workshop" },
                                        new PlotDef { id = "squirrel_house" } };
        Check(VillageDefaults.Current(stale).Select(Show).SequenceEqual(VillageDefaults.Plots().Select(Show)), "an old list is not used");
        Check(VillageDefaults.Current((List<PlotDef>)null).Count == 6 && VillageDefaults.Current(new List<PlotDef>()).Count == 6, "no list: the built-in one");
        Check(VillageDefaults.Current(parsed) == parsed, "the tuned list of the asset is used");
        var balance = new GameBalanceData { plots = stale };
        Check(balance.GetPlots().Count == 6 && !balance.GetPlots().Any(p => VillageDefaults.InLodge(p.id)), "the game gets no old signs");

        // Every name fits the board in the letters of the bridge signs (no wrapping).
        float scale = float.Parse(Regex.Match(File.ReadAllText(config), @"signScale: ([\d.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        float high = 1.3f * scale, wide = high * 1230f / 1100f;
        float fieldWide = wide * 0.85f * 1220f / 1230f * 48f, fieldHigh = high * 0.70f * 475f / 1100f * 48f;
        foreach (string name in parsed.Select(p => Texts.Get("building." + p.id))
                     .Concat(VillageDefaults.Sources().Select(s => Texts.Get("source." + s.id))))
            foreach (string line in new[] { name, Texts.Get("common.locked") })
            {
                float perSize = line.Length * WorldLabel.Letter;
                float size = Readability.SignFontSize(fieldWide, fieldHigh, perSize, 0f);
                Check(size >= 6f && size * perSize <= fieldWide + 0.01f && size * Readability.SignBlock <= fieldHigh + 0.01f, "fits the board: " + line + " " + size);
            }
    }

    // First Crossing and A New Shore, played through, with an old save that has the old plots.
    static void TwoQuests()
    {
        var old = new SaveData();
        old.plots = new List<PlotData> { new PlotData { id = "lodge", unlocked = true }, new PlotData { id = "academy", unlocked = true },
                                         new PlotData { id = "workshop", unlocked = true } };
        bool read = SaveCodec.TryParse(SaveCodec.ToJson(TripLogic.CreateNew(5, 10).ToSave(0, 100)), out SaveData data, out string error);
        Check(read, "a save: " + error);
        VillageState s = Village(old);
        var wallet = new ResourceWallet();
        wallet.Set(ResourceType.Wood, 100);
        wallet.Set(ResourceType.Clay, 20);
        Check(s.Plots.All(p => !VillageDefaults.InLodge(p.id)), "an old save brings no old signs");
        s.Unlock(0);
        Check(s.CompleteQuests(0).Count == 0 && s.ActiveQuest.id == "first_crossing", "quest 1 is open");
        s.Unlock(1);
        Check(s.CompleteQuests(1).Single().id == "first_crossing", "quest 1: First Crossing");
        Check(s.TryBuild("squirrel_house", wallet, 1, 100, out error), "house: " + error);
        s.Finish(220);
        Check(s.CompleteQuests(1).Count == 0 && s.TryBuild("burrow", wallet, 1, 300, out error), "burrow: " + error);
        s.Finish(480);
        Check(s.CompleteQuests(1).Single().id == "new_shore" && s.ActiveQuest.id == "great_lodge", "quest 2: A New Shore");
    }

    // Sources on the left bank, buildings on the right one, each sign in its own square of the dev grid.
    static void Sides(string config)
    {
        string c = File.ReadAllText(config);
        float cell = float.Parse(Regex.Match(c, @"devGridCell: ([\d.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        float scale = float.Parse(Regex.Match(c, @"signScale: ([\d.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        WorldMapMath.Bounds(1536, 1024, 100f, out float minX, out _, out _, out float maxY);
        Func<float, float, string> square = (x, row) => DevGridMath.Cell(
            DevGridMath.First((x - 768) / 100f, cell) - DevGridMath.First(minX, cell),
            DevGridMath.Last(maxY, cell) - DevGridMath.First((512 - row) / 100f, cell) - 1);

        var plots = VillageDefaults.Plots();
        var sources = VillageDefaults.Sources();
        Check(sources.Select(s => Texts.Get("source." + s.id)).SequenceEqual(new[] { "Forester's Nursery", "Clay Pit", "Flint Field" }), "three sources");
        Check(sources.Select(s => s.goods).SequenceEqual(new[] { ResourceType.Wood, ResourceType.Clay, ResourceType.Flint }),
              "one resource for each place");
        Check(plots.Select(p => square(p.x, p.row)).SequenceEqual(new[] { "O2", "O5", "Q2", "Q5", "S2", "S5" }),
              "squares of the buildings " + string.Join(" ", plots.Select(p => square(p.x, p.row))));
        Check(sources.Select(s => square(s.x, s.row)).SequenceEqual(new[] { "E5", "K10", "G2" }),
              "squares of the sources " + string.Join(" ", sources.Select(s => square(s.x, s.row))));
        Match foot = Regex.Match(c, @"greatLodgeFoot: \{x: ([-\d.]+), y: ([-\d.]+)\}");
        float footX = float.Parse(foot.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), footRow = float.Parse(foot.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        Check(foot.Success && !c.Contains("greatLodgeSpot"), "the foot of the Great Lodge is in the data");
        Check(square(footX, footRow) == "J6", "square of the lodge " + square(footX, footRow));

        float half = 1.3f * scale * 1230f / 1100f * 50f, tall = 1.3f * scale * 100f; // of a sign, map pixels
        Check(plots.All(p => p.x - half > 1000) && sources.All(s => s.x + half < 540), "buildings right of the river, sources left of it");
        var all = plots.Select(p => (p.x, p.row)).Concat(sources.Select(s => (s.x, s.row))).ToList();
        for (int i = 0; i < all.Count; i++)
        {
            for (int k = i + 1; k < all.Count; k++)
                Check(Math.Abs(all[i].x - all[k].x) >= 2 * half || Math.Abs(all[i].row - all[k].row) >= tall, "signs apart " + i + " " + k);
            // The biggest stage is about 486 x 323 pixels over its foot, its name 65 more.
            Check(Math.Abs(all[i].x - footX) >= 243 + half || all[i].row - tall > footRow || all[i].row < footRow - 400, "clear of the lodge " + i);
        }
    }

    // A save with the plots of the version before: the house becomes the Squirrel's House, the rest goes.
    static void Migration()
    {
        foreach (string house in new[] { "house", "beaver_house" })
        {
            var data = TripLogic.CreateNew(5, 10).ToSave(0, 100);
            data.plots = new[] { "market", "storage", house, "brickworks", "sawmill", "watchtower", "empty", "spare_far", "burrow" }
                .Select(id => new PlotData { id = id, unlocked = true, level = id == house ? 1 : 0 }).ToList();
            data.questsDone = new List<string> { "first_crossing" };
            bool ok = SaveCodec.TryParse(SaveCodec.ToJson(data), out SaveData read, out string error);
            Check(ok, "the old ids are read: " + error);
            if (!ok) continue;
            VillageState state = Village(read);
            Check(state.Plot("squirrel_house").level == 1 && state.Plot("squirrel_house").unlocked, "the built house moves: " + house);
            var after = new SaveData();
            state.WriteTo(after);
            Check(after.plots.Select(p => p.id).OrderBy(i => i).SequenceEqual(new[] { "burrow", "squirrel_house" }), "the rest is dropped");
            state.Plot("burrow").level = 1;
            Check(state.CompleteQuests(1).Single().id == "new_shore", "quest 2 counts the moved house");
        }
        var building = new SaveData { plots = new List<PlotData> { new PlotData { id = "beaver_house", unlocked = true, buildEndUtc = 500, buildTotalSeconds = 120 } } };
        Check(Village(building).Plot("squirrel_house").buildEndUtc == 500, "a house under construction goes on");
        Check(SaveData.CurrentVersion == 15, "the save version of the Lodge building time");

        var dam = VillageDefaults.Quests()[7];
        Check(dam.id == "willow_dam" && dam.goals.Single().kind == RequirementKind.Building && dam.goals[0].name == "willow_dam"
              && Texts.Get("building.willow_dam") == "Great Willow Dam", "quest 8 asks for the dam plot");
        var stale = VillageDefaults.Quests();
        stale[1].goals[0].name = "beaver_house";
        Check(VillageDefaults.Current(stale)[1].goals[0].name == "squirrel_house", "an old quest list is not used");
    }

    // One window for each place, no switch and no memory; the signs of the sources stay.
    static void Places(string asset)
    {
        string scripts = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(asset)), "Scripts");
        Func<string, string> read = name => File.ReadAllText(Path.Combine(scripts, name + ".cs"));
        Check(new[] { ResourceType.Wood, ResourceType.Clay, ResourceType.Flint }.Select(t => Texts.Get(ExpeditionPlaces.TitleKey(t)))
              .SequenceEqual(new[] { "Send beavers to the forest", "Send beavers to the clay pit", "Send beavers to the flint field" }), "three titles");
        var balance = new GameBalanceData();
        Check(balance.ExpeditionShare(ResourceType.Wood) == 1.0 && Math.Abs(balance.ExpeditionShare(ResourceType.Clay) - 0.5) < 1e-6
              && Math.Abs(balance.ExpeditionShare(ResourceType.Flint) - 0.4) < 1e-6, "the loads");

        foreach (ResourceType goods in new[] { ResourceType.Wood, ResourceType.Clay, ResourceType.Flint })
        {
            TripLogic logic = TripLogic.CreateNew(5, 10);
            Check(logic.TrySend(2, 100, 60, out Trip trip, out string error, 5, 3, goods, balance.ExpeditionShare(goods)), "sent: " + error);
            Check(SaveCodec.TryParse(SaveCodec.ToJson(logic.ToSave(0, 110)), out SaveData data, out error), "read: " + error);
            Trip back = TripLogic.FromSave(data, 5, 10, 1f).Trips.Single();
            Check(back.resource == goods && back.load == trip.load, "a running trip keeps its resource " + goods);
        }

        string window = read("TripWindows"), manager = read("TripManager"), tap = read("WorldTapInput"), map = read("VillageVisuals");
        Check(!window.Contains("NextGoods") && !window.Contains("goodsButton") && !window.Contains("trip.goods")
              && window.Contains("ShowSend(ResourceType type)") && window.Contains("ResourceIcons.Get(type)"), "no switch in the window");
        Check(!manager.Contains("Goods {") && !manager.Contains("ChooseGoods") && !manager.Contains("ResourceType Goods"), "no last resource is kept");
        Check(tap.Contains("windows.ShowSend(ResourceType.Wood)") && !tap.Contains("ShowSend()"), "the forest always means wood");

        int from = map.IndexOf("void RefreshSources()"), to = map.IndexOf("// ---- the Forester's Nursery", from);
        Check(from > 0 && to > from && !map.Substring(from, to - from).Contains("SetActive"), "the signs of the sources are never hidden");
        string nursery = map.Substring(to, map.IndexOf("// ---- fog", to) - to);
        Check(nursery.Contains("sign.gameObject.SetActive(!stands)") && nursery.Split(new[] { "SetActive(" }, StringSplitOptions.None).Length == 2, "only the sign of the nursery goes, when its building stands (as of a plot)");
        Check(VillageDefaults.Sources().Select(s => Texts.Get("source." + s.id + ".about")).SequenceEqual(new[] { "Wood", "Clay", "Flint" }),
              "what is dug there");
        foreach (SourceDef s in VillageDefaults.Sources())
            Check(Texts.Get("source." + s.id + ".about").Length <= Texts.Get("source." + s.id).Length, "the second line is the short one");
    }

    static void DevTools()
    {
        var table = new List<double> { 100, 250, 450 };
        double xp = 0;
        for (int level = 2; level <= 150; level++)
        {
            xp = XpLogic.AddXp(xp, DevView.XpToNextLevel(xp, table, 1.35));
            Check(XpLogic.LevelFromXp(xp, table, 1.35) == level, "one click, one level: " + level);
        }
        Check(XpLogic.LevelFromXp(30 + DevView.XpToNextLevel(30, table, 1.35), table, 1.35) == 2, "from the middle of a level");

        foreach (string name in new[] { "ProgressCanvas", "HudCanvas", "MarketButtonCanvas", "StorageButtonCanvas", "QuestsButtonCanvas",
                                        "WindowsCanvas", "VillagePanelCanvas", "MarketPanelCanvas", "StoragePanelCanvas" })
            Check(DevView.Hides(name), "hidden: " + name);
        Check(!DevView.Hides("DevCanvas") && !DevView.Hides("ConnectionCanvas"), "the dev panel and the connection screen stay");

        WorldMapMath.Bounds(1536, 1024, 100f, out float minX, out float maxX, out float minY, out float maxY);
        float width = maxX - minX, height = maxY - minY;
        foreach (var (w, h) in new[] { (10f, 5.6f), (12.2f, 5.6f), (7.5f, 5.6f) })
        {
            float zoom = DevView.WholeWorldZoom(0.4f, w / 2, h / 2, width, height);
            Check(w / zoom >= width - 0.001f && h / zoom >= height - 0.001f, "all of the world in view");
            Check(zoom < 0.4f, "farther than the player may go");
        }
    }

    // The building time of the Great Lodge chambers: a beaver walks, works, the building appears, and the time is real time kept in the save.
    static void LodgeBuilding()
    {
        var log = new LodgeBuildLog();
        float elapsed;
        Func<double, double, bool> Near = (a, b) => Math.Abs(a - b) < 0.001;
        Check(log.Stage("academy", 0, 3f, 10f, out elapsed) == LodgeBuildStage.Unknown, "an unknown chamber has no stage");
        log.Start("academy", 100000);
        Check(log.Stage("academy", 100000, 3f, 10f, out elapsed) == LodgeBuildStage.Building && elapsed == 0f, "just started");
        Check(log.Stage("academy", 112900, 3f, 10f, out elapsed) == LodgeBuildStage.Building && Near(elapsed, 12.9f), "12.9 s: still building (13 s = walk 3 + work 10)");
        Check(log.Stage("academy", 113100, 3f, 10f, out elapsed) == LodgeBuildStage.Appearing && Near(elapsed, 13.1f), "13.1 s: the building appears");
        Check(log.Stage("academy", 113400, 3f, 10f, out _) == LodgeBuildStage.Built, "13.4 s: built");
        Check(log.Stage("academy", 100000 + 86400000L, 3f, 10f, out _) == LodgeBuildStage.Built, "a day offline: it just stands");
        log.Start("academy", 999999999);
        Check(log.Stage("academy", 100000, 3f, 10f, out _) == LodgeBuildStage.Building, "a second start does not move the first");
        Check(log.Stage("academy", 50000, 3f, 10f, out elapsed) == LodgeBuildStage.Building && elapsed == 0f && log.Stage("academy", 62000, 3f, 10f, out elapsed) == LodgeBuildStage.Building && Near(elapsed, 12f), "a clock put back starts the time again from now");
        var quick = new LodgeBuildLog();
        quick.Start("workshop", 5000);
        Check(quick.Stage("workshop", 5000, 0f, 0f, out _) == LodgeBuildStage.Built, "time 0 (a scenario run): built at once");
        Check(LodgeBuildLog.Total(3f, 10f) == 13f && LodgeBuildLog.Total(-1f, 10f) == 10f, "walk and work add up");
        var old = new LodgeBuildLog();
        old.MarkBuilt("laboratory");
        Check(old.Stage("laboratory", 1, 3f, 10f, out _) == LodgeBuildStage.Built, "an old chamber is built");

        // Save: the starts are kept, one for each chamber; version 14.
        var data = new SaveData();
        var state = Village(data);
        state.Lodge.Start("academy", 123456);
        state.Lodge.MarkBuilt("workshop");
        state.WriteTo(data);
        string json = SaveCodec.ToJson(data);
        string error = null;
        SaveData back = null;
        Check(json.Contains("\"lodgeBuilds\"") && SaveCodec.TryParse(json, out back, out error), "the lodge builds are written and read: " + error);
        Check(back.lodgeBuilds.Count == 2 && back.lodgeBuilds[0].id == "academy" && back.lodgeBuilds[0].startUtcMs == 123456 && back.lodgeBuilds[1].startUtcMs == 0, "the starts come back");
        Check(Village(back).Lodge.Known("academy") && Village(back).Lodge.Known("workshop") && !Village(back).Lodge.Known("laboratory"), "the state is made from the save");
        // Migration: a version 13 save has no builds (it reads as none; the game marks every open chamber built when it loads such a save).
        string v13 = json.Replace("\"version\": 15", "\"version\": 13");
        int cut = v13.IndexOf("  \"lodgeBuilds\"", StringComparison.Ordinal);
        v13 = v13.Remove(cut, v13.IndexOf('\n', cut) - cut + 1);
        Check(SaveCodec.TryParse(v13, out SaveData old13, out error) && old13.version == 13 && old13.lodgeBuilds.Count == 0, "a version 13 save is read: " + error);
        string v14bad = json.Replace("\"startUtcMs\": 123456", "\"startUtcMs\": -5");
        Check(!SaveCodec.TryParse(v14bad, out _, out _), "a bad start is refused");
        Check(!SaveCodec.TryParse(json.Replace("\"lodgeBuilds\"", "\"lodgeBuildz\""), out _, out _), "a version 14 save needs the list");
    }

    // The paths of the builder beavers (BeaverPaths.cs): the graph of the sandy path, the shortest way round every obstacle, doors and work points; for every chamber and burrow there is.
    static void BuilderRoutes()
    {
        var paths = new LodgePaths();
        LodgePlace[] buildings = LodgeLayout.SizedBuildings(LodgeLayout.Buildings(), paths.buildingScale), signs = LodgeLayout.Signs(), burrows = LodgeLayout.SizedBurrows(LodgeLayout.BaseBurrows(), LodgeLayout.BurrowScale, paths.buildingScale);
        var places = new List<LodgePlace>(buildings);
        places.AddRange(burrows);
        PathGraph graph = PathGraph.Build(paths, places);
        List<ScreenBox> obstacles = PathGraph.LodgeObstacles(buildings, burrows, signs, null);
        Check(places.Count == 9 && graph.Has(paths.gate), "nine places and the gate");
        foreach (LodgePlace p in places) Check(graph.Has("door:" + p.id) && graph.Has("work:" + p.id), "door and work point of " + p.id);
        // Every node is inside the screen; every piece is free of the buildings, the burrows (also those not there yet), the signs, the title, Back and the numbers.
        for (int i = 0; i < graph.Points.Count; i++)
            Check(Math.Abs(graph.Points[i].X) <= LodgeScreen.Width * 0.5f && Math.Abs(graph.Points[i].Y) <= LodgeScreen.Height * 0.5f + 0.01f, "a node is inside the screen: " + graph.Ids[i]);
        for (int e = 0; e < graph.Edges.Count; e++)
            Check(graph.Free(e, obstacles), "the piece " + graph.Ids[graph.Edges[e][0]] + " - " + graph.Ids[graph.Edges[e][1]] + " crosses no obstacle");
        // No blocked piece (drawn pale on the screen) and no node without a piece;
        // The vertical piece b3b - b3c (drawn by mistake over the gap between burrow 1 and burrow 3) is gone, with its nodes.
        Check(!graph.Has("b3b") && !graph.Has("b3c"), "no node b3b or b3c in the Great Lodge graph");
        foreach (int[] e in graph.Edges)
            Check(!((graph.Ids[e[0]] == "b3b" && graph.Ids[e[1]] == "b3c") || (graph.Ids[e[0]] == "b3c" && graph.Ids[e[1]] == "b3b")), "no piece b3b - b3c");
        // From the work point of burrow 1 there is a way to the work point of every other place.
        foreach (LodgePlace q in places)
            if (q.id != "burrow1") Check(graph.Route("work:burrow1", "work:" + q.id, obstacles, new List<LodgePoint>()), "a way from work:burrow1 to " + q.id);
        List<string> blocked = graph.BlockedOrOrphan(obstacles);
        Check(blocked.Count == 0, "no blocked piece and no orphan node in the Great Lodge graph: " + string.Join(", ", blocked));
        Check(graph.Edges.Count == paths.edges.Length, "every edge of the data has both its ends: " + graph.Edges.Count + " of " + paths.edges.Length);
        // Work points: centred under the building (5 percent), outside it, on the paths; a hand correction only where the data say so.
        float gap = paths.workPointGap * LodgeScreen.Height * paths.buildingScale;
        foreach (LodgePlace p in places)
        {
            ScreenBox box = LodgeScreen.Box(p);
            LodgePoint work = graph.Point("work:" + p.id);
            bool corrected = Array.Exists(paths.workPoints, s => s.id == p.id);
            Check(corrected || WorkPoints.Centred(box, work, 0.05f), "the work point of " + p.id + " is centred");
            Check(corrected || Math.Abs(work.Y - (box.Y - gap)) < 0.01f, "the work point of " + p.id + " is the gap under its foot");
            Check(WorkPoints.Outside(box, work, paths.obstacleSlack) && work.Y < box.YMax, "the work point of " + p.id + " is outside the building");
            Check(Math.Abs(work.X) <= LodgeScreen.Width * 0.5f && Math.Abs(work.Y) <= LodgeScreen.Height * 0.5f, "the work point of " + p.id + " is on the screen");
            // The feet of the beaver (a body 190 high) do not stand on the picture: its foot is at the work point, which is outside the box.
            Check(graph.DistanceToPaths(work.X, work.Y) < 0.01f, "the work point of " + p.id + " is on the paths");
        }
        Check(Math.Abs(WorkPoints.Under(new ScreenBox(100f, 50f, 200f, 80f), 10f).X - 200f) < 1e-4 && Math.Abs(WorkPoints.Under(new ScreenBox(100f, 50f, 200f, 80f), 10f).Y - 40f) < 1e-4, "the work point under a box: centred, below the foot");
        // Ways: from the gate and from every door to every work point, round every obstacle, at a sensible length; the walk is 1 to 6 seconds.
        var starts = new List<string> { paths.gate };
        foreach (LodgePlace b in burrows) starts.Add("door:" + b.id);
        var way = new List<LodgePoint>();
        foreach (string start in starts)
            foreach (LodgePlace p in places)
            {
                bool found = graph.Route(start, "work:" + p.id, obstacles, way);
                Check(found && way.Count >= 2, "a way from " + start + " to " + p.id);
                if (!found) continue;
                Check(Math.Abs(way[0].X - graph.Point(start).X) < 0.01f && Math.Abs(way[way.Count - 1].X - graph.Point("work:" + p.id).X) < 0.01f, "the way begins at the start and ends at the work point: " + start + " " + p.id);
                Check(!graph.WayCrosses(way, start, obstacles), "no obstacle crossed: " + start + " " + p.id);
                // The way is the shortest one: no longer than the walk over the nodes of any other way, and never shorter than the straight line.
                float length = LodgeScreen.PathLength(way);
                Check(length + 0.01f >= PathGraph.Distance(way[0], way[way.Count - 1]), "the way is not shorter than the straight line: " + start + " " + p.id);
            }
        // No zigzag: from the work point of burrow 1 (the first piece is the door) and from the gate to every work point, the way never turns by more than 100 degrees at a corner and is at most
        // 1.3 times the shortest free way (the beaver does not walk off to the gate and back to reach a burrow that is next to it).
        float floor = -LodgeScreen.Height * 0.5f + paths.bottomMargin * LodgeScreen.Height;
        // (The gate is only the start of the builder of burrow 1 itself; every other builder comes out of the door of burrow 1.)
        foreach (string st in new[] { "door:burrow1", "gate" })
            foreach (LodgePlace p in places)
            {
                if (st == "gate" && p.id != "burrow1") continue;
                if (("work:" + p.id) == st || !graph.Route(st, "work:" + p.id, obstacles, way)) continue;
                string why = PathQuality.Zigzag(way, obstacles, paths.obstacleSlack, floor, st.StartsWith("door:"), paths.maxTurnDegrees, paths.maxDetour);
                Check(why == null, "no zigzag from " + st + " to " + p.id + ": " + why + (why == null ? "" : " via " + string.Join(" ", way.ConvertAll(q => (int)q.X + "," + (int)q.Y))));
            }
        // Rounded corners: every way of the graph, rounded, stays within the radius of the drawn way, keeps out of the obstacles and has no sharp corner left.
        foreach (string st in new[] { "door:burrow1", "gate" })
            foreach (LodgePlace p in places)
            {
                if (("work:" + p.id) == st || !graph.Route(st, "work:" + p.id, obstacles, way)) continue;
                List<LodgePoint> rounded = PathQuality.Round(way, paths.cornerRadius);
                Check(PathGraph.Distance(rounded[0], way[0]) < 0.01f && PathGraph.Distance(rounded[rounded.Count - 1], way[way.Count - 1]) < 0.01f, "the rounded way keeps its ends: " + st + " " + p.id);
                float far = 0f;
                foreach (LodgePoint q in rounded) far = Math.Max(far, LodgeScreen.DistanceToPath(way, q.X, q.Y));
                Check(far <= paths.cornerRadius * 0.5f + 0.01f, "the rounded way leaves the drawn one by " + far.ToString("0.0") + " (at most half the radius): " + st + " " + p.id);
                Check(!graph.WayCrosses(rounded, st, obstacles), "the rounded way crosses no obstacle: " + st + " " + p.id);
                Check(PathQuality.MaxTurn(rounded) <= PathQuality.MaxTurn(way) + 0.01f && PathQuality.MaxTurn(rounded) < 80f, "the rounded way has no sharp corner: " + st + " " + p.id + " " + PathQuality.MaxTurn(rounded).ToString("0"));
            }
        var zig = new List<LodgePoint> { new LodgePoint(0f, 0f), new LodgePoint(100f, 0f), new LodgePoint(10f, 10f) };
        Check(PathQuality.MaxTurn(zig) > 150f && PathQuality.MaxTurn(new List<LodgePoint> { new LodgePoint(0f, 0f), new LodgePoint(1f, 0f), new LodgePoint(2f, 0f) }) < 0.01f, "the sharpest turn is measured");
        Check(PathQuality.Zigzag(zig, new List<ScreenBox>(), 1.5f, -9999f) != null, "a way that doubles back is a zigzag");
        var wall2 = new List<ScreenBox> { new ScreenBox(-10f, -50f, 20f, 100f) };
        Check(PathQuality.Zigzag(new List<LodgePoint> { new LodgePoint(-50f, 0f), new LodgePoint(-50f, 400f), new LodgePoint(50f, 400f), new LodgePoint(50f, 0f) }, wall2, 1.5f, -9999f) != null
              && PathQuality.Zigzag(new List<LodgePoint> { new LodgePoint(-50f, 0f), new LodgePoint(-12f, 52f), new LodgePoint(12f, 52f), new LodgePoint(50f, 0f) }, wall2, 1.5f, -9999f) == null, "a long way round a wall is a zigzag, the short one is not");
        for (int k = 0; k < 9; k++)
        {
            float walk = LodgeWalk.Seconds(paths, buildings, burrows, k, 300f, 6f);
            Check(walk >= 0.5f && walk <= 6f, "the walk to place " + k + " is 0.5 to 6 s: " + walk);
        }
        // The first free door, else the nearest one; a new obstacle changes the way (the old piece is blocked, the way goes round or is not found).
        var doors = new List<string> { "burrow1", "burrow2" };
        Check(graph.PickDoor(doors, new[] { true, false }, "academy") == "burrow2" && graph.PickDoor(doors, new[] { false, false }, "academy") == "burrow1", "the first free door");
        Check(graph.PickDoor(new List<string> { "burrow1", "burrow5" }, new[] { true, true }, "academy") == "burrow1" && graph.PickDoor(new List<string>(), null, "academy") == null, "no free door: the nearest one, none: null");
        graph.Route("gate", "work:factory", obstacles, way);
        float before = LodgeScreen.PathLength(way);
        LodgePoint middle = way[way.Count / 2];
        var more = new List<ScreenBox>(obstacles) { new ScreenBox(middle.X - 150f, middle.Y - 150f, 300f, 300f) };
        bool still = graph.Route("gate", "work:factory", more, way);
        Check(!still || (LodgeScreen.PathLength(way) >= before - 0.01f && !PathGraph.Crosses(way[way.Count / 2], way[way.Count / 2], more[more.Count - 1], 0f)), "a new obstacle blocks the old piece: the way is not shorter and never crosses it");
        for (int s = 1; still && s < way.Count; s++) Check(!PathGraph.Crosses(way[s - 1], way[s], more[more.Count - 1], paths.obstacleSlack), "the new way keeps out of the new obstacle");
        // A new building: its box and two edges are enough.
        var extra = new List<LodgePlace>(places) { new LodgePlace("newhall", "", 0.5f, 0.45f, 0.15f, 0.7f) };
        var extraPaths = new LodgePaths { edges = new List<PathEdge>(paths.edges) { new PathEdge("gate", "work:newhall") }.ToArray() };
        PathGraph grown = PathGraph.Build(extraPaths, extra);
        Check(grown.Has("work:newhall") && grown.Route("gate", "work:newhall", new List<ScreenBox>(), way) && WorkPoints.Centred(LodgeScreen.Box(extra[extra.Count - 1]), grown.Point("work:newhall"), 0.05f), "a new building gets a centred work point and a way");
        // The segment test itself.
        var box0 = new ScreenBox(0f, 0f, 100f, 100f);
        Check(PathGraph.Crosses(new LodgePoint(-50f, 50f), new LodgePoint(150f, 50f), box0, 1.5f) && !PathGraph.Crosses(new LodgePoint(-50f, 100f), new LodgePoint(150f, 100f), box0, 1.5f) && !PathGraph.Crosses(new LodgePoint(-50f, 150f), new LodgePoint(150f, 150f), box0, 1.5f), "a piece through a box crosses it; along its edge it does not");
        // Burrow 1 has a door spot (part of its box); the others stand at their foot.
        ScreenBox b1 = LodgeScreen.Box(burrows[0]);
        PathSpot spot1 = null;
        foreach (PathSpot s in paths.doorSpots) if (s.id == "burrow1") spot1 = s;
        Check(spot1 != null && Math.Abs(graph.Point("door:burrow1").X - (b1.X + spot1.x * b1.Width)) < 0.01f && Math.Abs(graph.Point("door:burrow1").Y - (b1.Y + spot1.y * b1.Height)) < 0.01f, "the door of burrow 1 is at its threshold from the data");
        Check(Math.Abs(graph.Point("door:burrow2").Y - LodgeScreen.FeetY(burrows[1])) < 0.01f, "a burrow without a door spot has its door at the foot");
        DoorLogic(paths);
    }

    // The gate of a door (users, delay, distance) and the rules; no fading anywhere.
    static void DoorLogic(LodgePaths paths)
    {
        var gate = new DoorGate();
        Check(!gate.Open, "a door starts closed");
        gate.Acquire();
        Check(gate.Open && gate.Users == 1, "a beaver comes out: open");
        gate.Tick(100.0);
        Check(gate.Open, "open while a beaver uses it");
        gate.Acquire();
        gate.Release(1.0, 0f);
        Check(gate.Open && gate.Users == 1, "two beavers: one gone, still open");
        gate.Release(2.0, 0.6f);
        Check(gate.Open && gate.Users == 0, "the last one gone: it closes after the delay");
        gate.Tick(2.5);
        Check(gate.Open, "not closed before the delay");
        gate.Tick(2.61);
        Check(!gate.Open, "closed after the delay");
        gate.Acquire(); gate.Release(5.0, 0.6f); gate.Acquire(); gate.Tick(9.0);
        Check(gate.Open && gate.CloseAt < 0.0, "a beaver coming while it is about to close keeps it open");
        gate.Reset();
        Check(!gate.Open && gate.Users == 0, "reset: closed");
        Check(DoorRules.ExitDone(0.07f, 0.06f, 0.1f, 0.6f) && DoorRules.ExitDone(0.01f, 0.06f, 0.7f, 0.6f) && !DoorRules.ExitDone(0.01f, 0.06f, 0.1f, 0.6f), "a door is let go of when the beaver is far or the delay has passed");
        Check(DoorRules.ReturnOpens(0.05f, 0.06f) && !DoorRules.ReturnOpens(0.2f, 0.06f), "a returning beaver opens the door when it is near");
        Check(paths.doorCloseDistance > 0f && paths.doorCloseDelay > 0f, "the door data is there");
        Check(typeof(LodgePaths).GetField("fadeSeconds") == null, "no fade in the data");
        // The map: a door in each of the four stages, and a way that avoids an obstacle.
        var map = new MapPaths();
        Check(map.lodgeDoors.Length == 4 && map.doorCloseDelay > 0f, "the Great Lodge has a door in each of its four stages");
        var way = new List<LodgePoint>();
        var wall = new ScreenBox(-1f, -1f, 2f, 2f);
        bool ok = PathGraph.MapWay(new MapPaths { nodes = new[] { new PathNode("a", -3f, 3f), new PathNode("b", 3f, 3f) }, edges = new[] { new PathEdge("a", "b") } },
            new LodgePoint(-3f, 0f), new LodgePoint(3f, 0f), (p, q) => !PathGraph.Crosses(p, q, wall, 0f), way);
        Check(ok && way.Count >= 3, "a way of the map goes round a building through the nodes");
        for (int i = 1; i < way.Count; i++) Check(!PathGraph.Crosses(way[i - 1], way[i], wall, 0f), "no piece of the map way crosses the building");
    }

    // The open picture of every pair has the same size and the same foot as the closed one (real files).
    static void DoorPictures(string root)
    {
        string smooth = Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Smooth"), lodge = Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Lodge");
        var pairs = new List<(string closed, string open)>();
        for (int s = 1; s <= 4; s++) pairs.Add((Path.Combine(smooth, "great_lodge_stage_" + s + ".png"), Path.Combine(smooth, "great_lodge_stage_" + s + "_open.png")));
        pairs.Add((Path.Combine(lodge, "burrow_1.png"), Path.Combine(lodge, "burrow_1_open.png")));
        foreach (var pair in pairs)
        {
            string name = Path.GetFileName(pair.open);
            if (!File.Exists(pair.open)) { Check(false, name + " is missing"); continue; }
            var c = ReadPng(pair.closed);
            var o = ReadPng(pair.open);
            Check(c.w == o.w && c.h == o.h, name + " has the size of the closed picture");
            if (c.w != o.w || c.h != o.h) continue;
            Func<(int w, int h, int ch, byte[][] rows), int[]> box = img =>
            {
                int x0 = img.w, x1 = -1, y1 = -1; long sum = 0, count = 0;
                for (int y = 0; y < img.h; y++)
                    for (int x = 0; x < img.w; x++)
                        if (img.rows[y][x * img.ch + (img.ch == 4 ? 3 : 0)] >= 40) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); sum += x; count++; }
                return new[] { x0, x1, y1, count == 0 ? 0 : (int)(sum / count) };
            };
            int[] bc = box(c), bo = box(o);
            Check(Math.Abs(bc[2] - bo[2]) <= 2, name + ": the same foot (bottom edge), " + bc[2] + " / " + bo[2]);
            Check(Math.Abs(bc[3] - bo[3]) <= 3 && Math.Abs(bc[0] - bo[0]) <= 3 && Math.Abs(bc[1] - bo[1]) <= 3, name + ": the same width and centre");
        }
    }

    // ---- where the Great Lodge stands: the real map and the real pictures of the four stages ----

    internal static (int w, int h, int ch, byte[][] rows) ReadPng(string path)
    {
        byte[] d = File.ReadAllBytes(path);
        int pos = 8, w = 0, h = 0, ch = 0;
        var idat = new MemoryStream();
        while (pos < d.Length)
        {
            int n = (d[pos] << 24) | (d[pos + 1] << 16) | (d[pos + 2] << 8) | d[pos + 3];
            string type = System.Text.Encoding.ASCII.GetString(d, pos + 4, 4);
            if (type == "IHDR") { w = (d[pos + 8] << 24) | (d[pos + 9] << 16) | (d[pos + 10] << 8) | d[pos + 11]; h = (d[pos + 12] << 24) | (d[pos + 13] << 16) | (d[pos + 14] << 8) | d[pos + 15]; ch = d[pos + 17] == 6 ? 4 : 3; }
            if (type == "IDAT") idat.Write(d, pos + 8, n);
            pos += 12 + n;
        }
        idat.Position = 2; // the zlib header
        var raw = new MemoryStream();
        using (var z = new System.IO.Compression.DeflateStream(idat, System.IO.Compression.CompressionMode.Decompress)) z.CopyTo(raw);
        byte[] r = raw.ToArray();
        int stride = w * ch;
        var rows = new byte[h][];
        byte[] prev = new byte[stride];
        for (int y = 0; y < h; y++)
        {
            int f = r[y * (stride + 1)];
            var line = new byte[stride];
            Array.Copy(r, y * (stride + 1) + 1, line, 0, stride);
            for (int x = 0; x < stride; x++)
            {
                int a = x >= ch ? line[x - ch] : 0, b = prev[x], c = x >= ch ? prev[x - ch] : 0;
                if (f == 1) line[x] = (byte)(line[x] + a);
                else if (f == 2) line[x] = (byte)(line[x] + b);
                else if (f == 3) line[x] = (byte)(line[x] + (a + b) / 2);
                else if (f == 4)
                {
                    int pa = Math.Abs(b - c), pb = Math.Abs(a - c), pc = Math.Abs(a + b - 2 * c);
                    line[x] = (byte)(line[x] + (pa <= pb && pa <= pc ? a : pb <= pc ? b : c));
                }
            }
            rows[y] = line;
            prev = line;
        }
        return (w, h, ch, rows);
    }

    // The Great Lodge stands near the river (it may stand on the sand, not in the water), clear of the signs, the Beaver Home and the Clay Pit, with all four stages, from the real map and the real pictures.
    static void GreatLodgePlace(string root, string config)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string c = File.ReadAllText(config);
        Func<string, float> field = name => float.Parse(Regex.Match(c, name + @": ([-\d.]+)").Groups[1].Value, inv);
        Match foot = Regex.Match(c, @"greatLodgeFoot: \{x: ([-\d.]+), y: ([-\d.]+)\}");
        float footX = (float.Parse(foot.Groups[1].Value, inv) - 768f) / 100f, footY = (512f - float.Parse(foot.Groups[2].Value, inv)) / 100f;
        float margin = field("greatLodgeWaterMargin");
        Check(margin >= 0.15f && margin <= 0.3f, "the water margin: " + margin);

        var map = ReadPng(Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Smooth", "map_background.png"));
        Func<int, int, bool> water = (x, yFromTop) => { byte[] p = map.rows[yFromTop]; int r = p[x * map.ch], g = p[x * map.ch + 1], b = p[x * map.ch + 2]; return WorldMapMath.IsWater(r, g, b); };
        RiverBanks banks = RiverBanks.Find(water, map.w, map.h);
        Check(banks != null, "the river is found on the map");
        if (banks == null) return;
        // The water edge of the left bank at a world height (the lower map is the upper one, mirrored).
        Func<float, float> edge = y => WorldMapMath.WorldX(banks.BankX(false, (int)Math.Round(map.h * 0.5f - y * 100f)), map.w, 100f);

        float ppuScale = field("greatLodgeScale") * field("greatLodgeStageScale");
        float wanted = (float)(field("houseHeightInBeavers") * SpriteSheetMath.BeaverHeight) * ppuScale;
        var pictures = new List<(float left, float right, float height, float[] up, float[] rightEdge)>();
        PixelBox top = default;
        var textures = new List<(int w, int h, byte[] alpha)>();
        for (int s = 1; s <= 4; s++)
        {
            var png = ReadPng(Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Smooth", "great_lodge_stage_" + s + ".png"));
            var alpha = new byte[png.w * png.h]; // from the bottom up, like the game
            for (int y = 0; y < png.h; y++) for (int x = 0; x < png.w; x++) alpha[(png.h - 1 - y) * png.w + x] = png.rows[y][x * 4 + 3];
            textures.Add((png.w, png.h, alpha));
        }
        for (int s = 0; s < 4; s++)
        {
            Check(SpriteCuts.TryBox(textures[s].alpha, textures[s].w, textures[s].h, 0, textures[s].w, 40, out PixelBox box), "stage " + (s + 1) + " has a picture");
            if (s == 3) top = box;
        }
        float ppu = top.Height / wanted;
        for (int s = 0; s < 4; s++)
        {
            SpriteCuts.TryBox(textures[s].alpha, textures[s].w, textures[s].h, 0, textures[s].w, 40, out PixelBox box);
            GreatLodgeFit.Profile(textures[s].alpha, textures[s].w, box, 40, ppu, 4, out float[] up, out float[] right);
            pictures.Add(((textures[s].w * 0.5f - box.X) / ppu, (box.X + box.Width - textures[s].w * 0.5f) / ppu, box.Height / ppu, up, right));
        }
        Check(pictures[3].left + pictures[3].right > 4.5f && pictures[3].left + pictures[3].right < 5.2f, "stage 4 is about 4.9 units wide: " + (pictures[3].left + pictures[3].right));
        Check(pictures[0].height < pictures[1].height && pictures[1].height < pictures[2].height && pictures[2].height < pictures[3].height, "the bigger stages are higher");

        // What else stands near: the Beaver Home, the signs of the two bridges, the three sources (all as the game makes them; the house is where base_layout puts it).
        var others = new List<(string name, ScreenBox box)>();
        float houseH = (float)(field("houseHeightInBeavers") * SpriteSheetMath.BeaverHeight);
        others.Add(("the Beaver Home", new ScreenBox(-6.98f - houseH * BankLayout.HouseAspect * 0.5f, -0.61f, houseH * BankLayout.HouseAspect, houseH)));
        float signH = 1.3f * field("signScale"), signW = signH * 1230f / 1100f;
        float aspect = BridgeDeck.LayoutAspect;
        BridgePlace[] places = BridgeRows.Fit(banks, new[] { 400, 640 }, field("bridgeMargin"), field("bridgeMinReach"), field("bridgeScaleMin"), field("bridgeScaleMax"), 0f, aspect);
        var decks = new List<MapRect>();
        foreach (BridgePlace p in places) { float deckHeight = p.Width * aspect; decks.Add(new MapRect(p.Left, p.Row - deckHeight * 0.5f, p.Right, p.Row + deckHeight * 0.5f)); }
        float houseFootX = 768f + (-6.98f) * 100f, houseFootRow = 512f + 0.61f * 100f;
        MapRect houseRect = BankLayout.House(houseFootX, houseFootRow, houseH * 100f);
        Func<int, int, float> landX = (from, to) => banks.LandX(false, from, to);
        List<MapRect> signs = BankLayout.Signs(landX, decks, houseRect, signW * 100f, signH * 100f, field("signWaterMargin"), field("signBridgeGap"));
        for (int i = 0; i < signs.Count; i++)
            others.Add(("the sign of bridge " + (i + 1), new ScreenBox((signs[i].Left - 768f) / 100f, (512f - signs[i].Bottom) / 100f, signs[i].Width / 100f, signs[i].Height / 100f)));
        foreach (var src in new[] { (-15f, -3.8f), (-11f, -3.8f), (-11f, 2.2f) })
            others.Add(("a source at " + src.Item1 + "," + src.Item2, new ScreenBox(src.Item1 - signW * 0.5f, src.Item2, signW, signH)));
        float near = GreatLodgeFit.ObjectGap;
        float worldLeft = -23f, worldBottom = -15.36f;

        for (int s = 0; s < 4; s++)
        {
            var pic = pictures[s];
            float clear = GreatLodgeFit.ShoreClearance(footX, footY, pic.up, pic.rightEdge, edge);
            Check(clear >= margin, "stage " + (s + 1) + " keeps " + margin + " from the water: " + clear);
            ScreenBox box = GreatLodgeFit.Picture(footX, footY, pic.left, pic.right, pic.height), name = GreatLodgeFit.Label(footX, footY, pic.height + 0.05f);
            foreach (var other in others)
            {
                Check(!GreatLodgeFit.Near(box, other.box, near), "stage " + (s + 1) + " is clear of " + other.name);
                Check(!GreatLodgeFit.Near(name, other.box, near), "the name of stage " + (s + 1) + " is clear of " + other.name);
            }
            Check(box.X > worldLeft && box.Y > worldBottom && box.XMax < 23f, "stage " + (s + 1) + " is in the world");
        }
        // The place is the nearest to the river that the search found (right and down from the first place, steps of 0.05): 0.05 more to the right and a stage is in the water margin.
        Func<float, string> blocked = fx =>
        {
            for (int s = 0; s < 4; s++)
            {
                var pic = pictures[s];
                if (GreatLodgeFit.ShoreClearance(fx, footY, pic.up, pic.rightEdge, edge) < margin) return "the water";
                ScreenBox bx = GreatLodgeFit.Picture(fx, footY, pic.left, pic.right, pic.height), nm = GreatLodgeFit.Label(fx, footY, pic.height + 0.05f);
                foreach (var o in others) if (GreatLodgeFit.Near(bx, o.box, near) || GreatLodgeFit.Near(nm, o.box, near)) return o.name;
            }
            return null;
        };
        Check(blocked(footX) == null, "the place is free for all four stages");
        Check(blocked(footX + 0.05f) == "the water", "a little nearer to the river a stage is in the water margin: " + blocked(footX + 0.05f));
        // The old place is grass now: nothing of the lodge is left there (the old data are gone).
        Check(!c.Contains("greatLodgeSpot"), "no old spot of the lodge");
        // The place is in square J6 (the target of the owner: x -6..-4, y -6..-4), and stage 4 fits there.
        Check(footX >= -6f && footX < -4f && footY > -6f && footY <= -4f, "the foot is in J6: " + footX + "," + footY);
        // The smallest stage does not stand cut off from the village: the sign of bridge 2 and the Beaver Home are near (gap, picture and name).
        ScreenBox small = GreatLodgeFit.Picture(footX, footY, pictures[0].left, pictures[0].right, pictures[0].height), smallName = GreatLodgeFit.Label(footX, footY, pictures[0].height + 0.05f);
        float nearest = float.MaxValue;
        foreach (var o in others)
            foreach (ScreenBox mine in new[] { small, smallName })
            {
                float dx = Math.Max(0f, Math.Max(o.box.X - mine.XMax, mine.X - o.box.XMax)), dy = Math.Max(0f, Math.Max(o.box.Y - mine.YMax, mine.Y - o.box.YMax));
                nearest = Math.Min(nearest, (float)Math.Sqrt(dx * dx + dy * dy));
            }
        Check(nearest < 3f, "stage 1 is near the village (nearest object " + nearest + ")");
    }

    // The Great Lodge on the map: 0 built = stage 1, 1 = 2, 2 or 3 = 3, 4 = 4. The routes to the burrows keep clear of the other burrows and the buildings.
    static void GreatLodgeStages()
    {
        int[] want = { 1, 2, 3, 3, 4 };
        for (int built = 0; built <= 4; built++) Check(GreatLodgeStage.For(built) == want[built], "stage for " + built + " built chambers");
        Check(GreatLodgeStage.For(-1) == 1 && GreatLodgeStage.For(9) == 4, "outside 0 to 4");
        // An open chamber that is not built is not counted: only a finished building counts.
        var log = new LodgeBuildLog();
        log.Start("academy", 1000);
        Check(log.Stage("academy", 1500, 3f, 10f, out _) == LodgeBuildStage.Building, "started, not built");
        log.ForceBuilt("workshop");
        Check(log.Stage("workshop", 1, 3f, 10f, out _) == LodgeBuildStage.Built, "forced built");
        log.Remove("workshop");
        Check(!log.Known("workshop"), "removed");
    }

    // The dust over a building of the Great Lodge: thin at the start, thickest in the middle, thinner at the end; inside the building area, inside the screen.
    static void LodgeDustLogic()
    {
        var s = new DustSettings();
        Check(BuildDustMath.Density(0f) < BuildDustMath.Density(0.5f) && BuildDustMath.Density(1f) < BuildDustMath.Density(0.5f) && Math.Abs(BuildDustMath.Density(0.5f) - 1f) < 1e-5, "the dust is thickest in the middle");
        Check(BuildDustMath.Density(0.25f) > BuildDustMath.Density(0f) && BuildDustMath.Density(0.75f) > BuildDustMath.Density(1f) && BuildDustMath.Density(float.NaN) == BuildDustMath.Density(0f), "it grows and then falls");
        Check(BuildDustMath.Rate(s, 0.5f) > BuildDustMath.Rate(s, 0f) && BuildDustMath.Rate(s, 0.5f) > BuildDustMath.Rate(s, 1f) && BuildDustMath.Rate(s, 0.5f) <= s.endRate * s.dustDensityMultiplier + 0.001f, "the rate follows the density");
        var frame = new ScreenBox(-960f, -540f, 1920f, 1080f);
        foreach (LodgePlace b in LodgeLayout.Buildings())
        {
            ScreenBox box = LodgeScreen.Box(b);
            ScreenBox area = BuildDustMath.Area(box, 1.12f, frame);
            Check(area.Width >= box.Width - 0.01f && area.Width <= box.Width * 1.12f + 0.01f && area.Height >= box.Height - 0.01f, "the area is the building, a little bigger: " + b.id);
            Check(BuildDustMath.Inside(frame, area.X, area.Y) && BuildDustMath.Inside(frame, area.X + area.Width, area.Y + area.Height), "the area is inside the screen: " + b.id);
            Check(BuildDustMath.Inside(area, box.X + box.Width * 0.5f, box.Y + box.Height * 0.5f) && !BuildDustMath.Inside(area, area.X - 1f, area.Y), "inside and outside of the area");
        }
        ScreenBox edge = BuildDustMath.Area(new ScreenBox(900f, 500f, 100f, 100f), 1.5f, frame);
        Check(edge.X + edge.Width <= 960.01f && edge.Y + edge.Height <= 540.01f, "an area at the edge is cut by the screen");
    }

    static void NoPlayerLevel()
    {
        var levels = new GameBalanceData().GetBridgeLevels();
        var wallet = new ResourceWallet();
        for (int level = 0; level < 5; level++)
        {
            wallet.Set(ResourceType.Wood, levels[level].woodCost);
            var bridge = new BridgeData { level = level };
            Check(BridgeLogic.TryStartBuild(bridge, wallet, TripLogic.CreateNew(5, 10), levels, 1, 1000, out string error)
                  && bridge.buildTotalSeconds > 0 && wallet.Get(ResourceType.Wood) == 0, "bridge level " + (level + 1) + " needs wood and time only: " + error);
        }
        Check(typeof(BridgeLevel).GetField("requiredPlayerLevel") == null, "no player level in the config");
    }

    static void Quests()
    {
        var quests = VillageDefaults.Quests();
        Check(quests.Select(q => q.id).SequenceEqual(new[] { "first_crossing", "new_shore", "great_lodge", "tools", "planks_bricks",
              "brick_bridge", "hornets", "willow_dam" }), "eight quests in order");
        Check(!quests[0].comingSoon && !quests[1].comingSoon && quests.Skip(2).All(q => q.comingSoon), "the first two work");
        foreach (QuestDef q in quests)
        {
            Check(q.goals.Count > 0 && q.xpReward > 0 && q.rewards.Count > 0, q.id + " has goals and rewards");
            Check(Texts.Get("quest." + q.id + ".title") != "quest." + q.id + ".title"
                  && Texts.Get("quest." + q.id + ".text") != "quest." + q.id + ".text", q.id + " has texts");
        }
        foreach (PlotDef p in VillageDefaults.Plots())
            Check(Texts.Get("building." + p.id) != "building." + p.id && Texts.Get("building." + p.id + ".about") != "building." + p.id + ".about",
                  p.id + " has texts");
        foreach (Requirement r in VillageDefaults.Plots().SelectMany(p => p.requirements).Concat(quests.SelectMany(q => q.goals)))
        {
            if (r.kind == RequirementKind.BridgeLevel) continue;
            string key = (r.kind == RequirementKind.Building ? "building." : r.kind == RequirementKind.Profession ? "profession."
                          : r.kind == RequirementKind.Invention ? "invention." : "event.") + r.name;
            Check(Texts.Get(key) != key, "text " + key);
        }

        VillageState s = Village();
        s.Unlock(0);
        Check(s.CompleteQuests(0).Count == 0 && s.ActiveQuest.id == "first_crossing" && s.Status(quests[0]) == QuestStatus.Active
              && s.Status(quests[1]) == QuestStatus.Locked, "the first quest is the only open one");
        // Houses alone do not jump over the first quest.
        s.Plot("squirrel_house").level = 1;
        s.Plot("burrow").level = 1;
        Check(s.CompleteQuests(0).Count == 0 && s.ActiveQuest.id == "first_crossing", "in order");
        s.Plot("burrow").level = 0;
        var done = s.CompleteQuests(1);
        Check(done.Count == 1 && done[0].id == "first_crossing" && s.ActiveQuest.id == "new_shore"
              && s.Status(quests[1]) == QuestStatus.Active, "the bridge completes quest 1 and opens quest 2");
        s.Plot("burrow").level = 1;
        done = s.CompleteQuests(1);
        Check(done.Count == 1 && done[0].id == "new_shore" && s.ActiveQuest.id == "great_lodge"
              && s.Status(quests[2]) == QuestStatus.Locked, "quest 2 done, quest 3 waits");
        Check(s.CompleteQuests(5).Count == 0, "nothing is paid twice, later quests cannot be completed");

        var save = new SaveData();
        s.WriteTo(save);
        VillageState loaded = Village(save);
        Check(loaded.IsDone("new_shore") && loaded.CompleteQuests(1).Count == 0, "done quests stay done after loading");
    }
}
