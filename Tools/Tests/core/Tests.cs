using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BeaverTown;

namespace UnityEngine
{
    public class ScriptableObject { }
    [AttributeUsage(AttributeTargets.All)] public class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.All)] public class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.All)] public class MinAttribute : Attribute { public MinAttribute(float f) { } }
    [AttributeUsage(AttributeTargets.All)] public class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } }
    [AttributeUsage(AttributeTargets.All)] public class CreateAssetMenuAttribute : Attribute { public string fileName; public string menuName; }
    public static class Mathf { public static int Max(int a, int b) => Math.Max(a, b); }
}

static class Tests
{
    static int checks, failed;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failed++; Console.WriteLine("FAIL: " + what); }
    }

    static readonly GameBalanceData B = new GameBalanceData();
    static IList<BridgeLevel> L => B.GetBridgeLevels();

    static ResourceWallet Wallet(double wood)
    {
        var w = new ResourceWallet();
        w.Set(ResourceType.Wood, wood);
        return w;
    }

    static int Main(string[] args)
    {
        Config(args[1]);
        TwigRegression();
        Upgrades();
        TradeReasons(args[1]);
        Buildings();
        TwoBridges();
        Migration(args[0]);
        Broken(args[0]);
        Orders(args[1]);
        Market(args[1]);
        Sources(args[0], args[1]);
        Layout();
        TripsSlotsXp();
        WorldTests.Run(args[2], args[1], args[3]);
        checks += WorldTests.checks;
        failed += WorldTests.failed;
        VillageTests.Run(args[2], args[3]);
        checks += VillageTests.checks;
        failed += VillageTests.failed;
        BankTests.Run(args[2], args[1], args[3]);
        checks += BankTests.checks;
        failed += BankTests.failed;
        Console.WriteLine(failed == 0 ? "ALL TESTS PASSED (" + checks + " checks)" : failed + " of " + checks + " FAILED");
        return failed == 0 ? 0 : 1;
    }

    static string Show(BridgeLevel l)
    {
        return l.woodCost + " " + l.buildSeconds + " " + l.requiredPlayerLevel + " " + l.maxBuilders + " " + l.xpReward + " " + l.tollIntervalSeconds + " " + l.sourceId + " " + l.walkLine + " "
               + string.Join(",", l.guests.Select(g => g.animal + ":" + g.resource + ":" + g.amount));
    }

    static void Config(string asset)
    {
        Check(B.bridgeCount == 2 && B.bridgeOfflineCapHours == 8 && L.Count == 5, "two bridges, five levels");
        Check(L[0].woodCost == 50 && L[0].buildSeconds == 240 && L[0].requiredPlayerLevel == 1 && L[0].sourceId == "dam_twig" && L[0].tollIntervalSeconds == 20, "level 1");
        Check(L[1].woodCost == 120 && L[1].buildSeconds == 480 && L[1].requiredPlayerLevel == 2 && L[1].tollIntervalSeconds < L[0].tollIntervalSeconds, "level 2");
        Check(L[2].woodCost == 200 && L[2].buildSeconds == 900 && L[2].requiredPlayerLevel == 3 && L[2].sourceId == "dam_log" && L[2].maxBuilders == 8, "level 3");
        Check(BridgeLogic.Animals(L[0]).Select(a => a.Name).SequenceEqual(new[] { "mouse", "squirrel" }) && BridgeLogic.Animals(L[1]).Length == 2, "small guests");
        var big = BridgeLogic.Animals(L[2]);
        Check(big.Select(a => a.Name).SequenceEqual(new[] { "mouse", "squirrel", "hedgehog", "hare" }) && big[2].Pays.Length == 2
              && big[2].Pays[0].Resource == ResourceType.Apples && big[2].Pays[1].Resource == ResourceType.Mushrooms && big[3].Pays[0].Resource == ResourceType.Carrots, "big guests");

        string text = File.ReadAllText(asset).Replace("\r\n", "\n");
        string block = text.Substring(text.IndexOf("  bridgeLevels:\n"));
        var parsed = new List<BridgeLevel>();
        foreach (string part in block.Split(new[] { "  - woodCost: " }, StringSplitOptions.None).Skip(1))
        {
            Func<string, string> get = key => Regex.Match(part, key + @": (\S+)").Groups[1].Value;
            var level = new BridgeLevel { woodCost = int.Parse(part.Substring(0, part.IndexOf('\n'))), buildSeconds = int.Parse(get("buildSeconds")),
                requiredPlayerLevel = int.Parse(get("requiredPlayerLevel")), maxBuilders = int.Parse(get("maxBuilders")), xpReward = int.Parse(get("xpReward")),
                tollIntervalSeconds = int.Parse(get("tollIntervalSeconds")), sourceId = get("sourceId"),
                walkLine = float.Parse(get("walkLine"), System.Globalization.CultureInfo.InvariantCulture) };
            foreach (Match m in Regex.Matches(part, @"- animal: (\w+)\n\s+resource: (\d+)\n\s+amount: (\d+)"))
                level.guests.Add(new BridgeGuest(m.Groups[1].Value, (ResourceType)int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)));
            parsed.Add(level);
        }
        Check(parsed.Select(Show).SequenceEqual(BridgeDefaults.Levels().Select(Show)), "asset levels = built-in");
        Check(text.Contains("  bridgeCount: 2\n") && !text.Contains("twigDam") && !text.Contains("logDam"), "asset fields");

        // More levels by configuration only, no upper limit.
        var many = BridgeDefaults.Levels();
        for (int i = 6; i <= 20; i++) many.Add(new BridgeLevel { woodCost = i, buildSeconds = 10, requiredPlayerLevel = i, maxBuilders = 2, xpReward = 1, tollIntervalSeconds = 5, guests = many[0].guests, sourceId = "test_source" });
        var bridge = new BridgeData(); var beavers = TripLogic.CreateNew(5, 10); var wallet = Wallet(100000); long now = 1000;
        for (int i = 1; i <= 20; i++)
        {
            Check(BridgeLogic.TryStartBuild(bridge, wallet, beavers, many, 1, 20, now, out string e), "config level " + i + " " + e);
            now = bridge.buildEndUtc;
            BridgeLogic.Advance(bridge, now, many, 8, beavers);
        }
        Check(bridge.level == 20 && BridgeLogic.NextLevel(many, bridge) == null && !BridgeLogic.TryStartBuild(bridge, wallet, beavers, many, 1, 99, now, out string err) && err == "no higher level", "level 20 is the last");
        Check(BridgeLogic.Sources(bridge, many).SequenceEqual(new[] { "dam_twig", "dam_log", "test_source" }), "sources of all levels");
        Check(BridgeLogic.ForLevel(L, 20) == L[4] && BridgeLogic.ForLevel(L, 0) == null, "a level above the list uses the last one");
    }

    static Old.TollAnimal[] OldTwig => new[] { new Old.TollAnimal("mouse", new Old.TollPart(ResourceType.Acorns, 1)), new Old.TollAnimal("squirrel", new Old.TollPart(ResourceType.Nuts, 1)) };
    static Old.TollAnimal[] OldLog => new[] { new Old.TollAnimal("hedgehog", new Old.TollPart(ResourceType.Apples, 1), new Old.TollPart(ResourceType.Mushrooms, 1)), new Old.TollAnimal("hare", new Old.TollPart(ResourceType.Carrots, 1)) };

    static bool Same(BridgeData a, Old.DamData b)
    {
        bool building = b.phase == Old.DamPhase.Building, built = b.phase == Old.DamPhase.Built;
        return (int)a.Phase == (int)b.phase && a.level == (built ? 1 : 0) && a.targetLevel == (building ? 1 : 0) && a.builderIds.SequenceEqual(b.builderIds)
               && a.buildStartUtc == b.buildStartUtc && a.buildTotalSeconds == b.buildTotalSeconds && a.buildEndUtc == b.buildEndUtc && a.boosted == b.boosted
               && a.builtAtUtc == b.builtAtUtc && a.lastCrossingUtc == b.lastCrossingUtc && a.crossings == b.crossings;
    }

    // Level 1 against the Twig Dam of the last commit (namespace Old).
    static void TwigRegression()
    {
        double[] expected = { 240, 170, 139, 120, 108 };
        for (int n = 1; n <= 5; n++)
        {
            var d = new BridgeData(); var t = TripLogic.CreateNew(5, 10); var w = Wallet(50);
            Check(BridgeLogic.TryStartBuild(d, w, t, L, n, 1, 1000, out _, 0.5) && d.buildTotalSeconds == expected[n - 1] && w.Get(ResourceType.Wood) == 0 && t.FreeCount == 5 - n, "level 1 time " + n);
        }

        var rng = new Random(7);
        for (int run = 0; run < 5000; run++)
        {
            int count = rng.Next(-1, 8), slots = rng.Next(0, 3);
            double wood = rng.Next(0, 200);
            var tNew = TripLogic.CreateNew(5, 10); var tOld = TripLogic.CreateNew(5, 10);
            var wNew = Wallet(wood); var wOld = Wallet(wood);
            var dNew = new BridgeData(); var dOld = new Old.DamData();
            bool a = BridgeLogic.TryStartBuild(dNew, wNew, tNew, L, count, 1, 1000, out string e1, 0.5, slots);
            bool b = Old.DamLogic.TryStartBuild(dOld, wOld, tOld, count, 50, 1000, 240, out string e2, 0.5, 5, slots);
            Check(a == b && e1 == e2 && wNew.Get(ResourceType.Wood) == wOld.Get(ResourceType.Wood) && Same(dNew, dOld), "start " + run + " " + e1 + "/" + e2);
            if (!a) continue;

            double now = 1000 + rng.Next(0, 300);
            bool c = BridgeLogic.TryBoost(dNew, now, 0.5, out _), c2 = Old.DamLogic.TryBoost(dOld, now, 0.5, out _);
            Check(c == c2 && Same(dNew, dOld) && BridgeLogic.BuildProgress(dNew, now) == Old.DamLogic.BuildProgress(dOld, now), "boost " + run);

            for (int step = 0; step < 8; step++)
            {
                now += rng.Next(0, 4) == 0 ? rng.Next(0, 200000) : rng.Next(-30, 130);
                BridgeLogic.NormalizeClock(dNew, now); Old.DamLogic.NormalizeClock(dOld, now);
                bool done = Old.DamLogic.TryFinishBuild(dOld, now, tOld);
                var old = Old.DamLogic.Apply(dOld, now, 20, 8, OldTwig);
                var r = BridgeLogic.Advance(dNew, now, L, 8, tNew);
                Check(r.Finished == done && r.Total == old.Total && r.Amounts.SequenceEqual(old.Amounts) && Same(dNew, dOld) && tNew.FreeCount == tOld.FreeCount
                      && (old.Counted == 0 || r.Animal == OldTwig[old.FirstAnimal].Name), "toll " + run + " step " + step);
            }
        }

        var cap = new BridgeData { level = 1 };
        var res = BridgeLogic.Advance(cap, 100 * 3600, L, 8, TripLogic.CreateNew(5, 10));
        Check(res.Amounts[1] == 720 && res.Amounts[2] == 720 && res.Total == 18000, "level 1 cap 8h");
    }

    static void Upgrades()
    {
        var beavers = TripLogic.CreateNew(10, 10); var wallet = Wallet(1000);
        var d = new BridgeData { level = 1, lastCrossingUtc = 1000, xpLevel = 1 };
        Check(!BridgeLogic.TryStartBuild(d, wallet, beavers, L, 1, 1, 1000, out string err) && err == "player level too low", "level 2 needs player level 2");
        Check(!BridgeLogic.TryStartBuild(d, Wallet(119), beavers, L, 1, 2, 1000, out err) && err == "not enough wood", "level 2 wood");
        Check(!BridgeLogic.TryStartBuild(d, wallet, beavers, L, 1, 2, 1000, out err, 0.5, 0) && err == "No free task slot", "no slot");
        Check(!BridgeLogic.TryStartBuild(d, wallet, beavers, L, 6, 2, 1000, out err) && err == "max 5 beavers", "max builders");
        Check(wallet.Get(ResourceType.Wood) == 1000 && beavers.FreeCount == 10 && d.level == 1 && d.Phase == BridgePhase.Built, "refused changes nothing");

        Check(BridgeLogic.TryStartBuild(d, wallet, beavers, L, 1, 2, 1000, out _) && d.buildEndUtc == 1480 && d.level == 1 && d.targetLevel == 2
              && d.Phase == BridgePhase.Building && wallet.Get(ResourceType.Wood) == 880 && beavers.FreeCount == 9, "upgrade starts");
        Check(!BridgeLogic.TryStartBuild(d, wallet, beavers, L, 1, 9, 1000, out err) && err == "already being built", "one upgrade at a time");
        var r = BridgeLogic.Advance(d, 1200, L, 8, beavers);
        Check(!r.Finished && r.Total == 0 && r.Amounts[1] == 0 && d.level == 1 && d.lastCrossingUtc == 1000, "nothing is paid during an upgrade");
        r = BridgeLogic.Advance(d, 2000, L, 8, beavers);
        Check(r.Finished && d.level == 2 && d.targetLevel == 0 && beavers.FreeCount == 10 && r.Total == 34 && r.Amounts[1] == 17 && r.Amounts[2] == 17
              && d.lastCrossingUtc == 1480 + 34 * 15, "upgrade finished offline " + r.Total + " " + r.Amounts[1]);

        // 4 h of building (nothing paid) + 6 h at level 2.
        var cap = new BridgeData { level = 1, targetLevel = 2, lastCrossingUtc = 0, buildEndUtc = 4 * 3600, buildTotalSeconds = 4 * 3600 };
        r = BridgeLogic.Advance(cap, 10 * 3600, L, 8, beavers);
        Check(r.Finished && r.Amounts[1] == 720 && r.Amounts[2] == 720, "only after the upgrade " + r.Amounts[1]);
        var far = new BridgeData { level = 1, targetLevel = 2, lastCrossingUtc = 0, buildEndUtc = 3600, buildTotalSeconds = 3600 };
        r = BridgeLogic.Advance(far, 100 * 3600, L, 8, beavers);
        Check(r.Amounts[1] == 960 && r.Amounts[2] == 960, "only the new level after a long time " + r.Amounts[1]);

        // Level 3 = the old Log Dam times.
        foreach (var (n, seconds) in new[] { (1, 900), (2, 637), (5, 403), (8, 319) })
        {
            var up = new BridgeData { level = 2, lastCrossingUtc = 1000 }; var t = TripLogic.CreateNew(10, 10); var w = Wallet(250);
            Check(BridgeLogic.TryStartBuild(up, w, t, L, n, 3, 1000, out _, 0.5) && up.buildTotalSeconds == seconds && w.Get(ResourceType.Wood) == 50 && up.targetLevel == 3, "level 3 time " + n);
        }
        var three = new BridgeData { level = 2 };
        Check(!BridgeLogic.TryStartBuild(three, wallet, beavers, L, 1, 2, 1000, out err) && err == "player level too low", "level 3 needs player level 3");
        BridgeLogic.TryStartBuild(three, wallet, beavers, L, 8, 3, 1000, out _, 0.5);
        Check(BridgeLogic.TryBoost(three, 1000, 0.5, out _) && three.buildEndUtc == 1160 && !BridgeLogic.TryBoost(three, 1000, 0.5, out _), "boost once");

        // Level 3 pays the same apples, mushrooms and carrots per hour as the old Log Dam.
        var oldLog = new Old.DamData { phase = Old.DamPhase.Built };
        var o = Old.DamLogic.Apply(oldLog, 3600, 30, 8, OldLog);
        r = BridgeLogic.Advance(new BridgeData { level = 3 }, 3600, L, 8, beavers);
        Check(o.Amounts[3] == 60 && r.Amounts[3] == 60 && r.Amounts[4] == o.Amounts[4] && r.Amounts[5] == o.Amounts[5] && r.Amounts[1] == 60 && r.Amounts[2] == 60, "level 3 tolls");

        double xp = 0;
        var x = new BridgeData { level = 1 };
        Check(BridgeLogic.ClaimXp(x, L) == 30 && BridgeLogic.ClaimXp(x, L) == 0, "xp level 1 once");
        x.level = 2; xp += BridgeLogic.ClaimXp(x, L); x.level = 3; xp += BridgeLogic.ClaimXp(x, L);
        Check(xp == 130 && x.xpLevel == 3 && BridgeLogic.ClaimXp(x, L) == 0, "xp levels 2 and 3 once");
    }

    static void TradeReasons(string asset)
    {
        var all = new ResourceSources();
        all.Unlock(SourceIds.TwigDam); all.Unlock(SourceIds.LogDam);
        var offers = MarketLogic.DefaultOffers();

        // The whole table of pairs: a rate or none.
        var pairs = new Dictionary<ResourceType, string>
        {
            { ResourceType.Wood, "Acorns Nuts Apples Mushrooms Carrots" }, { ResourceType.Acorns, "Wood Nuts" }, { ResourceType.Nuts, "Wood Acorns" },
            { ResourceType.Apples, "Wood Carrots" }, { ResourceType.Mushrooms, "Wood" }, { ResourceType.Carrots, "Wood Apples" }
        };
        var full = new ResourceWallet();
        full.AddToAll(1000);
        foreach (var row in pairs)
            foreach (ResourceType get in row.Value.Split(' ').Select(n => (ResourceType)Enum.Parse(typeof(ResourceType), n)))
                Check(MarketLogic.WhyNotTrade(full, offers, row.Key, get, all, 1) == TradeBlock.None, "trade on " + row.Key + " " + get);
        foreach (var row in pairs)
            foreach (ResourceType get in new[] { ResourceType.Wood, ResourceType.Acorns, ResourceType.Nuts, ResourceType.Apples, ResourceType.Mushrooms, ResourceType.Carrots })
                if (!row.Value.Split(' ').Contains(get.ToString()))
                    Check(MarketLogic.WhyNotTrade(full, offers, row.Key, get, all, 1) == TradeBlock.NoOffer
                          && MarketLogic.TapText(offers, row.Key, get, all, full) == "No trade offered for this pair", "no rate " + row.Key + " " + get);

        // Each reason and its words.
        ResourceType? wood = ResourceType.Wood, apples = ResourceType.Apples, none = null;
        var poor = Wallet(14);
        Func<ResourceWallet, ResourceType?, ResourceType?, double, string> why = (w, g, r, n) =>
            MarketLogic.BlockText(MarketLogic.WhyNotTrade(w, offers, g, r, all, n), g);
        Check(why(full, none, none, 1) == "Choose what you give" && why(full, none, apples, 1) == "Choose what you give", "choose give");
        Check(why(full, wood, none, 1) == "Choose what you get", "choose get");
        Check(why(full, wood, wood, 1) == "No trade offered for this pair", "no pair");
        Check(why(poor, wood, apples, 1) == "Not enough Wood", "not enough for one");
        Check(why(Wallet(15), wood, apples, 2) == "Not enough Wood", "not enough for two");
        Check(why(full, wood, apples, 0) == "Set an amount" && why(full, wood, apples, 1.5) == "Set an amount", "set an amount");
        Check(why(Wallet(15), wood, apples, 1) == "", "wood for apples is on with 15 wood");
        Check(MarketLogic.WhyNotTrade(full, null, wood, apples, all, 1) == TradeBlock.NoOffer, "no offer list");

        // Also with the offers of the balance file, as in the game.
        var balance = new GameBalanceData { marketOffers = ReadOffers(asset) };
        var real = MarketLogic.ResolveOffers(balance.marketOffers);
        Check(balance.marketOffers.Count == 14, "offers read from the asset " + balance.marketOffers.Count);
        Check(MarketLogic.WhyNotTrade(Wallet(500), real, wood, apples, all, 3) == TradeBlock.None
              && MarketLogic.PreviewText(real[MarketLogic.FindOffer(real, ResourceType.Wood, ResourceType.Apples, all, full)], 3) == "45 Wood → 6 Apples", "asset: wood for apples");

        // Summary words, one and many.
        Check(MarketLogic.PreviewText(new MarketOffer(ResourceType.Apples, 1, ResourceType.Wood, 1), 1) == "1 Apple → 1 Wood", "one apple");

        // Before the Log Dam: apples are locked, a tap says so.
        var early = new ResourceSources();
        early.Unlock(SourceIds.TwigDam);
        Check(MarketLogic.TapText(offers, wood, ResourceType.Apples, early, full) == "Not available yet"
              && MarketLogic.TapText(offers, none, ResourceType.Acorns, early, full) == "Choose what you give"
              && MarketLogic.TapText(offers, wood, ResourceType.Acorns, early, full) == null, "taps");
    }

    static List<MarketOffer> ReadOffers(string asset)
    {
        string block = Regex.Match(File.ReadAllText(asset).Replace("\r", ""), @"  marketOffers:\n((?:  - .*\n|    .*\n)+)").Groups[1].Value;
        return Regex.Matches(block, @"give: (\d+)\n\s*giveAmount: ([\d.]+)\n\s*receive: (\d+)\n\s*receiveAmount: ([\d.]+)").Cast<Match>()
            .Select(m => new MarketOffer((ResourceType)int.Parse(m.Groups[1].Value), double.Parse(m.Groups[2].Value),
                                         (ResourceType)int.Parse(m.Groups[3].Value), double.Parse(m.Groups[4].Value))).ToList();
    }

    static void Buildings()
    {
        // Usable only when finished and not being upgraded.
        var data = new BuildingData();
        Check(data.State == BuildingState.NotBuilt && !data.IsUsable && data.BlockedKey == null, "not built");
        data.targetLevel = 1;
        Check(data.State == BuildingState.Building && !data.IsUsable && data.BlockedKey == "building.underConstruction", "under construction");
        data.level = 1; data.targetLevel = 0;
        Check(data.State == BuildingState.Ready && data.IsUsable && data.BlockedKey == null, "ready");
        data.targetLevel = 2;
        Check(data.State == BuildingState.Upgrading && !data.IsUsable && data.BlockedKey == "building.upgrading", "upgrading");
        Check(Texts.Get("building.underConstruction") == "Under construction" && Texts.Get("building.upgrading") == "Upgrading", "blocked texts");
        Check(!data.TryStartTask("research", 100, 0) && data.tasks.Count == 0, "no task while upgrading");

        // Tasks: pause and resume.
        data.targetLevel = 0;
        Check(data.TryStartTask("research", 100, 1000) && !data.TryStartTask("research", 100, 1000) && data.TryStartTask("training", 10, 1000), "tasks start once");
        data.PauseTasks(1040);
        BuildingTask research = data.FindTask("research"), training = data.FindTask("training");
        Check(research.paused && research.remainingSeconds == 60 && research.Remaining(999999) == 60, "paused with the time left");
        Check(!training.paused && training.Remaining(1040) == 0, "a finished task is not paused");
        Check(data.TakeFinishedTasks(999999).Count == 1 && data.tasks.Count == 1, "only the finished one is taken");
        data.PauseTasks(5000);
        Check(research.remainingSeconds == 60, "pausing twice changes nothing");
        data.ResumeTasks(9000);
        Check(!research.paused && research.endUtc == 9060 && research.Remaining(9030) == 30, "resumed");
        Check(data.TakeFinishedTasks(9059).Count == 0 && data.TakeFinishedTasks(9060).Count == 1, "finished after the pause");
        data.TryStartTask("research", 100, 9000);
        Check(data.NormalizeTasks(1000) && data.tasks[0].endUtc == 1100, "clock set back");

        // A bridge: the upgrade pauses, its end (also while the game was closed) resumes.
        var beavers = TripLogic.CreateNew(10, 10); var wallet = Wallet(1000);
        var d = new BridgeData { level = 1, lastCrossingUtc = 700, xpLevel = 1 };
        d.TryStartTask("work", 1000, 700);
        var r = BridgeLogic.Advance(d, 1000, L, 8, beavers); // the manager counts before it starts the upgrade
        Check(r.Total == 15, "tolls before the upgrade " + r.Total);
        Check(BridgeLogic.TryStartBuild(d, wallet, beavers, L, 1, 2, 1000, out _) && !d.IsUsable && d.State == BuildingState.Upgrading
              && d.tasks[0].paused && d.tasks[0].remainingSeconds == 700, "upgrade pauses the task");
        r = BridgeLogic.Advance(d, 1479, L, 8, beavers);
        Check(r.Total == 0 && r.Amounts.Sum() == 0 && !r.Finished, "no toll until the end of the upgrade");
        var copy = d.Copy();
        r = BridgeLogic.Advance(d, 1480 + 3600, L, 8, beavers);
        Check(r.Finished && d.IsUsable && r.Total == 240, "offline: tolls only after the end " + r.Total);
        Check(!d.tasks[0].paused && d.tasks[0].endUtc == 1480 + 700, "task goes on from the end of the upgrade");
        Check(copy.tasks[0].paused && copy.tasks[0].remainingSeconds == 700 && !ReferenceEquals(copy.tasks[0], d.tasks[0]), "a copy has its own tasks");
        r = BridgeLogic.Advance(d, 1480 + 3600, L, 8, beavers);
        Check(r.Total == 0, "no catching up");

        // The first construction: not usable, nothing paid.
        var fresh = new BridgeData { targetLevel = 1, buildStartUtc = 100, buildEndUtc = 400, buildTotalSeconds = 300 };
        r = BridgeLogic.Advance(fresh, 399, L, 8, beavers);
        Check(fresh.State == BuildingState.Building && !fresh.IsUsable && r.Total == 0, "first construction");

        // Saving: paused and running tasks.
        var save = new SaveData { wood = 3, lastSavedUtc = 5, beavers = new List<Beaver>() };
        save.bridges.Add(copy);
        save.bridges.Add(new BridgeData { level = 1, xpLevel = 1, tasks = new List<BuildingTask> { new BuildingTask { id = "a \"b\"", totalSeconds = 50, endUtc = 80 } } });
        string json = SaveCodec.ToJson(save);
        Check(SaveData.CurrentVersion == 8 && SaveCodec.TryParse(json, out SaveData back, out string e) && SaveCodec.ToJson(back) == json, "round trip with tasks");
        SaveCodec.TryParse(json, out back, out e);
        Check(back.bridges[0].tasks[0].paused && back.bridges[0].tasks[0].remainingSeconds == 700 && back.bridges[1].tasks[0].id == "a \"b\""
              && back.bridges[1].tasks[0].endUtc == 80 && !back.bridges[1].tasks[0].paused, "tasks read back");
        foreach (string bad in new[] { json.Replace("\"tasks\"", "\"tasksX\""), json.Replace("\"paused\": true", "\"paused\": 1"),
                                       json.Replace("\"remainingSeconds\": 700", "\"remainingSeconds\": -1"), json.Replace("\"id\": \"work\"", "\"id\": \"\"") })
            Check(bad != json && !SaveCodec.TryParse(bad, out _, out _), "broken task");

        // Version 7 (no tasks): the same bridge in the middle of its upgrade, nothing lost.
        var old = new SaveData { wood = 3, lastSavedUtc = 1200, beavers = new List<Beaver> { new Beaver { id = 1, capacity = 10 } } };
        old.bridges.Add(new BridgeData { level = 1, targetLevel = 2, xpLevel = 1, builderIds = new List<int> { 1 }, buildStartUtc = 1000,
                                         buildTotalSeconds = 480, buildEndUtc = 1480, lastCrossingUtc = 1180, crossings = 24 });
        string v7 = SaveCodec.ToJson(old).Replace("\"version\": 8", "\"version\": 7").Replace(", \"tasks\": []", "");
        Check(!v7.Contains("tasks") && SaveCodec.TryParse(v7, out SaveData seven, out e) && seven.version == 7 && seven.wood == 3, "version 7 loads");
        SaveCodec.TryParse(v7, out seven, out e);
        BridgeData one = seven.bridges[0];
        Check(one.level == 1 && one.targetLevel == 2 && one.crossings == 24 && one.buildEndUtc == 1480 && one.builderIds.Count == 1 && one.tasks.Count == 0, "version 7 progress kept");
        var team = TripLogic.CreateNew(1, 10);
        BridgeLogic.Reconcile(one, team, L);
        r = BridgeLogic.Advance(one, 1300, L, 8, team);
        Check(r.Total == 0 && one.crossings == 24, "version 7 upgrade: nothing paid until it ends");
        r = BridgeLogic.Advance(one, 1480 + 150, L, 8, team);
        Check(r.Finished && one.level == 2 && r.Total == 10 && one.crossings == 34, "version 7 upgrade finishes " + r.Total);
        Check(SaveCodec.ToJson(seven).Contains("\"version\": 8"), "written as version 8");
    }

    static void TwoBridges()
    {
        var beavers = TripLogic.CreateNew(5, 10); var wallet = Wallet(100);
        var a = new BridgeData(); var b = new BridgeData();
        Check(BridgeLogic.TryStartBuild(a, wallet, beavers, L, 3, 1, 1000, out _, 0.5, 2), "first");
        Check(!BridgeLogic.TryStartBuild(b, wallet, beavers, L, 3, 1, 1000, out string err) && err == "only 2 beavers are free", "shared pool");
        Check(BridgeLogic.TryStartBuild(b, wallet, beavers, L, 2, 1, 1100, out _, 0.5, 1) && !a.builderIds.Intersect(b.builderIds).Any() && beavers.FreeCount == 0
              && wallet.Get(ResourceType.Wood) == 0 && TaskSlotLogic.Used(0, 2) == 2, "second");
        BridgeData copy = b.Copy();
        BridgeLogic.TryBoost(a, 1000, 0.5, out _);
        Check(!b.boosted && b.buildEndUtc == copy.buildEndUtc, "boost only one");
        BridgeLogic.Advance(a, 1100, L, 8, beavers);
        BridgeLogic.Advance(b, 1100, L, 8, beavers);
        Check(a.level == 1 && b.level == 0 && b.Phase == BridgePhase.Building && beavers.FreeCount == 3, "finish only one");
        BridgeLogic.Advance(b, 5000, L, 8, beavers);
        var ra = BridgeLogic.Advance(a, 8000, L, 8, beavers); var rb = BridgeLogic.Advance(b, 8000, L, 8, beavers);
        Check(b.level == 1 && beavers.FreeCount == 5 && ra.Total > 0 && rb.Total > 0 && a.crossings != b.crossings, "own tolls");

        var x = new BridgeData { targetLevel = 1, builderIds = new List<int> { 1, 2, 99 }, buildTotalSeconds = 100, buildEndUtc = 500 };
        var y = new BridgeData { level = 1, targetLevel = 2, builderIds = new List<int> { 2, 3, 3 }, buildTotalSeconds = 100, buildEndUtc = 500 };
        var two = TripLogic.CreateNew(5, 10);
        BridgeLogic.Reconcile(x, two, L); BridgeLogic.Reconcile(y, two, L);
        Check(x.builderIds.SequenceEqual(new[] { 1, 2 }) && y.builderIds.SequenceEqual(new[] { 3 }) && two.FreeCount == 2, "no beaver twice");
        var broken = new BridgeData { level = 2, targetLevel = 3, buildEndUtc = 5000 };
        BridgeLogic.Reconcile(broken, two, L);
        Check(broken.buildTotalSeconds == 900 && broken.builderIds.Count == 1, "broken total repaired");
        var clock = new BridgeData { level = 1, lastCrossingUtc = 9000 };
        Check(BridgeLogic.NormalizeClock(clock, 100) && clock.lastCrossingUtc == 100, "clock back");
    }

    static void Migration(string root)
    {
        const string beavers = "\"beavers\": [{ \"id\": 1, \"capacity\": 10, \"buildPower\": 1 }], \"trips\": []";
        const string oldDam = "\"state\": \"Built\", \"buildEndUtc\": 10, \"boosted\": false, \"builtAtUtc\": 10, \"lastCrossingUtc\": 20, \"crossings\": 3";
        const string building = "\"state\": \"Building\", \"buildEndUtc\": 500, \"boosted\": true, \"builtAtUtc\": 0, \"lastCrossingUtc\": 0, \"crossings\": 0";
        foreach (bool built in new[] { true, false })
        {
            string dam = built ? oldDam : building;
            var texts = new Dictionary<int, string>
            {
                { 1, "{ \"version\": 1, \"wood\": 7, \"lastSavedUtc\": 100 }" },
                { 2, "{ \"version\": 2, \"wood\": 7, \"lastSavedUtc\": 100, " + beavers.Replace(", \"buildPower\": 1", "") + " }" },
                { 3, "{ \"version\": 3, \"wood\": 7, \"lastSavedUtc\": 100, \"acorns\": 2, \"nuts\": 3, \"dam\": { " + dam + " }, " + beavers.Replace(", \"buildPower\": 1", "") + " }" },
                { 4, "{ \"version\": 4, \"wood\": 7, \"lastSavedUtc\": 100, \"acorns\": 2, \"nuts\": 3, \"dam\": { " + dam + ", \"builderIds\": [1], \"buildStartUtc\": 100, \"buildTotalSeconds\": 400 }, " + beavers + " }" },
            };
            foreach (var kv in texts)
            {
                Check(SaveCodec.TryParse(kv.Value, out SaveData d, out string error) && d.bridges.Count == 2, "v" + kv.Key + " loads " + error);
                var first = d.bridges[0];
                Check(d.wood == 7 && d.bridges[1].Phase == BridgePhase.NotBuilt && d.bridges[1].xpLevel == 0, "v" + kv.Key + " second empty");
                if (kv.Key < 3) Check(first.Phase == BridgePhase.NotBuilt, "v" + kv.Key + " no dam");
                else if (built) Check(first.level == 1 && first.targetLevel == 0 && first.xpLevel == 1 && first.crossings == 3 && first.lastCrossingUtc == 20 && BridgeLogic.ClaimXp(first, L) == 0, "v" + kv.Key + " built dam");
                else Check(first.level == 0 && first.targetLevel == 1 && first.boosted && first.buildEndUtc == 500 && first.xpLevel == 0, "v" + kv.Key + " building dam");
                if (kv.Key == 4 && !built) Check(first.builderIds.SequenceEqual(new[] { 1 }) && first.buildTotalSeconds == 400 && first.buildStartUtc == 100, "v4 builders kept");
                Check(SaveCodec.TryParse(SaveCodec.ToJson(d), out SaveData again, out _) && again.version == SaveData.CurrentVersion && SaveCodec.ToJson(again) == SaveCodec.ToJson(d), "v" + kv.Key + " to the current version");
            }
        }

        // Version 5 written by its own code.
        var v5 = new Old5.SaveData { wood = 7, acorns = 2, nuts = 3, lastSavedUtc = 100, xp = 310, damXpGranted = true, beavers = new List<Beaver> { new Beaver { id = 1, capacity = 10 } } };
        v5.dam.phase = Old5.DamPhase.Built; v5.dam.crossings = 3; v5.dam.lastCrossingUtc = 20;
        string json5 = Old5.SaveCodec.ToJson(v5);
        Check(json5.Contains("\"version\": 5") && SaveCodec.TryParse(json5, out SaveData five, out _) && five.bridges[0].level == 1 && five.bridges[0].xpLevel == 1
              && five.bridges[0].crossings == 3 && five.bridges[1].Phase == BridgePhase.NotBuilt && five.xp == 310 && five.acorns == 2, "v5");

        // Version 6 written by the last commit: every combination of the two dams.
        var phases = new[] { Old.DamPhase.NotBuilt, Old.DamPhase.Building, Old.DamPhase.Built };
        foreach (var p1 in phases)
        foreach (var p2 in phases)
        {
            var v6 = new Old.SaveData { wood = 7, acorns = 2, nuts = 3, apples = 4, mushrooms = 5, carrots = 6, lastSavedUtc = 100, xp = 310,
                damXpGranted = p1 == Old.DamPhase.Built, logDamXpGranted = p2 == Old.DamPhase.Built, beavers = new List<Beaver>(), sources = new List<string> { "test_source" } };
            for (int i = 1; i <= 5; i++) v6.beavers.Add(new Beaver { id = i, capacity = 10 });
            v6.dam = OldDam(p1, new List<int> { 1, 2 });
            v6.logDam = OldDam(p2, new List<int> { 3, 4, 5 });
            string name = "v6 " + p1 + "/" + p2 + " ";
            Check(SaveCodec.TryParse(Old.SaveCodec.ToJson(v6), out SaveData d, out string error) && d.bridges.Count == 2, name + "loads " + error);
            Check(d.wood == 7 && d.acorns == 2 && d.nuts == 3 && d.apples == 4 && d.mushrooms == 5 && d.carrots == 6 && d.xp == 310 && d.sources.SequenceEqual(new[] { "test_source" }), name + "resources");
            Check(Kept(d.bridges[0], v6.dam, 1) && Kept(d.bridges[1], v6.logDam, 3), name + "dams kept");

            var trips = TripLogic.CreateNew(5, 10);
            foreach (var bridge in d.bridges) BridgeLogic.Reconcile(bridge, trips, L);
            int busy = (p1 == Old.DamPhase.Building ? 2 : 0) + (p2 == Old.DamPhase.Building ? 3 : 0);
            Check(trips.FreeCount == 5 - busy, name + "free beavers " + trips.FreeCount);
            Check(d.bridges.Sum(b => BridgeLogic.ClaimXp(b, L)) == 0, name + "no xp again");
            var sources = new ResourceSources(); sources.Load(d, L);
            Check(sources.IsUnlocked("test_source") && (p1 != Old.DamPhase.Built || sources.IsUnlocked("dam_twig")) && (p2 != Old.DamPhase.Built || sources.IsUnlocked("dam_log"))
                  && (p2 == Old.DamPhase.Built || !sources.IsUnlocked("dam_log")), name + "sources");

            // The twig dam pays the same after the change.
            if (p1 == Old.DamPhase.Built)
            {
                var oldCopy = v6.dam.Copy(); var newCopy = d.bridges[0].Copy();
                var o = Old.DamLogic.Apply(oldCopy, 5000, 20, 8, OldTwig);
                var r = BridgeLogic.Advance(newCopy, 5000, L, 8, trips);
                Check(r.Amounts.SequenceEqual(o.Amounts) && newCopy.lastCrossingUtc == oldCopy.lastCrossingUtc, name + "same toll");
            }

            // Constructions finish, the xp comes once.
            double xp = 0;
            foreach (var bridge in d.bridges) { BridgeLogic.Advance(bridge, 100000, L, 8, trips); xp += BridgeLogic.ClaimXp(bridge, L); }
            Check(xp == (p1 == Old.DamPhase.Building ? 30 : 0) + (p2 == Old.DamPhase.Building ? 80 : 0) && trips.FreeCount == 5, name + "xp after finishing " + xp);
            Check(SaveCodec.TryParse(SaveCodec.ToJson(d), out SaveData again, out _) && SaveCodec.ToJson(again) == SaveCodec.ToJson(d)
                  && again.bridges.Sum(b => BridgeLogic.ClaimXp(b, L)) == 0, name + "v7 round trip");
        }

        // A dam built before its xp was stored as given.
        var late = new Old.SaveData { beavers = new List<Beaver>(), logDam = OldDam(Old.DamPhase.Built, new List<int>()) };
        SaveCodec.TryParse(Old.SaveCodec.ToJson(late), out SaveData l, out _);
        Check(BridgeLogic.ClaimXp(l.bridges[1], L) == 80 && BridgeLogic.ClaimXp(l.bridges[1], L) == 0, "missing log dam xp given once");

        // More bridges in the file than configured stay in it.
        var extra = new SaveData { beavers = new List<Beaver>(), bridges = new List<BridgeData> { new BridgeData(), new BridgeData(), new BridgeData { level = 2 } } };
        Check(SaveCodec.TryParse(SaveCodec.ToJson(extra), out SaveData three, out _) && three.bridges.Count == 3 && three.bridges[2].level == 2, "extra bridge");
    }

    static Old.DamData OldDam(Old.DamPhase phase, List<int> builders)
    {
        if (phase == Old.DamPhase.NotBuilt) return new Old.DamData();
        if (phase == Old.DamPhase.Building)
            return new Old.DamData { phase = phase, builderIds = builders, buildStartUtc = 100, buildTotalSeconds = 900, buildEndUtc = 1000, boosted = true };
        return new Old.DamData { phase = phase, builtAtUtc = 1000, buildEndUtc = 1000, buildStartUtc = 100, buildTotalSeconds = 900, lastCrossingUtc = 1234, crossings = 11 };
    }

    static bool Kept(BridgeData a, Old.DamData b, int level)
    {
        return a.level == (b.phase == Old.DamPhase.Built ? level : 0) && a.targetLevel == (b.phase == Old.DamPhase.Building ? level : 0)
               && (int)a.Phase == (int)b.phase && a.builderIds.SequenceEqual(b.builderIds) && a.buildStartUtc == b.buildStartUtc && a.buildTotalSeconds == b.buildTotalSeconds
               && a.buildEndUtc == b.buildEndUtc && a.boosted == b.boosted && a.builtAtUtc == b.builtAtUtc && a.lastCrossingUtc == b.lastCrossingUtc && a.crossings == b.crossings;
    }

    static void Broken(string root)
    {
        var full = new SaveData { wood = 1, apples = 2.5, lastSavedUtc = 5, beavers = new List<Beaver>() };
        full.bridges.Add(new BridgeData { level = 2, targetLevel = 3, xpLevel = 2, builderIds = new List<int> { 2, 3 }, buildStartUtc = 10, buildTotalSeconds = 900, buildEndUtc = 910, boosted = true, lastCrossingUtc = 11, crossings = 12 });
        full.bridges.Add(new BridgeData { level = 1, xpLevel = 1 });
        string json = SaveCodec.ToJson(full);
        Check(SaveCodec.TryParse(json, out SaveData back, out string e) && SaveCodec.ToJson(back) == json && back.bridges[0].targetLevel == 3 && back.apples == 2.5, "v7 round trip " + e);
        string[] bad =
        {
            "", "garbage", json.Substring(0, json.Length / 2),
            json.Replace("\"bridges\":", "\"bridgesX\":"),
            json.Replace("\"level\": 2", "\"level\": -1"),
            json.Replace("\"level\": 2", "\"level\": 1.5"),
            json.Replace("\"targetLevel\": 3", "\"targetLevel\": \"x\""),
            json.Replace("\"xpLevel\": 2, ", ""),
            json.Replace("\"builderIds\": [2, 3]", "\"builderIds\": [0]"),
            json.Replace("\"crossings\": 12", "\"crossings\": -2"),
            json.Replace("\"apples\": 2.5", "\"apples\": -1"),
            json.Replace("\"version\": 8", "\"version\": 9"),
        };
        for (int i = 0; i < bad.Length; i++) Check(!SaveCodec.TryParse(bad[i], out _, out _), "broken v7 " + i);

        var v6 = new Old.SaveData { beavers = new List<Beaver>(), logDam = OldDam(Old.DamPhase.Built, new List<int>()) };
        string old = Old.SaveCodec.ToJson(v6);
        foreach (string text in new[] { old.Replace("\"logDam\":", "\"logDamX\":"), old.Replace("\"state\": \"Built\"", "\"state\": \"Broken\""),
                                        old.Replace("\"logDamXpGranted\": false", "\"logDamXpGranted\": 1"), old.Replace("\"damXpGranted\": false", "\"damXpGranted\": 1"),
                                        old.Replace("\"dam\":", "\"damX\":") })
            Check(text != old && !SaveCodec.TryParse(text, out _, out _), "broken v6");

        string dir = Temp(root, "save");
        SaveFile.Write(dir, full);
        full.apples = 9; SaveFile.Write(dir, full);
        File.WriteAllText(Path.Combine(dir, SaveFile.FileName), "broken");
        var warnings = new List<string>();
        SaveData fromBackup = SaveFile.Read(dir, warnings);
        Check(fromBackup != null && fromBackup.apples == 2.5 && fromBackup.bridges.Count == 2 && warnings.Count > 0, "backup used");
        SaveFile.DeleteAll(dir);
    }

    static string Temp(string root, string name)
    {
        string dir = Path.Combine(root, name);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        return dir;
    }

    // Reads the order templates of GameBalance.asset (the ones the game really uses).
    static List<OrderTemplate> AssetTemplates(string asset)
    {
        string text = File.ReadAllText(asset).Replace("\r\n", "\n");
        string block = text.Substring(text.IndexOf("  orderTemplates:\n"));
        block = block.Substring(0, block.IndexOf("  taskSlotUnlockLevels:"));
        var list = new List<OrderTemplate>();
        foreach (string part in block.Split(new[] { "  - id: " }, StringSplitOptions.None).Skip(1))
        {
            var t = new OrderTemplate { id = part.Substring(0, part.IndexOf('\n')) };
            foreach (Match m in Regex.Matches(part, @"- resource: (\d+)\n\s+amount: (\d+)"))
                t.requirements.Add(new OrderRequirement { resource = (ResourceType)int.Parse(m.Groups[1].Value), amount = int.Parse(m.Groups[2].Value) });
            t.xpReward = int.Parse(Regex.Match(part, @"xpReward: (\d+)").Groups[1].Value);
            t.minLevel = int.Parse(Regex.Match(part, @"minLevel: (\d+)").Groups[1].Value);
            t.requiresDam = part.Contains("requiresDam: 1");
            t.requiresLogDam = part.Contains("requiresLogDam: 1");
            list.Add(t);
        }
        return list;
    }

    static string Text(OrderTemplate t)
    {
        return t.id + " " + t.xpReward + " " + t.minLevel + " " + t.requiresDam + " " + t.requiresLogDam + " " + string.Join(",", t.requirements.Select(r => r.resource + ":" + r.amount));
    }

    static void Orders(string asset)
    {
        var templates = AssetTemplates(asset);
        Check(templates.Select(Text).SequenceEqual(OrderDefaults.Templates().Select(Text)), "asset templates = built-in");
        string[] fresh = { "apples_10", "mushrooms_10", "carrots_10", "apples_5_carrots_5", "wood_150" };

        Func<int, bool, HashSet<string>> drawn = (level, logBuilt) =>
        {
            var seen = new HashSet<string>();
            var rng = new Random(1);
            for (int i = 0; i < 400; i++)
            {
                var board = OrderBoard.FromSave(null, 3);
                board.Refill(0, templates, new OrderContext { Level = level, DamBuilt = true, LogDamBuilt = logBuilt }, rng, 30);
                foreach (var slot in board.Slots) seen.Add(slot.templateId);
            }
            return seen;
        };
        Check(!drawn(2, true).Overlaps(fresh), "level 2: none of the new");
        Check(drawn(3, false).Intersect(fresh).SequenceEqual(new[] { "wood_150" }), "level 3 without log dam: only wood_150");
        Check(fresh.All(drawn(3, true).Contains), "level 3 with log dam: all");

        var one = OrderBoard.FromSave(new List<OrderSlot> { new OrderSlot { templateId = "apples_5_carrots_5", state = OrderState.Active, xpReward = 60,
            requirements = templates.Find(t => t.id == "apples_5_carrots_5").requirements } }, 1);
        var w = new ResourceWallet();
        w.Set(ResourceType.Apples, 5); w.Set(ResourceType.Carrots, 4);
        Check(!one.TryDeliver(0, w, 0, 30, out _, out _) && w.Get(ResourceType.Apples) == 5, "not enough carrots");
        w.Set(ResourceType.Carrots, 5);
        Check(one.TryDeliver(0, w, 0, 30, out double xp, out _) && xp == 60 && w.Get(ResourceType.Apples) == 0 && w.Get(ResourceType.Carrots) == 0, "deliver");
    }

    static double Value(ResourceType t) => t == ResourceType.Wood ? 1 : (t == ResourceType.Acorns || t == ResourceType.Nuts) ? 10.0 / 3 : 4;

    static void Market(string asset)
    {
        string text = File.ReadAllText(asset).Replace("\r\n", "\n");
        var custom = new List<MarketOffer>();
        foreach (Match m in Regex.Matches(text, @"- give: (\d+)\n\s+giveAmount: (\d+)\n\s+receive: (\d+)\n\s+receiveAmount: (\d+)"))
            custom.Add(new MarketOffer((ResourceType)int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), (ResourceType)int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value)));
        var offers = MarketLogic.ResolveOffers(custom);
        Func<MarketOffer, string> show = o => o.giveAmount + " " + o.give + ">" + o.receiveAmount + " " + o.receive;
        Check(offers.Count == 14 && offers.Select(show).SequenceEqual(MarketLogic.DefaultOffers().Select(show)), "asset offers = built-in, 14");

        for (int i = 0; i < offers.Count; i++)
        {
            double gets = offers[i].receiveAmount * Value(offers[i].receive), pays = offers[i].giveAmount * Value(offers[i].give);
            Check(i < 6 ? gets <= pays + 1e-9 : gets < pays, "offer value: " + show(offers[i]));
        }
        // No cycle of offers gains: longest path of log(rate) must settle (Bellman-Ford).
        int n = ResourceWallet.TypeCount;
        var way = new double[n, n];
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) way[i, j] = double.NegativeInfinity;
        foreach (var o in offers) way[(int)o.give, (int)o.receive] = Math.Max(way[(int)o.give, (int)o.receive], Math.Log(o.receiveAmount / o.giveAmount));
        for (int k = 0; k < n; k++) for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) way[i, j] = Math.Max(way[i, j], way[i, k] + way[k, j]);
        for (int i = 0; i < n; i++) Check(!(way[i, i] >= 0), "no profitable cycle " + i);

        var all = new ResourceSources(); all.Unlock(SourceIds.TwigDam); all.Unlock(SourceIds.LogDam);
        Check(MarketLogic.VisibleOffers(offers, all, new ResourceWallet()).Count == 14, "all offers with both dams");
        Check(MarketLogic.ConfirmText(offers[7], 10) == "Are you sure?\nTrade 150 Wood for 20 Mushrooms?", "confirm text");
        var w = Wallet(15);
        Check(MarketLogic.TryTrade(w, offers, 6, 1, all, out _) && w.Get(ResourceType.Apples) == 2 && w.Get(ResourceType.Wood) == 0, "trade wood to apples");
        Check(!MarketLogic.TryTrade(w, offers, 9, 1, all, out _) && w.Get(ResourceType.Apples) == 2, "refused trade");
    }

    static void Sources(string root, string asset)
    {
        var offers = MarketLogic.DefaultOffers();
        var types = Enumerable.Range(0, ResourceWallet.TypeCount).Select(i => (ResourceType)i).ToArray();
        Func<ResourceSources, ResourceWallet, List<MarketOffer>> visible = (s, w) => MarketLogic.VisibleOffers(offers, s, w).Select(i => offers[i]).ToList();
        var empty = new ResourceWallet();

        var none = new ResourceSources(B.resourceUnlockRules);
        Check(none.IsResourceAvailable(ResourceType.Wood) && types.Skip(1).All(t => !none.IsResourceAvailable(t)), "only wood at start");
        Check(visible(none, empty).Count == 0, "no source, no offers");

        var twig = new ResourceSources(B.resourceUnlockRules);
        int events = 0; twig.Unlocked += id => events++;
        Check(twig.Unlock("dam_twig") && !twig.Unlock("dam_twig") && !twig.Unlock("") && !twig.Unlock(null) && events == 1 && twig.IsUnlocked("dam_twig"), "unlock once");
        Check(visible(twig, empty).Count == 6 && visible(twig, empty).All(o => o.give <= ResourceType.Nuts && o.receive <= ResourceType.Nuts), "twig: 6 offers");

        var logOnly = new ResourceSources(); logOnly.Unlock("dam_log");
        Check(visible(logOnly, empty).Count == 8 && visible(logOnly, empty).All(o => new[] { o.give, o.receive }.All(t => t == ResourceType.Wood || t >= ResourceType.Apples)), "log: 8 offers");

        // Every offer, with a full store: never receive a resource without a source.
        foreach (var src in new[] { none, twig, logOnly })
        {
            var full = new ResourceWallet(); foreach (var t in types) full.Set(t, 1000);
            for (int i = 0; i < offers.Count; i++)
            {
                var o = offers[i]; double before = full.Get(o.receive), had = full.Get(o.give);
                bool ok = MarketLogic.TryTrade(full, offers, i, 1, src, out string err);
                Check(ok == src.IsResourceAvailable(o.receive), "trade allowed " + i);
                if (!ok) Check(full.Get(o.receive) == before && full.Get(o.give) == had && err == "resource not available yet", "refused unchanged " + i);
            }
            Check(!MarketLogic.TryTrade(full, offers, 0, 1, null, out _), "no sources object");
        }

        // A stock of a resource without a source can be traded away, never received.
        var stock = new ResourceWallet(); stock.Set(ResourceType.Apples, 3);
        var shown = visible(none, stock);
        Check(shown.Count == 1 && shown[0].give == ResourceType.Apples && shown[0].receive == ResourceType.Wood, "leftover apples to wood");
        Check(visible(twig, stock).All(o => o.receive != ResourceType.Apples), "never receive apples");
        Check(MarketLogic.TryTrade(stock, offers, offers.IndexOf(shown[0]), 1, none, out _) && stock.Get(ResourceType.Wood) == 10 && visible(none, stock).Count == 0, "gone when empty");

        // Persistence.
        var data = new SaveData { beavers = new List<Beaver>(), sources = twig.Snapshot() };
        data.sources.Add("test_source");
        string dir = Temp(root, "sources"); SaveFile.Write(dir, data);
        var back = SaveFile.Read(dir, new List<string>());
        var loaded = new ResourceSources(); loaded.Load(back, L);
        Check(back.version == 8 && loaded.IsUnlocked("dam_twig") && loaded.IsUnlocked("test_source") && !loaded.IsUnlocked("dam_log"), "saved and loaded");
        data.sources = loaded.Snapshot(); SaveFile.Write(dir, data);
        Check(SaveFile.Read(dir, new List<string>()).sources.SequenceEqual(new[] { "dam_twig", "test_source" }), "second round trip");
        SaveFile.DeleteAll(dir);

        // Saves without the field (versions 1-6 from older builds): built dams count.
        var built = new SaveData { beavers = new List<Beaver>() };
        built.bridges = new List<BridgeData> { new BridgeData { level = 1 }, new BridgeData { targetLevel = 3 } };
        string json = SaveCodec.ToJson(built).Replace("  \"sources\": [],\n", "");
        Check(!json.Contains("sources") && SaveCodec.TryParse(json, out SaveData old, out _) && old.sources.Count == 0, "no field");
        var derived = new ResourceSources(); SaveCodec.TryParse(json, out SaveData o2, out _); derived.Load(o2, L);
        Check(derived.IsUnlocked("dam_twig") && !derived.IsUnlocked("dam_log"), "built dam unlocks, building does not");
        built.bridges[1].level = 3; derived.Load(built, L);
        Check(derived.IsUnlocked("dam_log"), "log dam unlocks");
        derived.Load(new SaveData(), L); derived.Load(null, L);
        Check(derived.IsUnlocked("dam_twig") && derived.IsUnlocked("dam_log"), "never locked again");
        SaveCodec.TryParse("{ \"version\": 1, \"wood\": 7, \"lastSavedUtc\": 100 }", out SaveData v1, out _);
        var fresh = new ResourceSources(); fresh.Load(v1, L);
        Check(v1 != null && fresh.Snapshot().Count == 0, "v1 has no sources");
        string good = SaveCodec.ToJson(data);
        foreach (string bad in new[] { "\"sources\": 5,", "\"sources\": [1],", "\"sources\": [\"\"]," })
            Check(!SaveCodec.TryParse(Regex.Replace(good, "\"sources\": \\[[^\\]]*\\],", bad), out _, out _), "broken " + bad);

        // A new source and a new resource by configuration only (the test adds one entry to ResourceType).
        var balance = new GameBalanceData();
        balance.resourceUnlockRules.Add(new ResourceUnlockRule(ResourceType.TestResource, "test_source", "other_source"));
        balance.marketOffers.Add(new MarketOffer(ResourceType.Wood, 20, ResourceType.TestResource, 1));
        var mine = new ResourceSources(balance.resourceUnlockRules);
        var list = MarketLogic.ResolveOffers(balance.marketOffers);
        var wood = Wallet(20);
        Check(ResourceWallet.TypeCount == 7 && !mine.IsResourceAvailable(ResourceType.TestResource) && MarketLogic.VisibleOffers(list, mine, wood).Count == 0, "test resource locked");
        mine.Unlock("test_source");
        var now = MarketLogic.VisibleOffers(list, mine, wood);
        Check(now.Count == 1 && MarketLogic.TryTrade(wood, list, now[0], 1, mine, out _) && wood.Get(ResourceType.TestResource) == 1, "test_source unlocks and trades");
        Check(ResourceNames.One(ResourceType.TestResource) == "TestResource" && ResourceNames.One(ResourceType.Wood) == "Wood", "names");
        var other = new ResourceSources(new List<ResourceUnlockRule> { new ResourceUnlockRule(ResourceType.Apples, "test_source") });
        other.Unlock("test_source");
        Check(other.IsResourceAvailable(ResourceType.Apples) && !other.IsResourceAvailable(ResourceType.Carrots), "config overrides one rule");
        Check(!new ResourceSources().IsResourceAvailable(ResourceType.TestResource), "no rule, not available");

        // The rules of the asset are the built-in ones.
        string text = File.ReadAllText(asset).Replace("\r\n", "\n");
        var rules = Regex.Matches(text.Substring(text.IndexOf("  resourceUnlockRules:\n")), @"- resource: (\d+)\n\s+sources:\n\s+- (\w+)")
            .Cast<Match>().Select(m => (ResourceType)int.Parse(m.Groups[1].Value) + ":" + m.Groups[2].Value);
        Check(rules.SequenceEqual(ResourceSources.DefaultRules().Select(r => r.resource + ":" + string.Join(",", r.sources))), "asset rules = built-in");
    }

    // The new window: every selection, slider numbers and texts.
    static void Layout()
    {
        var offers = MarketLogic.DefaultOffers();
        var types = Enumerable.Range(0, 6).Select(i => (ResourceType)i).ToArray();
        var states = new[] { new string[0], new[] { "dam_twig" }, new[] { "dam_log" }, new[] { "dam_twig", "dam_log" } };
        foreach (var state in states)
        foreach (bool stocked in new[] { false, true })
        {
            var src = new ResourceSources(); foreach (var id in state) src.Unlock(id);
            var w = new ResourceWallet(); if (stocked) foreach (var x in types) w.Set(x, 100);
            foreach (var g in types)
            {
                var from = MarketLogic.GetOffersFor(offers, g, src, w);
                Check(from.All(i => offers[i].give == g && src.IsResourceAvailable(offers[i].receive)), "offers for " + g);
                var expected = offers.Where(o => o.give == g && src.IsResourceAvailable(o.receive) && (src.IsResourceAvailable(g) || w.Get(g) > 0)).ToList();
                Check(from.Select(i => offers[i]).SequenceEqual(expected), "all offers for " + g);
                Check(MarketLogic.CanGive(g, src, w) == (src.IsResourceAvailable(g) || stocked), "can give " + g);
                foreach (var r in types)
                {
                    int found = MarketLogic.FindOffer(offers, g, r, src, w);
                    var match = expected.FirstOrDefault(o => o.receive == r);
                    Check(match == null ? found == -1 : offers[found] == match, "find " + g + ">" + r);
                    if (found >= 0) Check(src.IsResourceAvailable(r), "never receive locked " + r);
                }
            }
        }
        var none = new ResourceSources(); var stock = new ResourceWallet(); stock.Set(ResourceType.Apples, 7);
        Check(MarketLogic.CanGive(ResourceType.Apples, none, stock) && !MarketLogic.CanGive(ResourceType.Carrots, none, stock), "leftover give");
        Check(MarketLogic.FindOffer(offers, ResourceType.Apples, ResourceType.Wood, none, stock) >= 0 && MarketLogic.FindOffer(offers, ResourceType.Wood, ResourceType.Apples, none, stock) == -1, "leftover: give yes, get no");
        Check(MarketLogic.FindOffer(offers, ResourceType.Wood, ResourceType.Wood, none, stock) == -1 && !MarketLogic.CanGive((ResourceType)99, none, stock) && !MarketLogic.CanGive(ResourceType.Wood, null, stock), "no offer / bad input");

        // Slider numbers.
        var full = new ResourceSources(); full.Unlock("dam_twig"); full.Unlock("dam_log");
        var wallet = Wallet(100);
        var o0 = offers[MarketLogic.FindOffer(offers, ResourceType.Wood, ResourceType.Acorns, full, wallet)];
        double max = MarketLogic.MaxTrades(wallet, o0);
        Check(max == 8 && MarketLogic.TimesFromSlider(0, max) == 1 && MarketLogic.TimesFromSlider(1, max) == 8 && MarketLogic.TimesFromSlider(2, max) == 8 && MarketLogic.TimesFromSlider(-1, max) == 1, "slider ends");
        for (int n = 1; n <= 8; n++) Check(MarketLogic.TimesFromSlider((float)MarketLogic.SliderFromTimes(n, max), max) == n, "slider round trip " + n);
        for (int n = 1; n <= 5000; n++) Check(MarketLogic.TimesFromSlider((float)MarketLogic.SliderFromTimes(n, 5000), 5000) == n, "big slider " + n);
        Check(MarketLogic.MaxTrades(Wallet(11), o0) == 0 && MarketLogic.ClampTimes(5, 0) == 1 && MarketLogic.TimesFromSlider(0.7, 0) == 1 && MarketLogic.SliderFromTimes(1, 0) == 0 && MarketLogic.SliderFromTimes(1, 1) == 1, "max 0 and 1");
        Check(MarketLogic.ClampTimes(0, 8) == 1 && MarketLogic.ClampTimes(9, 8) == 8 && MarketLogic.ClampTimes(double.MaxValue, 8) == 8 && MarketLogic.ClampTimes(double.NaN, 8) == 1 && MarketLogic.ClampTimes(2.7, 8) == 2, "clamp");
        double huge = MarketLogic.MaxTrades(Wallet(1e300), o0);
        var rich = Wallet(1e300);
        Check(MarketLogic.TimesFromSlider(1, huge) == huge && MarketLogic.TryTrade(rich, offers, 0, huge, full, out _) , "huge max");
        var t = Wallet(36);
        int i0 = MarketLogic.FindOffer(offers, ResourceType.Wood, ResourceType.Acorns, full, t);
        Check(MarketLogic.CanPressTrade(t, offers, i0, 1) && MarketLogic.CanPressTrade(t, offers, i0, 3), "trade button on");
        Check(!MarketLogic.CanPressTrade(t, offers, i0, 4) && !MarketLogic.CanPressTrade(Wallet(11), offers, i0, 1), "trade button off: not enough");
        Check(!MarketLogic.CanPressTrade(t, offers, -1, 1) && !MarketLogic.CanPressTrade(t, offers, i0, 0) && !MarketLogic.CanPressTrade(t, offers, i0, 1.5)
              && !MarketLogic.CanPressTrade(t, offers, 99, 1) && !MarketLogic.CanPressTrade(null, offers, i0, 1) && !MarketLogic.CanPressTrade(t, null, i0, 1), "trade button off: no selection / bad");
        Check(MarketLogic.PreviewText(o0, 3) == "36 Wood → 6 Acorns" && MarketLogic.PreviewText(o0, 0) == "" && MarketLogic.PreviewText(null, 1) == "", "preview");
    }

    static void TripsSlotsXp()
    {
        var t = TripLogic.CreateNew(5, 10);
        Check(t.TrySend(3, 1000, 300, out Trip trip, out _) && trip.load == 30 && t.FreeCount == 2, "send");
        Check(!t.TrySend(1, 1000, 300, out _, out string e, 0, 0) && e == "No free task slot", "trip slot");
        Check(t.TryBoost(trip, 1000, 0.5, 300, out _) && trip.endUtc == 1150 && t.CompleteFinished(1150).Count == 1 && t.FreeCount == 5, "boost and return");
        int[] levels = B.taskSlotUnlockLevels.ToArray();
        Check(new[] { 1, 2, 3, 4, 6, 8 }.Select(l => TaskSlotLogic.SlotsForLevel(l, levels)).SequenceEqual(new[] { 1, 2, 2, 3, 4, 5 }), "slots per level");
        Check(TaskSlotLogic.Used(2, 2) == 4 && TaskSlotLogic.Free(2, 3) == 0 && TaskSlotLogic.MaxBeavers(5, 8) == 5, "slot math");
        var table = B.GetXpThresholds();
        Check(XpLogic.LevelFromXp(299, table, 1.8) == 2 && XpLogic.LevelFromXp(300, table, 1.8) == 3 && XpLogic.AddXp(10, -1) == 10, "xp levels");
    }
}
