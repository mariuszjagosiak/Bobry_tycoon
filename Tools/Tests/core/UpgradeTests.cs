using System;
using System.Collections.Generic;
using System.Linq;
using BeaverTown;

// An upgrade while animals are on the bridge: the builder waits, the clock runs, the end waits for an empty bridge.
static class UpgradeTests
{
    public static int checks, failed;

    static readonly GameBalanceData B = new GameBalanceData();
    static IList<BridgeLevel> L => B.GetBridgeLevels();
    const long Start = 1000;
    static readonly long End = Start + 480; // level 2 with one basic beaver

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failed++; Console.WriteLine("FAIL: " + what); }
    }

    public static void Run()
    {
        ClockAndBuilder();
        EndOnAnEmptyBridge();
        Limit();
        Tolls();
        LoadAndOffline();
    }

    // A level 1 bridge whose upgrade starts at Start.
    static BridgeData Upgrading(out TripLogic beavers, out ResourceWallet wallet)
    {
        var bridge = new BridgeData { level = 1, xpLevel = 1, lastCrossingUtc = Start };
        beavers = TripLogic.CreateNew(5, 10);
        wallet = new ResourceWallet();
        wallet.Set(ResourceType.Wood, 150);
        Check(BridgeLogic.TryStartBuild(bridge, wallet, beavers, L, 1, 2, Start, out string error), "upgrade starts " + error);
        return bridge;
    }

    static BridgeAdvance Advance(BridgeData bridge, double now, TripLogic beavers, DeckWait deck) =>
        BridgeLogic.Advance(bridge, now, L, 8, beavers, null, deck);

    static void ClockAndBuilder()
    {
        BridgeData bridge = Upgrading(out _, out ResourceWallet wallet);
        Check(wallet.Get(ResourceType.Wood) == 30, "the wood is paid at once");
        Check(bridge.buildEndUtc == End && BridgeLogic.BuildRemaining(bridge, Start) == 480
              && BridgeLogic.BuildRemaining(bridge, Start + 7) == 473, "the clock runs at once, also with an animal on the bridge");
        Check(BridgeLogic.IsUpgrade(bridge) && BridgeLogic.BuilderMustWait(bridge, 2) && BridgeLogic.BuilderMustWait(bridge, 1), "the builder waits for animals");
        Check(!BridgeLogic.BuilderMustWait(bridge, 0), "an empty bridge: it works");

        var gate = new DustGate();
        gate.Builders(!BridgeLogic.BuilderMustWait(bridge, 1));
        gate.Hit();
        Check(!gate.On, "no dust while it waits");
        gate.Builders(!BridgeLogic.BuilderMustWait(bridge, 0));
        Check(!gate.On, "no dust before the first hit after the last animal");
        gate.Hit();
        Check(gate.On, "dust from that hit");

        var fresh = new BridgeData { targetLevel = 1 };
        Check(!BridgeLogic.IsUpgrade(fresh) && !BridgeLogic.BuilderMustWait(fresh, 3), "building a new bridge never waits");
        Check(!BridgeLogic.IsUpgrade(new BridgeData { level = 1 }) && !BridgeLogic.BuilderMustWait(new BridgeData { level = 1 }, 3), "no upgrade, no waiting");
        Check(AnimalMath.TurnsBack(4.9f, 5f) && !AnimalMath.TurnsBack(5f, 5f) && !AnimalMath.TurnsBack(9f, 5f), "only animals before the ramp turn back");
    }

    static void EndOnAnEmptyBridge()
    {
        // The animal leaves before the time is over: the end is as always.
        BridgeData bridge = Upgrading(out TripLogic beavers, out _);
        var deck = new DeckWait();
        deck.Look(true, true, Start + 1);
        deck.Look(true, false, Start + 8);
        Check(!Advance(bridge, End - 1, beavers, deck).Finished, "not before the time");
        Check(Advance(bridge, End, beavers, deck).Finished && bridge.level == 2 && bridge.builtAtUtc == End, "at the end of the time");

        // The time is over while it still walks.
        bridge = Upgrading(out beavers, out _);
        deck = new DeckWait();
        deck.Look(true, true, End - 3);
        Check(!Advance(bridge, End, beavers, deck).Finished && !Advance(bridge, End + 4, beavers, deck).Finished
              && bridge.level == 1 && BridgeLogic.BuildRemaining(bridge, End + 4) == 0, "not while an animal is on the bridge");
        Check(beavers.FreeCount == 4, "the builder stays until then");
        deck.Look(true, false, End + 5);
        Check(Advance(bridge, End + 5, beavers, deck).Finished && bridge.level == 2 && bridge.builtAtUtc == End + 5
              && bridge.lastCrossingUtc == End + 5 && beavers.FreeCount == 5, "right after it left");

        deck.Look(false, false, End + 6);
        Check(!deck.Occupied && deck.ClearedUtc == 0, "nothing is remembered for the next upgrade");
    }

    static void Limit()
    {
        Check(B.waitForClearMaxSeconds == 60, "60 seconds");
        var deck = new DeckWait();
        deck.Look(true, true, 100);
        deck.Look(true, true, 130);
        Check(!deck.Expired(159.9, 60) && deck.Expired(160, 60), "too long after 60 s on the bridge");
        deck.Look(true, false, 161);
        Check(!deck.Expired(500, 60) && deck.ClearedUtc == 161, "gone: nothing expires");
        deck.Look(true, true, 200);
        Check(!deck.Expired(230, 60), "the 60 s count from when it was taken again");
        deck.Forget();
        Check(!deck.Occupied && !deck.Expired(9999, 60), "forgotten");
    }

    static void Tolls()
    {
        BridgeData bridge = Upgrading(out TripLogic beavers, out _);
        var deck = new DeckWait();
        deck.Look(true, true, Start + 1);
        double paid = 0;
        long crossings = bridge.crossings;
        foreach (long now in new[] { Start + 20, Start + 200, End, End + 30 })
            paid += Advance(bridge, now, beavers, deck).Amounts.Sum();
        Check(paid == 0 && bridge.crossings == crossings, "no toll while upgrading, also while it waits for the animals");
        deck.Look(true, false, End + 40);
        Check(Advance(bridge, End + 40, beavers, deck).Amounts.Sum() == 0, "nothing is made up for");
        double one = Advance(bridge, End + 40 + L[1].tollIntervalSeconds, beavers, deck).Amounts.Sum();
        Check(one > 0 && bridge.crossings == crossings + 1, "the first toll of the new level one interval after it is done");
    }

    static void LoadAndOffline()
    {
        // Saved while the upgrade waits; loaded much later: no animals, so it was done when its time was over.
        BridgeData bridge = Upgrading(out TripLogic beavers, out ResourceWallet wallet);
        var deck = new DeckWait();
        deck.Look(true, true, End - 1);
        Advance(bridge, End + 2, beavers, deck);
        SaveData data = beavers.ToSave(wallet.Get(ResourceType.Wood), End + 2);
        data.bridges = new List<BridgeData> { bridge.Copy() };
        Check(SaveCodec.TryParse(SaveCodec.ToJson(data), out SaveData read, out string error), "save while waiting " + error);
        BridgeData loaded = read.bridges[0];
        Check(BridgeLogic.IsUpgrade(loaded) && !BridgeLogic.BuilderMustWait(loaded, 0), "after loading the builder starts at once");
        TripLogic back = TripLogic.FromSave(read, 5, 10, 1);
        BridgeLogic.Reconcile(loaded, back, L);
        BridgeAdvance away = Advance(loaded, End + 2 * L[1].tollIntervalSeconds, back, new DeckWait());
        Check(away.Finished && loaded.level == 2 && loaded.builtAtUtc == End && away.Total == 2, "done at the end of its time, tolls only from then");
    }
}
