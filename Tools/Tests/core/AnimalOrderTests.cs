using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BeaverTown;

// No tolls, animals waiting before an upgraded bridge, and the orders of the animals.
static class AnimalOrderTests
{
    public static int checks, failed;

    static readonly GameBalanceData B = new GameBalanceData();

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failed++; Console.WriteLine("FAIL: " + what); }
    }

    static ResourceWallet Store(int level)
    {
        var w = new ResourceWallet();
        w.CapacityProvider = t => B.StorageCapacity(t, level);
        return w;
    }

    public static void Run(string asset)
    {
        NoToll(asset);
        Waiting();
        Orders(asset);
        Cooldowns();
        Saves();
        Daily();
        Badge();
        AdNotes();
        AdButtons();
        Window();
        Repeats(asset);
        NewDay();
        Table();
    }

    static void NoToll(string asset)
    {
        Check(!B.tollEnabled, "tolls are off");
        Check(Regex.IsMatch(File.ReadAllText(asset), @"  tollEnabled: 0\r?\n"), "tolls are off in the asset");
        IList<BridgeLevel> levels = B.GetBridgeLevels();
        var beavers = TripLogic.CreateNew(3, 10);
        for (int level = 1; level <= levels.Count; level++)
        {
            foreach (int away in new[] { 30, 3600, 100000 })
            {
                var paid = new BridgeData { level = level, xpLevel = level, lastCrossingUtc = 100 };
                var free = paid.Copy();
                var with = BridgeLogic.Advance(paid, 100 + away, levels, 8, beavers);
                var without = BridgeLogic.Advance(free, 100 + away, levels, 8, beavers, null, null, false);
                Check(without.Total == with.Total && without.Total > 0, "animals still cross, level " + level);
                Check(without.Amounts.Sum() == 0 && with.Amounts.Sum() > 0, "nothing paid, level " + level + " after " + away);
                Check(free.crossings == paid.crossings && free.lastCrossingUtc == paid.lastCrossingUtc, "same count of crossings");
            }
            // A full store does not stop an animal when nothing is paid.
            var full = new BridgeData { level = level, xpLevel = level, lastCrossingUtc = 100 };
            var r = BridgeLogic.Advance(full, 4000, levels, 8, beavers, new double[ResourceWallet.TypeCount], null, false);
            Check(r.Total > 0 && r.Animal.Length > 0 && r.Amounts.Sum() == 0, "full store, level " + level);
        }
        // An upgrade that ends while the game is closed pays nothing either.
        var bridge = new BridgeData { level = 1, targetLevel = 2, xpLevel = 1, builderIds = new List<int> { 1 }, buildStartUtc = 1000, buildTotalSeconds = 480, buildEndUtc = 1480, lastCrossingUtc = 700 };
        var end = BridgeLogic.Advance(bridge, 9000, levels, 8, beavers, null, null, false);
        Check(end.Finished && bridge.level == 2 && end.Total > 0 && end.Amounts.Sum() == 0, "offline upgrade without tolls");
    }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
    // The Dev panel: columns of equal buttons that always stay on the screen, read down the columns from the left, the counter under all of them.
    static void DevPanelTests()
    {
        var screens = new[] { (1920, 1080), (1280, 720), (2400, 1080), (1600, 900), (960, 540), (2778, 1284), (1334, 750) };
        foreach (var (w, h) in screens)
        {
            float scale = (float)Math.Sqrt(w / 1920.0 * (h / 1080.0)), cw = w / scale, ch = h / scale;
            foreach (int buttons in new[] { 1, 2, 5, 14, 15, 20, 30, 45, 60 })
            {
                int columns = DevPanelLayout.Columns(buttons, cw, ch);
                string where = w + "x" + h + " with " + buttons + " buttons";
                Check(columns >= 2, where + ": two columns at least");
                Check(DevPanelLayout.Fits(buttons, columns, cw, ch), where + ": the panel is " + DevPanelLayout.Width(columns) + "x" + DevPanelLayout.Height(buttons, columns) + " in " + cw + "x" + ch + ", " + columns + " columns");
                if (columns > 2) Check(!DevPanelLayout.Fits(buttons, columns - 1, cw, ch), where + ": no more columns than needed");
                float half = DevPanelLayout.Width(columns) * 0.5f;
                int rows = DevPanelLayout.Rows(buttons, columns);
                float lastBottom = 0f;
                for (int i = 0; i < buttons; i++)
                {
                    DevPanelLayout.Place(i, buttons, columns, out float x, out float y);
                    Check(x - DevPanelLayout.ButtonWidth * 0.5f >= -half && x + DevPanelLayout.ButtonWidth * 0.5f <= half && y + DevPanelLayout.ButtonHeight * 0.5f <= 0f, where + ": button " + i + " is in the panel");
                    Check(-(y - DevPanelLayout.ButtonHeight * 0.5f) <= DevPanelLayout.Height(buttons, columns) - DevPanelLayout.CounterHeight, where + ": button " + i + " is over the counter");
                    lastBottom = Math.Min(lastBottom, y - DevPanelLayout.ButtonHeight * 0.5f);
                    if (i > 0)
                    {
                        DevPanelLayout.Place(i - 1, buttons, columns, out float px, out float py);
                        bool sameColumn = i % rows != 0;
                        Check(sameColumn ? (px == x && py > y) : (x > px && py <= y + 0.01f + rows * (DevPanelLayout.ButtonHeight + DevPanelLayout.Gap)), where + ": button " + i + " follows the one before it down the column");
                        if (sameColumn) Check(py - y - DevPanelLayout.ButtonHeight >= DevPanelLayout.Gap - 0.01f, where + ": the gap between rows");
                    }
                }
                Check(DevPanelLayout.CounterY(buttons, columns) + DevPanelLayout.CounterHeight * 0.5f <= lastBottom + 0.01f, where + ": the counter is under the buttons");
            }
        }
        DevPanelLayout.Place(0, 14, 2, out float x0, out float y0);
        DevPanelLayout.Place(6, 14, 2, out float x6, out float y6);
        DevPanelLayout.Place(7, 14, 2, out float x7, out float y7);
        Check(x0 < 0f && x7 > 0f && y0 == y7 && y6 < y0, "14 buttons: 7 in the left column, then 7 in the right one");
    }
