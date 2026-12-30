using System;
using System.Collections.Generic;
using System.Linq;
using BeaverTown;

// The storage limit, "nothing is lost" at every source, the lower tolls and saves over the limit.
static class StorageTests
{
    public static int checks, failed;

    static readonly GameBalanceData B = new GameBalanceData(); // the real numbers, with the lower tolls

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failed++; Console.WriteLine("FAIL: " + what); }
    }

    // A store whose limit follows this player level.
    static ResourceWallet Store(int level)
    {
        var w = new ResourceWallet();
        w.CapacityProvider = t => B.StorageCapacity(t, level);
        return w;
    }

    // Every bridge level can be saved up for at the player level it asks for (levels = the ones of the asset).
    public static void BridgeLevels(IList<BridgeLevel> levels)
    {
        Func<ResourceType, int, double> limit = B.StorageCapacity;
        // The first player level whose store holds the wood of each bridge level.
        int[] required = levels.Select(l => Enumerable.Range(1, 100).First(p => limit(ResourceType.Wood, p) >= l.woodCost)).ToArray();
        Check(required.SequenceEqual(new[] { 1, 1, 1, 4, 11 }), "store needed at player level " + string.Join(" ", required));
        Console.WriteLine("bridge levels: the store holds the wood from player level " + string.Join(" ", required));

        // Nothing but the wood (and the time) stands in the way: level 5 is built at any player level.
        var bridge = new BridgeData { level = 4 };
        var wallet = new ResourceWallet();
        wallet.Set(ResourceType.Wood, 1200);
        Check(BridgeLogic.TryStartBuild(bridge, wallet, TripLogic.CreateNew(5, 10), levels, 1, 1000, out string error, 1.0, 1),
              "level 5 without a player level: " + error);
        Check(BridgeLogic.StorageTooSmall(500, 200, 100), "storage too small");
        Discard();
        Check(!BridgeLogic.StorageTooSmall(500, 500, 100) && !BridgeLogic.StorageTooSmall(500, 200, 600), "big enough, or saved up already");
        Check(Texts.Get("storage.tooSmall", "500") == "Storage too small (need 500)", "window texts");
    }

    public static void Run()
    {
        Capacity();
        Tolls();
        Income();
        Trips();
        Market();
        Orders();
        Saves();
    }

    static void Capacity()
    {
        for (int level = 1; level <= 30; level++)
            foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
                Check(B.StorageCapacity(type, level) == 200 + 100 * (level - 1), "capacity of " + type + " at level " + level);
        Check(B.StorageCapacity(ResourceType.Wood, 0) == 200, "no level below 1");
        Check(B.storageBuildingMultiplier == 1 && B.storageOverrides.Count == 0, "no building, no overrides");

        var own = new List<StorageOverride> { new StorageOverride { resource = ResourceType.Nuts, storageBase = 50, storagePerLevel = 10 } };
        Check(StorageRules.Capacity(ResourceType.Nuts, 3, 200, 100, own) == 70, "override of one resource");
        Check(StorageRules.Capacity(ResourceType.Wood, 3, 200, 100, own) == 400, "the others keep the common numbers");
        Check(StorageRules.Capacity(ResourceType.Wood, 2, 200, 100, null, 1.5) == 450, "building multiplier");

        ResourceWallet w = Store(1);
        Check(w.Free(ResourceType.Wood) == 200 && !w.IsFull(ResourceType.Wood), "empty store");
        Check(w.AddUpToLimit(ResourceType.Wood, 250) == 200 && w.Get(ResourceType.Wood) == 200 && w.IsFull(ResourceType.Wood), "only what fits");
        Check(w.AddUpToLimit(ResourceType.Wood, 1) == 0 && w.Free(ResourceType.Wood) == 0, "nothing more");
        var plain = new ResourceWallet();
        Check(double.IsPositiveInfinity(plain.Free(ResourceType.Wood)) && !plain.IsFull(ResourceType.Wood), "no provider = no limit");

        // 2e: the debug button keeps the limit
        ResourceWallet debug = Store(1);
        debug.Set(ResourceType.Apples, 150);
        debug.Set(ResourceType.Nuts, 900);
        debug.AddToAll(500);
        Check(debug.Get(ResourceType.Apples) == 200 && debug.Get(ResourceType.Wood) == 200 && debug.Get(ResourceType.Carrots) == 200, "+500 fills up to the limit");
        Check(debug.Get(ResourceType.Nuts) == 900, "+500 cuts nothing");

        // parts of one piece add up to whole ones
        ResourceWallet parts = Store(1);
        for (int i = 0; i < 2000; i++) parts.AddUpToLimit(ResourceType.Apples, 0.1);
        Check(parts.Get(ResourceType.Apples) == 200 && parts.IsFull(ResourceType.Apples), "0.1 two thousand times is 200");
    }

    static double[] Room(ResourceWallet w)
    {
        var room = new double[ResourceWallet.TypeCount];
        for (int i = 0; i < room.Length; i++) room[i] = w.Free((ResourceType)i);
        return room;
    }

    // 2a
    static void Tolls()
    {
        IList<BridgeLevel> levels = BridgeDefaults.Levels();
        foreach (BridgeLevel l in levels)
            foreach (BridgeGuest g in l.guests)
                if (g.animal == "mouse") g.resource = ResourceType.Apples;
        TollAnimal[] small = BridgeLogic.Animals(levels[0]);
        Check(small[0].Pays[0].Amount == 0.6 && BridgeLogic.Animals(levels[4])[2].Pays[1].Amount == 0.4, "tollPerCrossing multiplies every good");

        ResourceWallet w = Store(1);
        w.Set(ResourceType.Apples, 200); // full: the mouse stays away
        var bridge = new BridgeData { level = 1 };
        CrossingResult r = BridgeLogic.Apply(bridge, 20 * 10, 20, 8, small, Room(w));
        Check(r.Total == 10 && bridge.crossings == 10 && bridge.lastCrossingUtc == 200, "the turns go on");
        Check(r.AnimalCounts[0] == 0 && r.AnimalCounts[1] == 5, "no mouse, the squirrel in its own turns only");
        Check(r.Amounts[(int)ResourceType.Apples] == 0 && r.Amounts[(int)ResourceType.Nuts] == 3, "nuts paid, no apples");
        Check(small[r.FirstAnimal].Name == "squirrel", "the first that really came");

        // live, one crossing: nothing comes in the mouse's turn
        var one = new BridgeData { level = 1 };
        BridgeAdvance a = BridgeLogic.Advance(one, 20, levels, 8, TripLogic.CreateNew(5, 10), Room(w));
        Check(a.Total == 1 && a.Animal == "" && a.Amounts.Sum() == 0, "the mouse does not appear");
        a = BridgeLogic.Advance(one, 40, levels, 8, TripLogic.CreateNew(5, 10), Room(w));
        Check(a.Total == 1 && a.Animal == "squirrel" && a.Amounts[(int)ResourceType.Nuts] == 0.6, "the squirrel does");

        // room made later: nothing is made up for the missed turns
        w.TrySpend(ResourceType.Apples, 100);
        a = BridgeLogic.Advance(one, 60, levels, 8, TripLogic.CreateNew(5, 10), Room(w));
        Check(a.Total == 1 && a.Animal == "mouse" && a.Amounts[(int)ResourceType.Apples] == 0.6, "one crossing, no catching up");

        // offline: up to the limit, never over it, and it ends quickly
        ResourceWallet off = Store(1);
        off.Set(ResourceType.Apples, 199);
        var away = new BridgeData { level = 1 };
        double[] room = Room(off);
        a = BridgeLogic.Advance(away, 100 * 3600, levels, 8, TripLogic.CreateNew(5, 10), room);
        Check(a.Amounts[(int)ResourceType.Apples] == 1 && a.Amounts[(int)ResourceType.Nuts] == 200, "offline fills, no more");
        Check(a.Total == 18000 && away.lastCrossingUtc == 100 * 3600, "offline time is used up");
        Check(room[(int)ResourceType.Apples] == 0 && room[(int)ResourceType.Nuts] == 0, "room used up");

        // two bridges share the room
        double[] shared = Room(Store(1));
        var first = new BridgeData { level = 1 };
        var second = new BridgeData { level = 1 };
        double total = BridgeLogic.Advance(first, 3600 * 8, levels, 8, TripLogic.CreateNew(5, 10), shared).Amounts[(int)ResourceType.Apples]
                     + BridgeLogic.Advance(second, 3600 * 8, levels, 8, TripLogic.CreateNew(5, 10), shared).Amounts[(int)ResourceType.Apples];
        Check(total == 200, "two bridges together never over the limit");

        // the hedgehog pays two things: one of them full keeps it away, the hare still comes
        TollAnimal[] big = BridgeLogic.Animals(levels[2]);
        ResourceWallet h = Store(3);
        h.Set(ResourceType.Apples, 400);
        r = BridgeLogic.Apply(new BridgeData { level = 3 }, 15 * 40, 15, 8, big, Room(h));
        Check(r.AnimalCounts[2] == 0 && r.Amounts[(int)ResourceType.Mushrooms] == 0 && r.AnimalCounts[3] == 10, "hedgehog stays away, hare comes");

        // everything full: nobody
        ResourceWallet full = Store(1);
        full.AddToAll(1000);
        r = BridgeLogic.Apply(new BridgeData { level = 1 }, 3600, 20, 8, small, Room(full));
        Check(r.AnimalCounts.Sum() == 0 && r.Amounts.Sum() == 0 && r.Total == 180, "nobody when all is full");

        // no limit given = as before
        r = BridgeLogic.Apply(new BridgeData { level = 1 }, 200, 20, 8, small, Room(new ResourceWallet()));
        Check(r.AnimalCounts[0] == 5 && r.AnimalCounts[1] == 5, "no limit, everybody");
    }

    // The table of the report: income per hour of one bridge, before and after.
    static void Income()
    {
        IList<BridgeLevel> levels = B.GetBridgeLevels();
        double[] wanted = { 108, 120, 132, 141, 150 };
        double[] before = { 180, 240, 300, 300, 375 };
        double last = 0;
        for (int i = 0; i < 5; i++)
        {
            double hour = 3600;
            CrossingResult r = BridgeLogic.Apply(new BridgeData { level = i + 1 }, hour, levels[i].tollIntervalSeconds, 8, BridgeLogic.Animals(levels[i]));
            double after = r.Amounts.Sum();
            double old = after / levels[i].tollPerCrossing;
            Console.WriteLine("level " + (i + 1) + ": " + Math.Round(old, 2) + " -> " + Math.Round(after, 2) + " per hour");
            Check(Math.Abs(after - wanted[i]) < 0.01 && Math.Abs(old - before[i]) < 0.01, "income at level " + (i + 1));
            Check(after > last, "an upgrade never lowers the income");
            last = after;
        }
        Check(wanted[0] / before[0] <= 0.6 + 1e-9 && wanted[4] / before[4] <= 0.4 + 1e-9, "60 % at level 1, 40 % at level 5");
    }

    // 2b
    static void Trips()
    {
        ResourceWallet w = Store(1);
        Check(StorageRules.CanStartTrip(w), "trip with room");
        w.Set(ResourceType.Wood, 199);
        Check(StorageRules.CanStartTrip(w), "one piece of room is enough to start");
        w.Set(ResourceType.Wood, 200);
        Check(!StorageRules.CanStartTrip(w), "no trip when wood is full");

        TripLogic logic = TripLogic.CreateNew(5, 10);
        logic.TrySend(5, 1000, 300, out Trip trip, out _);
        TripDelivery d = logic.Deliver(1299, 100);
        Check(d.Arrived.Count == 0 && d.Stored == 0 && !d.Changed && logic.RunningCount(1299) == 1, "still out");

        d = logic.Deliver(1300, 0);
        Check(d.Arrived.Count == 1 && d.Stored == 0 && trip.load == 50 && logic.Trips.Count == 1 && logic.FreeCount == 0, "full: the beavers wait with all of it");
        Check(TripLogic.IsWaiting(trip, 1300) && logic.RunningCount(1300) == 0, "a waiting trip takes no task slot");
        d = logic.Deliver(1400, 0);
        Check(d.Arrived.Count == 0 && !d.Changed && trip.load == 50, "nothing happens while full");

        d = logic.Deliver(1500, 20);
        Check(d.Stored == 20 && trip.load == 30 && trip.beaverIds.Count == 3 && logic.FreeCount == 2, "room for 20: two beavers are free");
        d = logic.Deliver(1600, 5);
        Check(d.Stored == 5 && trip.load == 25 && trip.beaverIds.Count == 3 && logic.FreeCount == 2, "a part of a load keeps its beaver");

        // saved while waiting and loaded again: nothing is lost
        SaveData data = logic.ToSave(200, 1600);
        Check(SaveCodec.TryParse(SaveCodec.ToJson(data), out SaveData read, out string error), "save with waiting beavers " + error);
        TripLogic loaded = TripLogic.FromSave(read, 5, 10);
        Check(loaded.Trips.Count == 1 && loaded.Trips[0].load == 25 && loaded.FreeCount == 2, "they wait after loading");
        d = loaded.Deliver(5000, 1000);
        Check(d.Stored == 25 && loaded.Trips.Count == 0 && loaded.FreeCount == 5 && d.Arrived.Count == 1, "handed over when there is room");

        // two trips: the older one first, all wood arrives in the end
        TripLogic two = TripLogic.CreateNew(5, 10);
        two.TrySend(2, 0, 100, out Trip older, out _);
        two.TrySend(3, 0, 200, out Trip newer, out _);
        d = two.Deliver(300, 25);
        Check(d.Stored == 25 && two.Trips.Count == 1 && newer.load == 25 && older.load == 0, "older first");
        Check(two.Deliver(301, 100).Stored == 25 && two.FreeCount == 5, "nothing lost");
    }

    // 2c
    static void Market()
    {
        var sources = new ResourceSources();
        sources.Unlock(SourceIds.TwigDam);
        var rates = new MarketRates();
        ResourceWallet w = Store(1);
        w.Set(ResourceType.Wood, 200);
        w.Set(ResourceType.Nuts, 195);

        double space = MarketLogic.Space(w, ResourceType.Nuts);
        double max = MarketLogic.MaxFitting(w, rates, ResourceType.Wood, ResourceType.Nuts);
        Check(space == 5 && rates.Received(ResourceType.Wood, ResourceType.Nuts, max) == 5
              && rates.Received(ResourceType.Wood, ResourceType.Nuts, max + 1) > 5, "the slider ends where the store is full");
        Check(MarketLogic.WhyNotTrade(w, rates, ResourceType.Wood, ResourceType.Nuts, sources, max) == TradeBlock.None, "the most that fits is fine");
        TradeBlock block = MarketLogic.WhyNotTrade(w, rates, ResourceType.Wood, ResourceType.Nuts, sources, 100);
        Check(block == TradeBlock.OnlyFit && MarketLogic.BlockText(block, ResourceType.Wood, space) == "Only 5 fit", "Only N fit");
        Check(!MarketLogic.TryTrade(w, rates, ResourceType.Wood, ResourceType.Nuts, 100, sources, out _, out string error)
              && error == "storage full" && w.Get(ResourceType.Wood) == 200 && w.Get(ResourceType.Nuts) == 195, "refused changes nothing");
        Check(MarketLogic.StatusText(w, rates, ResourceType.Wood, ResourceType.Nuts, sources, max).Contains("Only 5 fit"), "the reason is shown at the limit");
        Check(MarketLogic.TryTrade(w, rates, ResourceType.Wood, ResourceType.Nuts, max, sources, out double got, out _) && got == 5 && w.IsFull(ResourceType.Nuts), "fill up");

        block = MarketLogic.WhyNotTrade(w, rates, ResourceType.Wood, ResourceType.Nuts, sources, 10);
        Check(block == TradeBlock.StorageFull && MarketLogic.BlockText(block, ResourceType.Wood) == "Storage full", "Storage full");
        Check(MarketLogic.MaxFitting(w, rates, ResourceType.Wood, ResourceType.Nuts) == 0, "nothing can be given");

        var free = new ResourceWallet();
        free.Set(ResourceType.Wood, 1000);
        Check(MarketLogic.MaxFitting(free, rates, ResourceType.Wood, ResourceType.Nuts) == 1000, "no limit, all of it");

        // every pair, every room: never over the limit
        for (int room = 0; room <= 40; room++)
            foreach (ResourceType give in Enum.GetValues(typeof(ResourceType)))
                foreach (ResourceType get in Enum.GetValues(typeof(ResourceType)))
                {
                    if (give == get || rates.Rate(give, get) <= 0) continue;
                    ResourceWallet s = Store(1);
                    s.Set(give, 100);
                    s.Set(get, 200 - room);
                    double n = MarketLogic.MaxFitting(s, rates, give, get);
                    Check(n >= 0 && n <= 100 && rates.Received(give, get, n) <= room && (room == 0 ? n == 0 : n == 100 || rates.Received(give, get, n + 1) > room),
                          "max of " + give + " to " + get + " with room " + room);
                }
    }

    // 2d
    static OrderBoard AnimalBoard(ResourceType given, ResourceWallet w)
    {
        AnimalOrderRules rules = B.GetOrderRules();
        rules.Species = new List<OrderSpecies> { new OrderSpecies("mouse", 1, given) };
        var board = OrderBoard.FromSave((IList<OrderSlot>)null, 1);
        board.RefillAnimals(0, rules, 1, 1, w.Capacity, new Random(1));
        return board;
    }

    static void Orders()
    {
        ResourceWallet w = Store(1);
        OrderBoard board = AnimalBoard(ResourceType.Nuts, w);
        double back = board.Slots[0].rewards[0].amount;
        w.Set(ResourceType.Wood, 100);
        w.Set(ResourceType.Nuts, 200 - back + 1);
        Check(board.HasEnough(0, w) && !board.RewardFits(0, w) && !board.CanDeliver(0, w), "reward does not fit");
        Check(!board.TryDeliver(0, w, 0, 30, out double xp, out string error) && error == "storage full" && xp == 0
              && w.Get(ResourceType.Wood) == 100 && w.Get(ResourceType.Nuts) == 200 - back + 1, "nothing taken");

        SaveData data = TripLogic.CreateNew(1, 10).ToSave(100, 0);
        data.orders = board.ToSave();
        Check(SaveCodec.TryParse(SaveCodec.ToJson(data), out SaveData read, out error), "save with a reward " + error);
        Check(read.orders[0].rewards.Count == 1 && read.orders[0].rewards[0].amount == back, "reward saved");

        w.Set(ResourceType.Nuts, 200 - back);
        Check(board.TryDeliver(0, w, 0, 30, out xp, out _) && xp == 10 && w.Get(ResourceType.Nuts) == 200 && w.Get(ResourceType.Wood) == 80, "delivered when it fits");

        // the cost frees the room the reward needs
        w.Set(ResourceType.Wood, 200);
        OrderBoard other = AnimalBoard(ResourceType.Wood, w);
        Check(other.CanDeliver(0, w), "cost counts first");

        // in a full store an order that gives another resource waits
        w.AddToAll(1000);
        OrderBoard full = AnimalBoard(ResourceType.Nuts, w);
        Check(full.HasEnough(0, w) && !full.CanDeliver(0, w), "full store");
    }

    static void Saves()
    {
        SaveData data = TripLogic.CreateNew(5, 10).ToSave(5000, 100);
        data.nuts = 731.6;
        Check(SaveCodec.TryParse(SaveCodec.ToJson(data), out SaveData read, out string error), "save over the limit " + error);
        ResourceWallet w = Store(1);
        w.Set(ResourceType.Wood, read.wood);
        w.Set(ResourceType.Nuts, read.nuts);
        Check(w.Get(ResourceType.Wood) == 5000 && w.Get(ResourceType.Nuts) == 731.6, "nothing is cut");
        Check(w.IsFull(ResourceType.Wood) && w.Free(ResourceType.Wood) == 0 && !StorageRules.CanStartTrip(w), "over the limit counts as full");
        Check(w.AddUpToLimit(ResourceType.Wood, 10) == 0, "nothing is added");
        CrossingResult r = BridgeLogic.Apply(new BridgeData { level = 1 }, 200, 20, 8, BridgeLogic.Animals(B.GetBridgeLevels()[0]), Room(w));
        Check(r.Amounts[(int)ResourceType.Nuts] == 0, "no nuts on top");
        Check(w.TrySpend(ResourceType.Wood, 4900) && w.Get(ResourceType.Wood) == 100 && w.Free(ResourceType.Wood) == 100, "it can be spent, then there is room");
    }

    // Throwing goods away: whole pieces, never below 0, "all" leaves nothing; then the waiting beavers bring their load in.
    static void Discard()
    {
        ResourceWallet w = Store(1);
        w.AddUpToLimit(ResourceType.Wood, 500.0);
        double full = w.Get(ResourceType.Wood);
        Check(full == 200.0 && w.IsFull(ResourceType.Wood), "a full store");
        Check(DiscardLogic.Most(200.0) == 200.0 && DiscardLogic.Most(0.9) == 0.0 && DiscardLogic.Most(-3.0) == 0.0 && DiscardLogic.Most(12.7) == 12.0, "the biggest amount");
        Check(DiscardLogic.Clamp(0.0, 200.0) == 1.0 && DiscardLogic.Clamp(1e9, 200.0) == 200.0 && DiscardLogic.Clamp(50.4, 200.0) == 50.0 && DiscardLogic.Clamp(5.0, 0.5) == 0.0, "from 1 to what there is");
        Check(DiscardLogic.Discard(w, ResourceType.Wood, 0.0, 200.0) == 0.0 && DiscardLogic.Discard(w, ResourceType.Wood, -5.0, 200.0) == 0.0 && w.Get(ResourceType.Wood) == 200.0, "nothing chosen: nothing gone");
        Check(DiscardLogic.Discard(w, ResourceType.Clay, 5.0, 0.0) == 0.0 && w.Get(ResourceType.Clay) == 0.0, "nothing there: nothing gone");

        var trips = TripLogic.CreateNew(2, 10.0);
        Check(trips.TrySend(2, 1000, 60, out Trip trip, out _, 10, 10, ResourceType.Wood, 1.0), "two beavers go");
        double load = trip.load;
        Func<double[]> rooms = () => Enumerable.Range(0, ResourceWallet.TypeCount).Select(k => w.Free((ResourceType)k)).ToArray();
        TripDelivery first = trips.Deliver(2000.0, rooms());
        Check(first.Stored == 0.0 && trips.Trips.Count == 1 && TripLogic.IsWaiting(trip, 2000.0), "a full store: they wait with all of it");
        Check(DiscardLogic.Discard(w, ResourceType.Wood, 50.0, 200.0) == 50.0 && w.Get(ResourceType.Wood) == 150.0, "50 pieces are gone");
        TripDelivery second = trips.Deliver(2001.0, rooms());
        Check(Math.Abs(second.StoredBy[(int)ResourceType.Wood] - load) < 1e-9 && trips.Trips.Count == 0, "there is room: the waiting trip ends with its whole load");
        w.TrySpend(ResourceType.Wood, 0.5);
        Check(DiscardLogic.Discard(w, ResourceType.Wood, double.MaxValue, 1e9) == 149.5 && w.Get(ResourceType.Wood) == 0.0, "all: also the part of a piece, and never below 0");
        // An unpaid toll is not offered: only what the player sees goes.
        w.Add(ResourceType.Nuts, 30.0);
        Check(DiscardLogic.Discard(w, ResourceType.Nuts, double.MaxValue, 20.0) == 20.0 && w.Get(ResourceType.Nuts) == 10.0, "the toll that is on its way stays");
        foreach (string key in new[] { "storage.discardTitle", "storage.discardAmount", "storage.discardWarning", "storage.discardAll", "storage.discardConfirm", "trip.lineFull", "trip.linesFull" })
            Check(Texts.Get(key, "a", "b") != key, "the text exists: " + key);
        Check(Texts.Get("storage.discardTitle", "Wood") == "Discard Wood" && Texts.Get("trip.linesFull", 2, "Wood") == "2 beavers: storage full (Wood)", "the words of discard and of the waiting beavers");
    }
}
