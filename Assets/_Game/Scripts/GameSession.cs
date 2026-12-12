using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Starts the game logic: saving, trips, the Twig Dam, windows, visuals and the messages.
    /// Everything here is created by code when you press Play (nothing is stored in the scene).
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        WoodWallet wallet;
        SaveSystem saveSystem;
        TripManager trips;
        DamManager dam;
        ProgressManager progress;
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
            dam.Init(balance, wallet, saveSystem, trips);
            progress = gameObject.AddComponent<ProgressManager>();
            progress.Init(balance, wallet, saveSystem, dam, trips);
            trips.FreeSlotsProvider = () => progress.FreeSlots;
            dam.FreeSlotsProvider = () => progress.FreeSlots;
            saveSystem.Init(wallet, Snapshot);

            // Everything that listens is created before the trips and the dam start.
            var windows = gameObject.AddComponent<TripWindows>();
            windows.Init(trips);
            windows.BindDam(dam);
            gameObject.AddComponent<TripVisuals>().Init(trips, world);
            var banner = gameObject.AddComponent<ReturnBanner>();
            banner.Init(trips, world);
            gameObject.AddComponent<DamVisuals>().Init(dam, world, balance);

            gameObject.AddComponent<ProgressUI>().Init(progress);

            var market = gameObject.AddComponent<MarketUI>();
            market.Init(balance, wallet, saveSystem);
            market.Traded += text => banner.Show(text);

            dam.Built += live => banner.Show("Twig Dam built!");
            progress.XpGained += xp => banner.Show("+" + NumberFormatter.Format(xp) + " XP");
            progress.SlotUnlocked += () => banner.Show("New task slot unlocked!");
            progress.LevelUp += level => banner.Show("Level up! You reached level " + level);
            dam.TollSummary += (acorns, nuts) =>
                banner.Show("Dam toll: +" + NumberFormatter.Format(acorns) + " acorns, +" + NumberFormatter.Format(nuts) + " nuts");

            SaveData data = saveSystem.Load();
            ResourceWallet store = wallet.Store;
            store.Set(ResourceType.Wood, data != null ? data.wood : 0.0);
            store.Set(ResourceType.Acorns, data != null ? data.acorns : 0.0);
            store.Set(ResourceType.Nuts, data != null ? data.nuts : 0.0);

            // The trips first (the dam builders are beavers of the trips), then the dam.
            // Nothing is saved before both have started (Snapshot gives null until then).
            // The progress loads before the dam starts (it listens for the dam being built) and draws orders after it.
            trips.Begin(data);
            progress.Load(data);
            dam.Begin(data);
            progress.Begin();
            ready = true;
            saveSystem.SaveNow();

            saveSystem.Resumed += trips.OnResumed;
            saveSystem.Resumed += dam.OnResumed;
            saveSystem.Resumed += progress.OnResumed;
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
            data.dam = dam.Snapshot();
            progress.WriteTo(data);
            return data;
        }

        void OnDestroy()
        {
            if (saveSystem == null) return;
            if (trips != null) saveSystem.Resumed -= trips.OnResumed;
            if (dam != null) saveSystem.Resumed -= dam.OnResumed;
            if (progress != null) saveSystem.Resumed -= progress.OnResumed;
        }
    }
}