#endif

    static void Waiting()
    {
        var s = new AnimalSettings();
        Check(s.animalWaitGap == 40 && s.animalWaitMax == 3, "gap 40, at most 3");
        float gap = 0.4f;
        float[] one = AnimalMath.WaitStops(new[] { 5f }, gap, 3);
        Check(one[0] == gap, "one waits a gap before the ramp");
        // nearest first, each a gap behind, the fourth and fifth have no room
        float[] many = AnimalMath.WaitStops(new[] { 9f, 2f, 5f, 12f, 7f }, gap, 3);
        Check(Math.Abs(many[1] - 0.4f) < 1e-5 && Math.Abs(many[2] - 0.8f) < 1e-5 && Math.Abs(many[4] - 1.2f) < 1e-5, "a queue with gaps");
        Check(many[0] < 0 && many[3] < 0 && many.Count(x => x >= 0) == 3, "at most three");
        // one that is already past its place stands where it is, never walks back
        float[] near = AnimalMath.WaitStops(new[] { 0.1f, 0.2f, 3f }, gap, 3);
        Check(near[0] == 0.1f && near[1] == 0.2f && Math.Abs(near[2] - 1.2f) < 1e-5, "past its place");
        float[] behind = AnimalMath.WaitStops(new[] { 0.6f, 0.7f }, gap, 3);
        Check(behind[0] == 0.4f && behind[1] == 0.7f, "second is closer than its place");
        Check(AnimalMath.WaitStops(new float[0], gap, 3).Length == 0, "nobody coming");

        // walking up to the place and no further
        float time = 0f, speed = 0.9f, stop = 2f;
        for (int i = 0; i < 1000; i++)
        {
            float next = AnimalMath.WalkOn(time, 0.016f, stop, speed);
            Check(next >= time && next * speed <= stop + 1e-4, "never past the place");
            time = next;
        }
        Check(Math.Abs(time * speed - stop) < 1e-4, "arrives");

        // without tolls there is no stop on the bridge
        var path = new AnimalPath(new List<float> { 10, 7, 3, 0 }, new List<float> { 0, 0, 0, 0 }, 1, 2);
        float walk = path.Length / s.walkSpeed;
        float atPay = path.PayAt / s.walkSpeed + 0.1f;
        Check(AnimalMath.At(s, path, atPay).Paying && !AnimalMath.At(s, path, atPay, 1f, false).Paying, "no pause without tolls");
        Check(AnimalMath.At(s, path, walk + 0.01f, 1f, false).Done && !AnimalMath.At(s, path, walk + 0.01f).Done, "shorter way in time");
    }

    static OrderBoard Board(int playerLevel, int bridgeLevel, int seed = 1, long now = 1000)
    {
        AnimalOrderRules rules = B.GetOrderRules();
        var board = OrderBoard.FromSave((IList<OrderSlot>)null, 3);
        board.RefillAnimals(now, rules, playerLevel, bridgeLevel, t => B.StorageCapacity(t, playerLevel), new Random(seed));
        return board;
    }

    static void Orders(string asset)
    {
        AnimalOrderRules rules = B.GetOrderRules();
        // Unity may write a packed list with an "i" after it.
        string text = Regex.Replace(File.ReadAllText(asset).Replace("\r\n", "\n"), "([0-9a-f]{8})i\n", "$1\n");
        foreach (string line in new[] { "  orderSlots: 3", "  - animal: mouse\n    bridgeLevel: 1\n    gives: 03000000", "  - animal: squirrel\n    bridgeLevel: 1\n    gives: 03000000",
                                        "  - animal: hedgehog\n    bridgeLevel: 3\n    gives: 040000000500000006000000", "  orderPayments:\n  - resource: 0\n    baseAmount: 20",
                                        "  orderRewardFactor: 0.85", "  orderAmountPerLevel: 0.08", "  orderXpBase: 10", "  orderXpPerLevel: 0.05",
                                        "  orderCooldownBaseSeconds: 1200", "  orderCooldownPerLevelSeconds: 1200", "  orderCooldownMaxSeconds: 14400",
                                        "  dailyOrderWood: 120", "  dailyOrderXpFactor: 3" })
            Check(text.Contains(line + "\n"), "asset has " + line);
        Check(rules.Species.Select(s => s.animal).SequenceEqual(new[] { "mouse", "squirrel", "hedgehog" }), "three species");
        var market = new MarketRates(B.tradeValues, B.marketFee);

        // No bridge: nothing. Every slot draws from the animals that can come.
        Check(Board(1, 0).Slots.All(s => s.state == OrderState.Waiting), "no bridge, no orders");
        foreach (var pair in new[] { (bridge: 1, kinds: new[] { "mouse", "squirrel" }), (bridge: 3, kinds: new[] { "mouse", "squirrel", "hedgehog" }) })
        {
            var seen = new HashSet<string>();
            bool twice = false;
            for (int seed = 0; seed < 200; seed++)
            {
                var slots = Board(5, pair.bridge, seed).Slots;
                Check(slots.Count == 3 && slots.All(s => s.state == OrderState.Active), "three orders at once");
                foreach (var s in slots) seen.Add(s.animal);
                twice |= slots.Select(s => s.animal).Distinct().Count() < 3;
            }
            Check(seen.SetEquals(pair.kinds) && twice, "bridge " + pair.bridge + ": only unlocked animals, the same one may come twice");
        }
        var alone = B.GetOrderRules();
        alone.Species = new List<OrderSpecies> { new OrderSpecies("mouse", 1, ResourceType.Nuts), new OrderSpecies("squirrel", 2, ResourceType.Nuts) };
        var mice = OrderBoard.FromSave((IList<OrderSlot>)null, 3);
        mice.RefillAnimals(0, alone, 1, 1, t => 200, new Random(3));
        Check(mice.Slots.All(s => s.animal == "mouse"), "one kind unlocked: all three are mice");

        var hedgehog = new HashSet<ResourceType>();
        for (int level = 1; level <= 120; level++)
        {
            var slots = Board(level, 3, level).Slots;
            double limit = B.StorageCapacity(ResourceType.Wood, level);
            for (int i = 0; i < 3; i++)
            {
                OrderSlot o = slots[i];
                OrderRequirement pay = o.requirements.Single(), get = o.rewards.Single();
                double want = Math.Min(Math.Round(20 * (1 + 0.08 * (level - 1)) + 1e-9, MidpointRounding.AwayFromZero), limit);
                Check(pay.resource == ResourceType.Wood && pay.amount == want, "amount at level " + level + ": " + pay.amount);
                double value = market.Value(get.resource);
                Check(get.amount == Math.Max(1, Math.Floor(0.85 * want / value + 1e-9)), "reward at level " + level + ": " + get.amount);
                Check(get.amount * value <= 0.85 * pay.amount + 1e-9 || get.amount == 1, "worse than one to one, level " + level);
                Check(0.85 > 1 - B.marketFee && get.amount >= market.Received(pay.resource, get.resource, pay.amount), "not worse than the market, level " + level);
                Check(pay.amount <= limit && get.amount <= B.StorageCapacity(get.resource, level), "inside the store");
                Check(o.xpReward == Math.Round(10 * (1 + 0.05 * (level - 1)) + 1e-9, MidpointRounding.AwayFromZero), "xp at level " + level + ": " + o.xpReward);
                if (o.animal == "mouse") Check(get.resource == ResourceType.Nuts, "mouse gives nuts");
                if (o.animal == "squirrel") Check(get.resource == ResourceType.Nuts, "squirrel gives nuts");
                if (o.animal == "hedgehog") hedgehog.Add(get.resource);
            }
        }
        Check(hedgehog.SetEquals(new[] { ResourceType.Apples, ResourceType.Mushrooms, ResourceType.Carrots }), "the hedgehog gives all three");
        Check(Board(1, 1).Slots[0].rewards[0].amount == 3 && Board(1, 1).Slots[0].requirements[0].amount == 20, "20 wood for 3 acorns");
        Check(rules.Xp(1) == 10 && rules.Xp(3) == 11 && rules.Xp(5) == 12 && rules.Xp(10) == 15, "xp table");

        // Cut down to a small store.
        var small = OrderBoard.FromSave((IList<OrderSlot>)null, 3);
        small.RefillAnimals(0, rules, 50, 3, t => t == ResourceType.Wood ? 60 : 4, new Random(1));
        Check(small.Slots.All(s => s.requirements[0].amount == 60 && s.rewards[0].amount <= 4 && s.rewards[0].amount >= 1), "cut to the limit");

        // A future payment is one more entry.
        var more = B.GetOrderRules();
        more.Payments = new List<OrderPayment> { new OrderPayment { resource = ResourceType.Carrots, baseAmount = 8 } };
        var carrot = OrderBoard.FromSave((IList<OrderSlot>)null, 3);
        carrot.RefillAnimals(0, more, 1, 1, t => 200, new Random(1));
        Check(carrot.Slots[0].requirements[0].resource == ResourceType.Carrots && carrot.Slots[0].rewards[0].amount == 10, "another payment");

        // Delivering: what is missing, what does not fit.
        var board = Board(1, 1);
        ResourceWallet w = Store(1);
        w.Set(ResourceType.Wood, 19);
        Check(!board.TryDeliver(0, w, 1000, rules.Cooldown(1), out double xp, out string error) && error == "not enough resources", "19 wood is not enough");
        w.Set(ResourceType.Wood, 20);
        ResourceType paid = board.Slots[0].rewards[0].resource;
        w.Set(paid, 198);
        Check(!board.RewardFits(0, w) && !board.CanDeliver(0, w), "storage full");
        w.Set(paid, 197);
        Check(board.TryDeliver(0, w, 1000, rules.Cooldown(1), out xp, out error) && xp == 10 && w.Get(ResourceType.Wood) == 0 && w.Get(paid) == 200, "delivered");
        Check(board.Slots[0].state == OrderState.Waiting && board.Slots[0].waitEndUtc == 2200, "waits 20 minutes");
        Check(!board.RefillAnimals(2199, rules, 1, 1, t => 200, new Random(1)), "not before");
        Check(board.RefillAnimals(2200, rules, 1, 1, t => 200, new Random(1)) && board.Slots[0].state == OrderState.Active, "a new one after");
        Check(board.TrySkip(1, 3000, rules.Cooldown(1), out _) && board.Slots[1].waitEndUtc == 4200, "skip waits the same");

        // A long time away: each slot holds one order, orders that wait stay as they are.
        var before = board.ToSave();
        board.RefillAnimals(10000000, rules, 1, 1, t => 200, new Random(9));
        Check(board.Slots.Count == 3 && board.Slots.Count(s => s.state == OrderState.Active) == 3, "three slots");
        Check(board.Slots[0].rewards[0].amount == before[0].rewards[0].amount && board.Slots[0].requirements[0].amount == before[0].requirements[0].amount, "a waiting order stays");
        Check(!board.RefillAnimals(20000000, rules, 1, 1, t => 200, new Random(9)), "nothing more piles up");

        // The ad.
        var ad = Board(1, 1);
        Check(!ad.TryBoost(0, 1000, 0.5), "nothing to speed up");
        ad.TrySkip(0, 1000, 240, out _);
        Check(ad.TryBoost(0, 1040, 0.5) && ad.Slots[0].waitEndUtc == 1140, "half of the rest");
        Check(!ad.TryBoost(0, 1050, 0.5) && !ad.TryBoost(7, 0, 0.5), "once per waiting");
        ad.RefillAnimals(1140, rules, 1, 1, t => 200, new Random(1));
        Check(ad.Slots[0].state == OrderState.Active && !ad.Slots[0].boosted, "the new waiting can be sped up again");
    }

    static void Cooldowns()
    {
        AnimalOrderRules rules = B.GetOrderRules();
        Check(rules.Cooldown(1) == 1200, "level 1");
        Check(rules.Cooldown(3) == 3600, "level 3");
        Check(rules.Cooldown(6) == 7200, "level 6");
        Check(rules.Cooldown(12) == 14400, "level 12");
        Check(rules.Cooldown(50) == 14400 && rules.Cooldown(13) == 14400 && rules.Cooldown(11) == 13200, "the most: 4 hours");
    }

    static void Saves()
    {
        AnimalOrderRules rules = B.GetOrderRules();
        var board = Board(7, 3);
        board.TrySkip(1, 1000, rules.Cooldown(7), out _);
        board.TryBoost(1, 1000, 0.5);
        var data = new SaveData { beavers = new List<Beaver>(), orders = board.ToSave(), xp = 900 };
        string json = SaveCodec.ToJson(data);
        Check(json.Contains("\"version\": 14") && SaveCodec.TryParse(json, out SaveData back, out _) && SaveCodec.ToJson(back) == json, "orders saved");
        SaveCodec.TryParse(json, out back, out _);
        var loaded = OrderBoard.FromData(back, 3);
        Check(loaded.Slots[0].animal == board.Slots[0].animal && loaded.Slots[0].rewards[0].amount == board.Slots[0].rewards[0].amount && loaded.Slots[2].animal == board.Slots[2].animal, "same orders");
        Check(loaded.Slots[1].boosted && loaded.Slots[1].waitEndUtc == board.Slots[1].waitEndUtc, "waiting and the ad kept");

        // Version 8 with the old orders (also a long waiting): replaced by new ones, the xp stays.
        string old = "{ \"version\": 8, \"wood\": 50, \"lastSavedUtc\": 100, \"acorns\": 0, \"nuts\": 0, \"bridges\": [], \"apples\": 0, \"mushrooms\": 0, \"carrots\": 0, \"xp\": 321, \"orders\": ["
                     + "{ \"slot\": 0, \"templateId\": \"wood_150\", \"xpReward\": 40, \"state\": \"Active\", \"waitEndUtc\": 0, \"waitTotalSeconds\": 0, \"requirements\": [{ \"resource\": \"Wood\", \"amount\": 150 }] },"
                     + "{ \"slot\": 1, \"templateId\": \"\", \"xpReward\": 0, \"state\": \"Waiting\", \"waitEndUtc\": 99999, \"waitTotalSeconds\": 99000, \"requirements\": [] }"
                     + "], \"nextTripId\": 1, \"beavers\": [], \"trips\": [] }";
        Check(SaveCodec.TryParse(old, out SaveData eight, out string error) && eight.version == 8 && eight.xp == 321 && eight.wood == 50, "version 8 loads " + error);
        var fresh = OrderBoard.FromData(eight, 3);
        Check(fresh.Slots.Count == 3 && fresh.Slots.All(s => s.state == OrderState.Waiting && s.waitEndUtc == 0), "old orders are gone");
        Check(fresh.RefillAnimals(200, rules, 4, 1, t => 500, new Random(1)) && fresh.Slots.All(s => s.animal == "mouse" || s.animal == "squirrel"), "new ones at once");
        Check(!SaveCodec.TryParse(json.Replace("\"animal\": \"mouse\"", "\"animal\": 5"), out _, out _), "broken animal");
        Check(OrderBoard.FromData(null, 3).Slots.Count == 3, "no save");
    }

    const double Day = 86400, Noon = 20000 * Day + 43200;

    static bool RefillDaily(OrderBoard board, double now, int level, int bridge, int seed = 1, Func<ResourceType, double> limit = null) =>
        board.RefillDaily(now, B.GetOrderRules(), level, bridge, limit ?? (t => B.StorageCapacity(t, level)), new Random(seed));

    static OrderSlot DailyOf(OrderBoard board) => board.Slots.SingleOrDefault(s => s.daily);

    static OrderBoard Full(int level, int bridge, int seed = 1)
    {
        var board = OrderBoard.FromSave((IList<OrderSlot>)null, 3);
        board.RefillAnimals(0, B.GetOrderRules(), level, bridge, t => B.StorageCapacity(t, level), new Random(seed));
        return board;
    }

    static void Daily()
    {
        AnimalOrderRules rules = B.GetOrderRules();
        var market = new MarketRates(B.tradeValues, B.marketFee);
        var none = Full(1, 1);
        Check(!RefillDaily(none, Noon, 1, 0) && none.DailyDay == 0 && DailyOf(none) == null, "no bridge, no daily order");
        var alone = B.GetOrderRules();
        alone.Species = new List<OrderSpecies> { new OrderSpecies("mouse", 1, ResourceType.Nuts) };
        Check(!none.RefillDaily(Noon, alone, 1, 5, t => 200, new Random(1)) && none.Slots.Count == 3 && DailyOf(none) == null, "one kind: the slots stay usual");

        // amounts, rewards and xp at many levels, with two and three kinds
        var sizes = new HashSet<int>();
        foreach (int bridge in new[] { 1, 3 })
            for (int level = 1; level <= 60; level++)
            {
                var board = Full(level, bridge, level);
                Check(RefillDaily(board, Noon, level, bridge, level) && board.Slots.Count == 3, "a daily order in one of three slots");
                OrderSlot o = DailyOf(board);
                string[] animals = o.animal.Split('+');
                sizes.Add(animals.Length);
                Check(animals.Length >= 2 && animals.Distinct().Count() == animals.Length && (bridge >= 3 || !animals.Contains("hedgehog")), "two or more different animals");
                double want = Math.Min(Math.Round(120 * (1 + 0.08 * (level - 1)) + 1e-9, MidpointRounding.AwayFromZero), B.StorageCapacity(ResourceType.Wood, level));
                Check(o.requirements.Single().resource == ResourceType.Wood && o.requirements[0].amount == want, "wood at level " + level);
                // Animals with the same gift (mouse and squirrel: nuts) share one line.
                Check(o.rewards.Count >= 1 && o.rewards.Count <= animals.Length && o.rewards.Select(r => r.resource).Distinct().Count() == o.rewards.Count,
                      "one line for each gift");
                foreach (var r in o.rewards)
                {
                    double cap = B.StorageCapacity(r.resource, level);
                    double share = Math.Max(1, Math.Min(Math.Floor(0.85 * want / animals.Length / market.Value(r.resource) + 1e-9), cap));
                    Check(Enumerable.Range(1, animals.Length).Any(k => r.amount == Math.Max(1, Math.Min(k * share, Math.Floor(cap)))), "equal shares, rounded down");
                }
                Check(o.rewards.Sum(r => r.amount * market.Value(r.resource)) <= 0.85 * want + 1e-9, "worth at most 0.85 of the wood");
                Check(o.xpReward == 3 * rules.Xp(level), "three times the usual xp");
            }
        Check(sizes.SetEquals(new[] { 2, 3 }), "sometimes two, sometimes three");

        // cut to the store
        var small = Full(50, 3);
        RefillDaily(small, Noon, 50, 3, 1, t => t == ResourceType.Wood ? 60 : 2);
        Check(DailyOf(small).requirements[0].amount == 60 && DailyOf(small).rewards.All(r => r.amount >= 1 && r.amount <= 2), "cut to the limit");
        var tiny = Full(1, 1);
        RefillDaily(tiny, Noon, 1, 1, 1, t => t == ResourceType.Wood ? 1 : 200);
        Check(DailyOf(tiny).rewards.All(r => r.amount >= 1 && r.amount <= 2), "at least one of each gift");

        // a waiting slot is taken first: the one that would wait longest
        var waiting = Full(1, 1);
        waiting.TrySkip(0, (long)Noon, 1200, out _);
        waiting.TrySkip(2, (long)Noon, 3600, out _);
        var kept = waiting.Slots[1].requirements[0].amount;
        RefillDaily(waiting, Noon, 1, 1);
        Check(waiting.Slots[2].daily && waiting.Slots[2].state == OrderState.Active && waiting.Slots[0].state == OrderState.Waiting
              && !waiting.Slots[1].daily && waiting.Slots[1].requirements[0].amount == kept, "into the waiting slot, the others stay");
        // else any of the usual orders
        var places = new HashSet<int>();
        for (int seed = 0; seed < 100; seed++)
        {
            var active = Full(1, 1);
            RefillDaily(active, Noon, 1, 1, seed);
            Check(active.Slots.Count(s => s.daily) == 1 && active.Slots.All(s => s.state == OrderState.Active), "it replaces one order");
            places.Add(active.Slots.FindIndex(s => s.daily));
        }
        Check(places.SetEquals(new[] { 0, 1, 2 }), "a random one");

        // once a day, over midnight UTC
        var day = Full(1, 1);
        RefillDaily(day, Noon, 1, 1);
        int at = day.Slots.FindIndex(s => s.daily);
        Check(!RefillDaily(day, Noon + 100, 1, 1), "once");
        day.RefillAnimals((long)Noon + 40000, rules, 1, 1, t => 200, new Random(2));
        Check(day.Slots[at].daily, "it stays the whole day");
        var w = Store(1);
        w.Set(ResourceType.Wood, 119);
        Check(!day.CanDeliver(at, w), "not enough wood");
        w.Set(ResourceType.Wood, 120);
        w.Set(day.Slots[at].rewards[0].resource, 200);
        Check(!day.TryDeliver(at, w, (long)Noon, 1200, out _, out string error) && error == "storage full" && w.Get(ResourceType.Wood) == 120, "storage full");
        w.Set(day.Slots[at].rewards[0].resource, 0);
        Check(day.TryDeliver(at, w, (long)Noon, 1200, out double xp, out _) && xp == 30 && w.Get(ResourceType.Wood) == 0, "delivered");
        Check(!day.Slots[at].daily && day.Slots[at].state == OrderState.Waiting && day.Slots[at].waitEndUtc == (long)Noon + 1200, "a usual waiting");
        Check(!RefillDaily(day, 20000 * Day + Day - 1, 1, 1), "no second one before midnight");
        day.RefillAnimals((long)Noon + 1200, rules, 1, 1, t => 200, new Random(3));
        Check(day.Slots[at].state == OrderState.Active && !day.Slots[at].daily, "then a usual order");
        Check(RefillDaily(day, 20001 * Day, 1, 1) && DailyOf(day) != null, "a new one at midnight UTC");
        at = day.Slots.FindIndex(s => s.daily);
        Check(day.TrySkip(at, (long)(20001 * Day), 1200, out _) && !day.Slots[at].daily && !RefillDaily(day, 20001 * Day + 80000, 1, 1), "a skip does not bring it back");
        Check(day.TryBoost(at, 20001 * Day, 0.5), "the waiting may be shortened by an ad");
        Check(!RefillDaily(day, 20000 * Day, 1, 1), "an earlier day gives nothing");
        day.Delay(100000);
        Check(day.DailyDay == 20001, "an absence does not move the day");

        // an undelivered one is replaced in its own slot, even if another slot waits
        RefillDaily(day, 20005 * Day, 1, 1);
        at = day.Slots.FindIndex(s => s.daily);
        day.TrySkip((at + 1) % 3, (long)(20005 * Day), 1200, out _);
        Check(RefillDaily(day, 20006 * Day, 1, 1, 7) && day.Slots.FindIndex(s => s.daily) == at && day.Slots.Count(s => s.daily) == 1, "replaced in the same slot");

        // saved and loaded
        var data = new SaveData { beavers = new List<Beaver>() };
        day.WriteTo(data);
        string json = SaveCodec.ToJson(data);
        Check(SaveCodec.TryParse(json, out SaveData back, out string parse) && SaveCodec.ToJson(back) == json && back.daily == null, "saved " + parse);
        var loaded = OrderBoard.FromData(back, 3);
        Check(loaded.DailyDay == 20006 && loaded.Slots.Count == 3 && loaded.Slots[at].daily && loaded.Slots[at].animal == day.Slots[at].animal
              && loaded.Slots[at].rewards.Count == day.Slots[at].rewards.Count && !RefillDaily(loaded, 20006 * Day + 5, 1, 1), "same orders after loading");
        foreach (int version in new[] { 9, 10 })
        {
            back.version = version;
            var old = OrderBoard.FromData(back, 3);
            Check(old.Slots.Count == 3 && old.DailyDay == 0 && old.Slots.All(s => !s.daily && s.state == OrderState.Waiting && s.waitEndUtc == 0), "orders of version " + version + " are replaced");
        }
        Check(!SaveCodec.TryParse(json.Replace("\"daily\": true", "\"daily\": 1"), out _, out _), "broken daily mark");
        Check(!SaveCodec.TryParse(json.Replace("\"dailyDay\": 20006", "\"dailyDay\": -1"), out _, out _), "broken day");
        FourSlots();
    }

    // A save of version 11: three slots and the daily order as a fourth one.
    static void FourSlots()
    {
        Func<int, string, string, string> order = (slot, animal, state) =>
            "{ \"slot\": " + slot + ", \"templateId\": \"\", \"animal\": \"" + animal + "\", \"xpReward\": 10, \"state\": \"" + state + "\", \"waitEndUtc\": "
            + (state == "Waiting" ? "5000" : "0") + ", \"waitTotalSeconds\": " + (state == "Waiting" ? "1200" : "0") + ", \"requirements\": ["
            + (state == "Waiting" ? "" : "{ \"resource\": \"Wood\", \"amount\": " + (slot < 0 ? 120 : 20) + " }") + "] }";
        Func<string, string> save = middle =>
            "{ \"version\": 11, \"wood\": 50, \"lastSavedUtc\": 100, \"acorns\": 0, \"nuts\": 0, \"bridges\": [], \"apples\": 0, \"mushrooms\": 0, \"carrots\": 0, \"xp\": 321, \"orders\": ["
            + order(0, "mouse", "Active") + "," + order(1, "squirrel", middle) + "," + order(2, "mouse", "Active")
            + "], \"dailyDay\": 20000, \"daily\": " + order(-1, "mouse+squirrel", "Active") + ", \"nextTripId\": 1, \"beavers\": [], \"trips\": [] }";

        Check(SaveCodec.TryParse(save("Waiting"), out SaveData a, out string error) && a.daily != null, "version 11 loads " + error);
        var board = OrderBoard.FromData(a, 3);
        Check(board.Slots.Count == 3 && board.Slots[1].daily && board.Slots[1].animal == "mouse+squirrel" && board.Slots[1].requirements[0].amount == 120
              && board.DailyDay == 20000, "the fourth slot moves into the waiting one");
        Check(SaveCodec.TryParse(save("Active"), out SaveData b, out _), "all busy loads");
        board = OrderBoard.FromData(b, 3);
        Check(board.Slots.Count == 3 && board.Slots.All(s => !s.daily && s.state == OrderState.Active) && board.DailyDay == 0, "no free slot: three usual orders");
        Check(RefillDaily(board, Noon, 1, 1) && board.Slots.Count(s => s.daily) == 1, "and a new daily one today");
        var data = new SaveData { beavers = new List<Beaver>() };
        board.WriteTo(data);
        Check(SaveCodec.TryParse(SaveCodec.ToJson(data), out SaveData again, out _) && again.version == 14 && again.orders.Count == 3 && again.daily == null, "written with three");
        Check(OrderBoard.FromData(new SaveData { version = 12, orders = a.orders.Concat(a.orders).ToList() }, 3).Slots.Count == 3, "never more than three");
    }

    // The red number against what the window shows with an enabled "Deliver" button.
    static void Badge()
    {
        AnimalOrderRules rules = B.GetOrderRules();
        var random = new Random(5);
        var seen = new HashSet<int>();
        for (int i = 0; i < 3000; i++)
        {
            int level = 1 + random.Next(12), bridge = random.Next(4);
            var board = OrderBoard.FromSave((IList<OrderSlot>)null, 3);
            board.RefillAnimals((long)Noon, rules, level, bridge, t => B.StorageCapacity(t, level), random);
            if (random.Next(2) == 0) RefillDaily(board, Noon, level, bridge, i);
            for (int k = 0; k < 3; k++)
                if (random.Next(4) == 0) board.TrySkip(k, (long)Noon, rules.Cooldown(level), out _);
            var w = Store(level);
            for (int r = 0; r < ResourceWallet.TypeCount; r++)
            {
                var type = (ResourceType)r;
                int how = random.Next(4);
                w.Set(type, how == 0 ? 0 : how == 1 ? random.Next(200) : how == 2 ? B.StorageCapacity(type, level) : 30);
            }
            List<int> shown = board.Shown(bridge);
            int deliverable = shown.Count(k => board.CanDeliver(k, w));
            int badge = bridge < 1 ? 0 : board.ReadyCount(w);
            Check(badge == deliverable, "badge " + badge + " window " + deliverable);
            Check(board.Slots.Count == 3 && (bridge >= 1 ? shown.Count == 3 : shown.Count == 0), "always three");
            seen.Add(badge);
        }
        Check(new[] { 0, 1, 2, 3 }.All(seen.Contains), "states with 0 to 3 ready: " + string.Join(",", seen));
    }

    static void Window()
    {
        Check(B.orderSlots == 3, "three slots");
        float w = OrderLayout.CardWidth(3);
        Check(w == 352 && OrderLayout.CardX(1, 3) == 0 && OrderLayout.CardX(0, 3) == -OrderLayout.CardX(2, 3)
              && OrderLayout.CardX(2, 3) - OrderLayout.CardX(1, 3) - w == OrderLayout.CardGap, "equal gaps");
        Check(OrderLayout.CardX(2, 3) + w / 2 <= OrderLayout.PanelWidth / 2 - AdLayout.WindowFrame, "cards inside the window");
        Check(OrderLayout.WaitTop <= AdLayout.CardHeight / 2 && OrderLayout.WaitTop - OrderLayout.WaitHeight >= AdLayout.CardButtonY + AdLayout.CardButtonHeight / 2,
              "the waiting line stays above the ad button");
        // two lines of the longest waiting text fit at the normal size
        Check(AdLayout.Lines(Texts.Get("orders.wait", TimeFormatter.Format(14399)), w - 70, 36) == 2
              && 2 * WorldLabel.Line * 36 <= OrderLayout.WaitHeight, "wraps into a second line");

        // on the screens, with the safe area of a phone with a notch, with and without the dev panel
        foreach (var screen in new[] { (w: 1920, h: 1080, side: 0, bottom: 0), (w: 2688, h: 1242, side: 132, bottom: 63), (w: 1280, h: 720, side: 0, bottom: 0), (w: 2048, h: 1536, side: 0, bottom: 40) })
            foreach (float taken in new[] { 0f, 320f })
            {
                float unit = Readability.UiScale(screen.w, screen.h), right = screen.w * 0.5f / unit;
                var safe = new ScreenBox((screen.side - screen.w * 0.5f) / unit, (screen.bottom - screen.h * 0.5f) / unit,
                                         (screen.w - 2 * screen.side) / unit, (screen.h - screen.bottom) / unit);
                ScreenBox p = OrderLayout.Place(safe, right, taken, out float scale);
                Check(p.Inside(safe) && p.XMax <= right - taken + 0.01f && scale > 0.75f && scale <= 1f, "on " + screen.w + " taken " + taken + ": " + p.X + " " + p.Width + " " + scale);
                if (taken == 0f && screen.side == 0 && scale == 1f) Check(Math.Abs(p.X + p.Width / 2) < 0.01f, "in the middle");
            }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        Check(DevFold.IsOpen(0) && DevFold.Taken(0) == 320, "dev panel open at first");
        Check(DevFold.Taken(0, 466f) == 466 && DevFold.Taken(1, 466f) == 0, "the dev panel takes the width it has");
        DevPanelTests();
        Check(DevFold.Toggle(0) == 1 && !DevFold.IsOpen(1) && DevFold.Taken(1) == 0, "folded");
        Check(DevFold.Toggle(1) == 0, "and open again");
#endif
        Check(OrderLayout.RightTaken == 0, "nothing taken without the dev panel");
    }

    static void AdNotes()
    {
        Check(RewardedAds.NoteKey(true, true) == null && RewardedAds.NoteKey(false, true) == null, "an ad: no note");
        Check(Texts.Get(RewardedAds.NoteKey(false, false)) == "No ad available. Check your internet connection.", "offline");
        Check(Texts.Get(RewardedAds.NoteKey(true, false)) == "No ad available right now. Try again later.", "no ad");
    }

    // For the report: a usual and a daily order at some player levels.
    static void Table()
    {
        AnimalOrderRules rules = B.GetOrderRules();
        foreach (int level in new[] { 1, 3, 6, 12 })
        {
            double limit = B.StorageCapacity(ResourceType.Wood, level);
            double amount = rules.Amount(rules.Payments[0], level, limit), daily = rules.DailyWood(level, limit);
            Console.WriteLine("TABLE level " + level + " cooldown " + rules.Cooldown(level) + " wood " + amount
                              + " acorns " + rules.Reward(ResourceType.Wood, amount, ResourceType.Nuts, limit) + " xp " + rules.Xp(level)
                              + " | daily wood " + daily + " nuts " + rules.DailyReward(daily, 2, ResourceType.Nuts, limit)
                              + " apples " + rules.DailyReward(daily, 2, ResourceType.Apples, limit)
                              + " | three " + rules.DailyReward(daily, 3, ResourceType.Nuts, limit) + "/" + rules.DailyReward(daily, 3, ResourceType.Nuts, limit) + "/" + rules.DailyReward(daily, 3, ResourceType.Apples, limit)
                              + " xp " + rules.DailyXp(level));
        }
    }

    static void AdButtons()
    {
        var green = RewardedAds.Button(true, true, true);
        Check(green.Enabled && green.NoteKey == null, "an ad: green, no text");
        var offline = RewardedAds.Button(true, false, false);
        Check(!offline.Enabled && offline.NoteKey == "ad.offline", "no internet: gray with the reason at once");
        var none = RewardedAds.Button(true, true, false);
        Check(!none.Enabled && none.NoteKey == "ad.later", "no ad: gray with the other reason");
        foreach (bool online in new[] { true, false })
            foreach (bool available in new[] { true, false })
            {
                var used = RewardedAds.Button(false, online, available);
                Check(!used.Enabled && used.NoteKey == null, "nothing to speed up: gray, no text");
            }
        RewardedAds.NetworkUp = () => false;
        Check(!RewardedAds.Online && RewardedAds.Button(true).NoteKey == "ad.offline", "a lost network shows at once");
        RewardedAds.NetworkUp = null;
        Check(RewardedAds.Online && RewardedAds.Button(true).NoteKey == "ad.later", "network back");

        // The text stays in the frame on every screen, never under the smallest text of the game.
        int min = Readability.MinCanvasSize(22f);
        string[] notes = { Texts.Get("ad.offline"), Texts.Get("ad.later") };
        foreach (var screen in new[] { (w: 1920, h: 1080), (w: 2688, h: 1242), (w: 1280, h: 720) })
        {
            float scale = Readability.UiScale(screen.w, screen.h);
            foreach (string note in notes)
            {
                foreach (float card in new[] { OrderLayout.CardWidth(3) })
                {
                    ScreenBox box = AdLayout.CardNote(card), inner = AdLayout.CardInner(card);
                    int size = AdLayout.FitSize(note, box, AdLayout.CardNoteSize, min);
                    Check(size >= min && AdLayout.Lines(note, box.Width, size) * WorldLabel.Line * size * scale <= box.Height * scale,
                          "card " + card + " on " + screen.w + ": size " + size);
                    Check(box.Inside(inner) && box.YMax <= AdLayout.CardButtonY - AdLayout.CardButtonHeight * 0.5f, "under the button, in the card");
                }
                int window = AdLayout.FitSize(note, AdLayout.WindowNote, AdLayout.WindowNoteSize, min);
                Check(window >= min, "window on " + screen.w + ": size " + window);
            }
            // The order panel and the window fit on the screen.
            Check(OrderLayout.PanelWidth * scale <= screen.w + 0.5f && AdLayout.WindowHeight * scale <= screen.h, "panel on screen " + screen.w);
        }
        Check(AdLayout.WindowNote.Inside(AdLayout.WindowInner) && AdLayout.WindowNote.YMax <= AdLayout.WindowButtonY - AdLayout.WindowButtonHeight * 0.5f, "under the button, in the window");
        Check(AdLayout.FitSize(notes[0], new ScreenBox(0, 0, 100, 20), 24, min) == 0, "too small a box is noticed");
        Check(AdLayout.Lines("internet", 40, 18) == 0 && AdLayout.Lines("aa bb", 100, 10) == 1 && AdLayout.Lines("aa bb", 20, 10) == 2, "wrapping");
    }

    static void Repeats(string asset)
    {
        AnimalOrderRules rules = B.GetOrderRules();
        Check(rules.RepeatWeight == 0.25 && File.ReadAllText(asset).Contains("  orderRepeatWeight: 0.25"), "the weight");
        var random = new Random(11);
        var same = new Dictionary<int, int>();
        foreach (int bridge in new[] { 1, 3 })
        {
            int alike = 0, mice = 0;
            for (int i = 0; i < 10000; i++)
            {
                var board = OrderBoard.FromSave((IList<OrderSlot>)null, 3);
                board.RefillAnimals(0, rules, 5, bridge, t => 500, random);
                if (board.Slots.Select(s => s.animal).Distinct().Count() == 1) alike++;
                mice += board.Slots.Count(s => s.animal == "mouse");
            }
            same[bridge] = alike;
            Check(Math.Abs(mice / 30000.0 - (bridge == 1 ? 0.5 : 1.0 / 3)) < 0.02, "no kind is favoured");
            Console.WriteLine("REPEAT bridge " + bridge + " three alike " + alike + " of 10000");
        }
        // two kinds: 0.2 * 0.2 = 4 % (25 % without the weight)
        Check(same[1] > 250 && same[1] < 550, "two kinds: three alike " + same[1]);
        Check(same[3] < 300, "three kinds: three alike " + same[3]);

        var alone = B.GetOrderRules();
        alone.Species = new List<OrderSpecies> { new OrderSpecies("mouse", 1, ResourceType.Nuts) };
        alone.RepeatWeight = 0;
        var mouse = OrderBoard.FromSave((IList<OrderSlot>)null, 3);
        mouse.RefillAnimals(0, alone, 1, 1, t => 200, random);
        Check(mouse.Slots.All(s => s.animal == "mouse"), "one kind repeats without limit");
    }

    static void NewDay()
    {
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        var mono = new FakeMonotonic();
        var clock = new TrustedClock(mono, () => Noon);
        clock.ApplyServer(Noon);
        long day = OrderBoard.DayOf(clock.Now());
        clock.DevNewDay();
        Check(OrderBoard.DayOf(clock.Now()) == day + 1 && clock.Now() == (day + 1) * Day + 1 && clock.Confirmed, "new day: just after midnight UTC");
        var board = Full(1, 1);
        RefillDaily(board, Noon, 1, 1);
        board.TrySkip(board.Slots.FindIndex(s => s.daily), (long)Noon, 1200, out _);
        Check(RefillDaily(board, clock.Now(), 1, 1) && DailyOf(board) != null, "a new daily order");
        clock.DevNewDay();
        Check(OrderBoard.DayOf(clock.Now()) == day + 2, "again");
#endif
    }

    class FakeMonotonic : IMonotonicClock
    {
        public double Seconds => 100;
        public string BootId => "boot";
    }
}
