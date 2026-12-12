using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Starts the game logic: saving, trips, the dams, windows, visuals and the messages.
    /// Everything here is created by code when you press Play (nothing is stored in the scene).
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        WoodWallet wallet;
        SaveSystem saveSystem;
        TripManager trips;
        DamManager dam;
        DamManager logDam;
        ProgressManager progress;
        ResourceSources sources;
        ReturnBanner banner;
        readonly double[] pendingToll = new double[ResourceWallet.TypeCount];
        bool tollPending;
        bool ready;

        /// <summary>Loads the save and starts the game. Runs in Awake, before the first Start.</summary>
        public void Init(GameBalanceData balance, WoodWallet woodWallet)
        {
            wallet = woodWallet;
            Transform world = wallet.transform.parent;

            saveSystem = gameObject.AddComponent<SaveSystem>();
            trips = gameObject.AddComponent<TripManager>();
            trips.Init(balance, wallet, saveSystem);
            dam = gameObject.AddComponent<DamManager>();
            dam.Init(balance, wallet, saveSystem, trips, DamIds.Twig);
            logDam = gameObject.AddComponent<DamManager>();
            logDam.Init(balance, wallet, saveSystem, trips, DamIds.Log);
            progress = gameObject.AddComponent<ProgressManager>();
            progress.Init(balance, wallet, saveSystem, dam, logDam, trips);
            trips.FreeSlotsProvider = () => progress.FreeSlots;
            dam.FreeSlotsProvider = () => progress.FreeSlots;
            logDam.FreeSlotsProvider = () => progress.FreeSlots;
            dam.LevelProvider = () => progress.Level;
            logDam.LevelProvider = () => progress.Level;
            saveSystem.Init(wallet, Snapshot);

            // Everything that listens is created before the trips and the dam start.
            var windows = gameObject.AddComponent<TripWindows>();
            windows.Init(trips);
            gameObject.AddComponent<TripVisuals>().Init(trips, world);
            banner = gameObject.AddComponent<ReturnBanner>();
            banner.Init(trips, world);
            gameObject.AddComponent<DamVisuals>().Init(dam, world, balance);
            gameObject.AddComponent<DamVisuals>().Init(logDam, world, balance);

            gameObject.AddComponent<ProgressUI>().Init(progress);

            sources = new ResourceSources(balance.resourceUnlockRules);
            var market = gameObject.AddComponent<MarketUI>();
            market.Init(balance, wallet, saveSystem, sources);
            market.Traded += text => banner.Show(text);

            dam.Built += live => banner.Show(dam.Name + " built!");
            logDam.Built += live => banner.Show(logDam.Name + " built!");
            progress.XpGained += xp => banner.Show("+" + NumberFormatter.Format(xp) + " XP");
            progress.SlotUnlocked += () => banner.Show("New task slot unlocked!");
            progress.LevelUp += level => banner.Show("Level up! You reached level " + level);
            dam.TollSummary += AddPendingToll;
            logDam.TollSummary += AddPendingToll;

            // A built dam is a resource source; every new source is saved at once.
            sources.Unlocked += id => saveSystem.SaveNow();
            dam.Built += live => sources.Unlock(SourceIds.TwigDam);
            logDam.Built += live => sources.Unlock(SourceIds.LogDam);

            SaveData data = saveSystem.Load();
            sources.Load(data);
            ResourceWallet store = wallet.Store;
            store.Set(ResourceType.Wood, data != null ? data.wood : 0.0);
            store.Set(ResourceType.Acorns, data != null ? data.acorns : 0.0);
            store.Set(ResourceType.Nuts, data != null ? data.nuts : 0.0);
            store.Set(ResourceType.Apples, data != null ? data.apples : 0.0);
            store.Set(ResourceType.Mushrooms, data != null ? data.mushrooms : 0.0);
            store.Set(ResourceType.Carrots, data != null ? data.carrots : 0.0);

            // The trips first (the dam builders are beavers of the trips), then the dams.
            // Nothing is saved before all have started (Snapshot gives null until then).
            // The progress loads before the dams start (it listens for them being built) and draws orders after them.
            trips.Begin(data);
            progress.Load(data);
            dam.Begin(data);
            logDam.Begin(data);
            progress.Begin();
            ready = true;
            saveSystem.SaveNow();

            saveSystem.Resumed += trips.OnResumed;
            saveSystem.Resumed += dam.OnResumed;
            saveSystem.Resumed += logDam.OnResumed;
            saveSystem.Resumed += progress.OnResumed;
        }

        // The tolls of all dams collected in one frame become one message.
        void AddPendingToll(double[] amounts)
        {
            for (int i = 0; i < pendingToll.Length; i++) pendingToll[i] += amounts[i];
            tollPending = true;
        }

        void LateUpdate()
        {
            if (!tollPending) return;
            var text = new System.Text.StringBuilder("Dam toll:");
            int parts = 0;
            for (int i = 0; i < pendingToll.Length; i++)
            {
                if (pendingToll[i] <= 0.0) continue;
                if (parts > 0) text.Append(parts % 3 == 0 ? ",\n" : ",");
                text.Append(" +").Append(NumberFormatter.Format(pendingToll[i])).Append(' ').Append(((ResourceType)i).ToString().ToLowerInvariant());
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
            data.acorns = store.Get(ResourceType.Acorns);
            data.nuts = store.Get(ResourceType.Nuts);
            data.apples = store.Get(ResourceType.Apples);
            data.mushrooms = store.Get(ResourceType.Mushrooms);
            data.carrots = store.Get(ResourceType.Carrots);
            data.sources = sources.Snapshot();
            data.dam = dam.Snapshot();
            data.logDam = logDam.Snapshot();
            progress.WriteTo(data);
            return data;
        }

        void OnDestroy()
        {
            if (saveSystem == null) return;
            if (trips != null) saveSystem.Resumed -= trips.OnResumed;
            if (dam != null) saveSystem.Resumed -= dam.OnResumed;
            if (logDam != null) saveSystem.Resumed -= logDam.OnResumed;
            if (progress != null) saveSystem.Resumed -= progress.OnResumed;
        }
    }
}
