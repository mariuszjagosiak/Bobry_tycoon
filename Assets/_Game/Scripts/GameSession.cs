using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Starts the game logic: saving, trips, windows, the walking beavers and the "returned" message.
    /// Everything here is created by code when you press Play (nothing is stored in the scene).
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        SaveSystem saveSystem;
        TripManager trips;

        /// <summary>Loads the save and starts the trips. Runs in Awake, before the first Start.</summary>
        public void Init(GameBalanceData balance, WoodWallet wallet)
        {
            Transform world = wallet.transform.parent;

            saveSystem = gameObject.AddComponent<SaveSystem>();
            trips = gameObject.AddComponent<TripManager>();
            trips.Init(balance, wallet, saveSystem);
            saveSystem.Init(wallet, trips.Snapshot);

            // Everything that listens to the trips is created before they start.
            gameObject.AddComponent<TripWindows>().Init(trips);
            gameObject.AddComponent<TripVisuals>().Init(trips, world);
            gameObject.AddComponent<ReturnBanner>().Init(trips, world);

            SaveData data = saveSystem.Load();
            wallet.SetWood(data != null ? data.wood : 0.0);
            trips.Begin(data);

            saveSystem.Resumed += trips.OnResumed;
        }

        void OnDestroy()
        {
            if (saveSystem != null && trips != null) saveSystem.Resumed -= trips.OnResumed;
        }
    }
}
