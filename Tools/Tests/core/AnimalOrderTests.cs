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
        string text = File.ReadAllText(asset).Replace("\r\n", "\n");
        foreach (string line in new[] { "  orderSlots: 3", "  - animal: mouse\n    bridgeLevel: 1\n    gives: 01000000", "  - animal: squirrel\n    bridgeLevel: 1\n    gives: 02000000",
                                        "  - animal: hedgehog\n    bridgeLevel: 3\n    gives: 030000000400000005000000", "  orderPayments:\n  - resource: 0\n    baseAmount: 20",
                                        "  orderRewardFactor: 0.85", "  orderAmountPerLevel: 0.08", "  orderXpBase: 10", "  orderXpPerLevel: 0.05",
                                        "  orderCooldownSeconds: 240", "  orderCooldownPerLevel: 20", "  orderCooldownMax: 900" })
            Check(text.Contains(line + "\n"), "asset has " + line);
        Check(rules.Species.Select(s => s.animal).SequenceEqual(new[] { "mouse", "squirrel", "hedgehog" }), "three species");
        var market = new MarketRates(B.tradeValues, B.marketFee);

        // No bridge: nothing. Levels 1 and 2: mouse and squirrel. From 3 the hedgehog.
        Check(Board(1, 0).Slots.All(s => s.state == OrderState.Waiting), "no bridge, no orders");
        for (int bridge = 1; bridge <= 5; bridge++)
        {
            var slots = Board(5, bridge).Slots;
            Check(slots[0].animal == "mouse" && slots[1].animal == "squirrel", "mouse and squirrel at bridge " + bridge);
            Check((slots[2].state == OrderState.Active) == (bridge >= 3), "hedgehog from bridge 3, now " + bridge);
        }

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
                if (i == 0) Check(get.resource == ResourceType.Acorns, "mouse gives acorns");
                if (i == 1) Check(get.resource == ResourceType.Nuts, "squirrel gives nuts");
                if (i == 2) hedgehog.Add(get.resource);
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
        w.Set(ResourceType.Acorns, 198);
        Check(!board.RewardFits(0, w) && !board.CanDeliver(0, w), "storage full");
        w.Set(ResourceType.Acorns, 197);
        Check(board.TryDeliver(0, w, 1000, rules.Cooldown(1), out xp, out error) && xp == 10 && w.Get(ResourceType.Wood) == 0 && w.Get(ResourceType.Acorns) == 200, "delivered");
        Check(board.Slots[0].state == OrderState.Waiting && board.Slots[0].waitEndUtc == 1240, "waits 4 minutes");
        Check(!board.RefillAnimals(1239, rules, 1, 1, t => 200, new Random(1)), "not before");
        Check(board.RefillAnimals(1240, rules, 1, 1, t => 200, new Random(1)) && board.Slots[0].state == OrderState.Active, "a new one after");
        Check(board.TrySkip(1, 2000, rules.Cooldown(1), out _) && board.Slots[1].waitEndUtc == 2240, "skip waits the same");

        // A long time away: each slot holds one order, orders that wait stay as they are.
        var before = board.ToSave();
        board.RefillAnimals(10000000, rules, 1, 1, t => 200, new Random(9));
        Check(board.Slots.Count == 3 && board.Slots.Count(s => s.state == OrderState.Active) == 2, "one order per animal");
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
        Check(rules.Cooldown(1) == 240, "level 1");
        Check(rules.Cooldown(5) == 320, "level 5");
        Check(rules.Cooldown(20) == 620, "level 20");
        Check(rules.Cooldown(100) == 900, "level 100");
        Check(rules.Cooldown(34) == 900 && rules.Cooldown(33) == 880, "the most");
    }

    static void Saves()
    {
        AnimalOrderRules rules = B.GetOrderRules();
        var board = Board(7, 3);
        board.TrySkip(1, 1000, rules.Cooldown(7), out _);
        board.TryBoost(1, 1000, 0.5);
        var data = new SaveData { beavers = new List<Beaver>(), orders = board.ToSave(), xp = 900 };
        string json = SaveCodec.ToJson(data);
        Check(json.Contains("\"version\": 10") && SaveCodec.TryParse(json, out SaveData back, out _) && SaveCodec.ToJson(back) == json, "orders saved");
        SaveCodec.TryParse(json, out back, out _);
        var loaded = OrderBoard.FromData(back, 3);
        Check(loaded.Slots[0].animal == "mouse" && loaded.Slots[0].rewards[0].amount == board.Slots[0].rewards[0].amount && loaded.Slots[2].animal == "hedgehog", "same orders");
        Check(loaded.Slots[1].boosted && loaded.Slots[1].waitEndUtc == board.Slots[1].waitEndUtc, "waiting and the ad kept");

        // Version 8 with the old orders (also a long waiting): replaced by new ones, the xp stays.
        string old = "{ \"version\": 8, \"wood\": 50, \"lastSavedUtc\": 100, \"acorns\": 0, \"nuts\": 0, \"bridges\": [], \"apples\": 0, \"mushrooms\": 0, \"carrots\": 0, \"xp\": 321, \"orders\": ["
                     + "{ \"slot\": 0, \"templateId\": \"wood_150\", \"xpReward\": 40, \"state\": \"Active\", \"waitEndUtc\": 0, \"waitTotalSeconds\": 0, \"requirements\": [{ \"resource\": \"Wood\", \"amount\": 150 }] },"
                     + "{ \"slot\": 1, \"templateId\": \"\", \"xpReward\": 0, \"state\": \"Waiting\", \"waitEndUtc\": 99999, \"waitTotalSeconds\": 99000, \"requirements\": [] }"
                     + "], \"nextTripId\": 1, \"beavers\": [], \"trips\": [] }";
        Check(SaveCodec.TryParse(old, out SaveData eight, out string error) && eight.version == 8 && eight.xp == 321 && eight.wood == 50, "version 8 loads " + error);
        var fresh = OrderBoard.FromData(eight, 3);
        Check(fresh.Slots.Count == 3 && fresh.Slots.All(s => s.state == OrderState.Waiting && s.waitEndUtc == 0), "old orders are gone");
        Check(fresh.RefillAnimals(200, rules, 4, 1, t => 500, new Random(1)) && fresh.Slots[0].animal == "mouse" && fresh.Slots[1].animal == "squirrel", "new ones at once");
        Check(!SaveCodec.TryParse(json.Replace("\"animal\": \"mouse\"", "\"animal\": 5"), out _, out _), "broken animal");
        Check(OrderBoard.FromData(null, 3).Slots.Count == 3, "no save");
    }

    // For the report: what the mouse and the hedgehog ask at some player levels.
    static void Table()
    {
        AnimalOrderRules rules = B.GetOrderRules();
        foreach (int level in new[] { 1, 3, 5, 10 })
        {
            double limit = B.StorageCapacity(ResourceType.Wood, level);
            double amount = rules.Amount(rules.Payments[0], level, limit);
            Console.WriteLine("TABLE level " + level + " cooldown " + rules.Cooldown(level) + " wood " + amount
                              + " acorns " + rules.Reward(ResourceType.Wood, amount, ResourceType.Acorns, limit)
                              + " apples " + rules.Reward(ResourceType.Wood, amount, ResourceType.Apples, limit) + " xp " + rules.Xp(level));
        }
    }
}
