using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Connects saving, offline progress and the welcome window.
    /// At the start (and when the app comes back) it adds the wood chopped while the player was away.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        // The welcome window appears only for an absence of at least this many seconds.
        const double MinAwaySecondsForWindow = 60.0;

        GameBalanceData balance;
        WoodWallet wallet;
        SaveSystem saveSystem;
        OfflineWelcomePopup popup;

        /// <summary>Loads the save and applies offline progress. Must run before the first chop.</summary>
        public void Init(GameBalanceData balanceData, WoodWallet woodWallet)
        {
            balance = balanceData;
            wallet = woodWallet;

            saveSystem = gameObject.AddComponent<SaveSystem>();
            saveSystem.Init(wallet);
            popup = gameObject.AddComponent<OfflineWelcomePopup>();

            SaveData data = saveSystem.Load();
            if (data != null)
            {
                wallet.SetWood(data.wood);
                ApplyOfflineProgress(data.lastSavedUtc);
            }
            else
            {
                saveSystem.SaveNow(); // first start: create the save file
            }

            saveSystem.Resumed += OnResumed;
        }

        void OnResumed()
        {
            ApplyOfflineProgress(saveSystem.LastSavedUtc);
        }

        void ApplyOfflineProgress(long lastSavedUtc)
        {
            OfflineResult result = OfflineProgress.Calculate(lastSavedUtc, SaveSystem.NowUtc(),
                balance.offlineCapHours, balance.offlineEfficiency, balance.chopDurationSeconds, balance.woodPerChop);

            // The base gain is added at once and saved, so nothing is lost if the game is closed with the window open.
            if (result.Wood > 0.0) wallet.Add(result.Wood);
            saveSystem.SaveNow();

            if (result.AwaySeconds >= MinAwaySecondsForWindow && result.Wood >= 1.0)
            {
                double gain = result.Wood;
                popup.Show(gain, result.AwaySeconds, () =>
                {
                    wallet.Add(gain); // the "double it" bonus: the same amount once more
                    saveSystem.SaveNow();
                });
            }
        }

        void OnDestroy()
        {
            if (saveSystem != null) saveSystem.Resumed -= OnResumed;
        }
    }
}
