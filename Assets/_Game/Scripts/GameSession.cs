using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Starts the game logic: saving, trips, the bridges, windows, visuals and the messages.
    /// Everything here is created by code when you press Play (nothing is stored in the scene).
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        WoodWallet wallet;
        SaveSystem saveSystem;
        TripManager trips;
        readonly List<BridgeManager> bridges = new List<BridgeManager>();
        readonly List<BridgeData> extraBridges = new List<BridgeData>(); // saved, but above bridgeCount: kept as they are
        ProgressManager progress;
        ResourceSources sources;
        ReturnBanner banner;
        VillageManager village;
        ForesterManager forester;
        // Tolls are switched off (GameBalance tollEnabled = false); this handling stays in the code.
        readonly double[] pendingToll = new double[ResourceWallet.TypeCount];
        bool tollPending;
        bool ready;

        /// <summary>Loads the save and starts the game.</summary>
        public void Init(GameBalanceData balance, WoodWallet woodWallet)
        {
            wallet = woodWallet;
            Transform world = wallet.transform.parent;

            saveSystem = gameObject.AddComponent<SaveSystem>();
            trips = gameObject.AddComponent<TripManager>();
            trips.Init(balance, wallet, saveSystem);
            int count = Mathf.Max(1, balance.bridgeCount);
            for (int i = 0; i < count; i++)
            {
                var bridge = gameObject.AddComponent<BridgeManager>();
                bridge.Init(balance, wallet, saveSystem, trips, i);
                bridges.Add(bridge);
            }
            progress = gameObject.AddComponent<ProgressManager>();
            progress.Init(balance, wallet, saveSystem, bridges, trips);
            trips.FreeSlotsProvider = () => progress.FreeSlots;
            foreach (BridgeManager b in bridges)
            {
                b.FreeSlotsProvider = () => progress.FreeSlots;
            }
            saveSystem.Init(wallet, Snapshot);
            // The limit of every resource grows with the player level.
            wallet.Store.CapacityProvider = type => balance.StorageCapacity(type, progress.Level);

            // Everything that listens is created before the trips and the bridges start.
            RewardedAds.Current = gameObject.AddComponent<FakeRewardedAds>();
            // Without a network there is no ad, even before the next check of the time notices it.
            RewardedAds.NetworkUp = () => Application.internetReachability != NetworkReachability.NotReachable;
            var windows = gameObject.AddComponent<TripWindows>();
            windows.Init(trips);
            gameObject.AddComponent<TripVisuals>().Init(trips, world);
            var hud = gameObject.AddComponent<HudUI>();
            hud.Init();
            banner = gameObject.AddComponent<ReturnBanner>();
            banner.Init(trips, hud);
            foreach (BridgeManager b in bridges) gameObject.AddComponent<BridgeVisuals>().Init(b, world, balance);

            gameObject.AddComponent<ProgressUI>().Init(progress);

            sources = new ResourceSources(balance.resourceUnlockRules);
            var market = gameObject.AddComponent<MarketUI>();
            market.Init(balance, wallet, saveSystem, sources);
            market.Traded += text => banner.Show(text);
            gameObject.AddComponent<StorageUI>().Init(wallet, sources, saveSystem);
            trips.Available = sources.IsResourceAvailable;
            forester = gameObject.AddComponent<ForesterManager>();
            forester.Init(balance, wallet, saveSystem, progress);
            forester.LevelFinished += level => banner.Show(level == 1 ? Texts.Get("village.done", Texts.Get("forester.title")) : Texts.Get("forester.levelUp", Texts.Get("forester.title"), level));
            trips.Forester = forester;
            village = gameObject.AddComponent<VillageManager>();
            village.Init(balance, wallet, saveSystem, progress);
            village.Built += plot => banner.Show(Texts.Get("village.done", Texts.Get("building." + plot.id)));
            village.PlotOpened += plot => banner.Show(Texts.Get("village.opened", Texts.Get("building." + plot.id)));
            village.QuestCompleted += quest => banner.Show(Texts.Get("quests.complete", Texts.Get("quest." + quest.id + ".title")));

            foreach (BridgeManager b in bridges)
            {
                BridgeManager bridge = b;
                bridge.Built += live => banner.Show(bridge.Name + " reached level " + bridge.Level + "!");
                bridge.TollSummary += AddPendingToll;
            }
            progress.XpGained += xp => banner.Show("+" + NumberFormatter.Format(xp) + " XP");
            progress.SlotUnlocked += () => banner.Show("New task slot unlocked!");
            progress.LevelUp += level => banner.Show("Level up! You reached level " + level);
            // A built bridge gives resource sources; every new source is saved at once.
            sources.Unlocked += id => saveSystem.SaveNow();
            foreach (BridgeManager b in bridges)
            {
                BridgeManager bridge = b;
                bridge.Built += live => UnlockSources(bridge);
            }

            SaveData data = saveSystem.Load();
            sources.Load(data, balance.GetBridgeLevels());
            if (data != null)
            {
                for (int i = bridges.Count; i < data.bridges.Count; i++) extraBridges.Add(data.bridges[i]);
            }
            ResourceWallet store = wallet.Store;
            store.Set(ResourceType.Wood, data != null ? data.wood : 0.0);
            store.Set(ResourceType.Clay, data != null ? data.clay : 0.0);
            store.Set(ResourceType.Flint, data != null ? data.flint : 0.0);
            store.Set(ResourceType.Nuts, data != null ? data.nuts : 0.0);
            store.Set(ResourceType.Apples, data != null ? data.apples : 0.0);
            store.Set(ResourceType.Mushrooms, data != null ? data.mushrooms : 0.0);
            store.Set(ResourceType.Carrots, data != null ? data.carrots : 0.0);

            // The trips first (the builders are beavers of the trips), then the bridges.
            // Nothing is saved before all have started (Snapshot gives null until then).
            // The progress loads before the bridges start (it listens for them being built) and draws orders after them.
            progress.Load(data); // first: the storage limit depends on the player level
            village.Load(data);
            forester.Load(data);
            trips.Begin(data);
            foreach (BridgeManager b in bridges)
            {
                b.Begin(data);
                UnlockSources(b);
            }
            progress.Begin();
            ready = true;
            village.Begin();
            forester.Begin();
            gameObject.AddComponent<VillageVisuals>().Init(village, forester, world);
            gameObject.AddComponent<VillageUI>().Init(village, forester);
            saveSystem.SaveNow();

            saveSystem.Resumed += trips.OnResumed;
            foreach (BridgeManager b in bridges) saveSystem.Resumed += b.OnResumed;
            saveSystem.Resumed += progress.OnResumed;
        }

        void UnlockSources(BridgeManager bridge)
        {
            foreach (string id in bridge.Sources()) sources.Unlock(id);
        }

        // The tolls of all bridges collected in one frame become one message.
        void AddPendingToll(double[] amounts)
        {
            for (int i = 0; i < pendingToll.Length; i++) pendingToll[i] += amounts[i];
            tollPending = true;
        }

        void LateUpdate()
        {
            if (!tollPending) return;
            var text = new System.Text.StringBuilder("Bridge toll:");
            int parts = 0;
            for (int i = 0; i < pendingToll.Length; i++)
            {
                if (pendingToll[i] <= 0.0) continue;
                if (parts > 0) text.Append(",");
                text.Append(" +").Append(NumberFormatter.Amount(pendingToll[i])).Append(' ').Append(((ResourceType)i).ToString().ToLowerInvariant());
                pendingToll[i] = 0.0;
                parts++;
            }
            tollPending = false;
            if (parts > 0) banner.Show(text.ToString());
        }

        // The whole game state for save.json.
        SaveData Snapshot()
        {
            SaveData data = trips.Snapshot();
            if (!ready || data == null) return null; // the game has not started yet
            ResourceWallet store = wallet.Store;
            data.wood = store.Get(ResourceType.Wood);
            data.clay = store.Get(ResourceType.Clay);
            data.flint = store.Get(ResourceType.Flint);
            data.nuts = store.Get(ResourceType.Nuts);
            data.apples = store.Get(ResourceType.Apples);
            data.mushrooms = store.Get(ResourceType.Mushrooms);
            data.carrots = store.Get(ResourceType.Carrots);
            data.sources = sources.Snapshot();
            data.bridges = new List<BridgeData>();
            foreach (BridgeManager b in bridges) data.bridges.Add(b.Snapshot());
            data.bridges.AddRange(extraBridges);
            progress.WriteTo(data);
            village.WriteTo(data);
            forester.WriteTo(data);
            return data;
        }

        void OnDestroy()
        {
            if (saveSystem == null) return;
            if (trips != null) saveSystem.Resumed -= trips.OnResumed;
            foreach (BridgeManager b in bridges)
            {
                if (b != null) saveSystem.Resumed -= b.OnResumed;
            }
            if (progress != null) saveSystem.Resumed -= progress.OnResumed;
        }
    }
}
