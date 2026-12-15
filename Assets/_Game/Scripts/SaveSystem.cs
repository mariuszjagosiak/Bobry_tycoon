using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Saves the game to save.json: every 10 seconds, after a resource changes (at most once per second),
    /// when the app is paused and when it quits. The game also saves by hand after a trip starts,
    /// is boosted or finishes.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class SaveSystem : MonoBehaviour
    {
        const float AutoSaveSeconds = 10f;
        const float MinSecondsBetweenChangeSaves = 1f;

        WoodWallet wallet;
        Func<SaveData> snapshot;
        string directory;
        float lastSaveTime;
        bool dirty;

        /// <summary>The folder of the save: the one of the scenario run while there is one (development tools only).</summary>
        public static string Folder
        {
            get
            {
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                if (!string.IsNullOrEmpty(DevDirectory)) return DevDirectory;
#endif
                return Application.persistentDataPath;
            }
        }

        /// <summary>UTC time (seconds since 1970) of the last save.</summary>
        public long LastSavedUtc { get; private set; }

        /// <summary>Raised when the app comes back after a pause (phone: the player returned to the game).</summary>
        public event Action Resumed;

        /// <summary>snapshot gives the data to save (null = the game is not ready yet, nothing is saved).</summary>
        public void Init(WoodWallet woodWallet, Func<SaveData> snapshotProvider)
        {
            wallet = woodWallet;
            snapshot = snapshotProvider;
            directory = Folder;
            lastSaveTime = Time.unscaledTime;
            wallet.ResourceChanged += OnResourceChanged;
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Scenarios: a save folder of their own, and a stop of the writing while the game is loaded again.</summary>
        public static string DevDirectory;
        public static bool DevFrozen;
#endif

        /// <summary>Loads the save. Returns null (and warns) if there is no usable save.</summary>
        public SaveData Load()
        {
            var warnings = new List<string>();
            SaveData data = SaveFile.Read(directory, warnings);
            foreach (string warning in warnings) Debug.LogWarning("Save: " + warning);
            if (data != null) LastSavedUtc = data.lastSavedUtc;
            return data;
        }

        public void SaveNow()
        {
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            if (DevFrozen) return;
#endif
            SaveData data = snapshot?.Invoke();
            if (data == null) return;
            data.clock = GameClock.Clock.Save();
            try
            {
                SaveFile.Write(directory, data);
                LastSavedUtc = data.lastSavedUtc;
                dirty = false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Save: could not write the save file: " + e.Message);
            }
            lastSaveTime = Time.unscaledTime;
        }

        void OnResourceChanged(ResourceType type, double amount)
        {
            dirty = true;
        }

        /// <summary>The game goes on after a stop: the same as after a pause.</summary>
        public void RaiseResumed() => Resumed?.Invoke();

        void Update()
        {
            if (Connection.Stopped) return;
            float sinceSave = Time.unscaledTime - lastSaveTime;
            if (dirty && sinceSave >= MinSecondsBetweenChangeSaves) SaveNow();
            else if (sinceSave >= AutoSaveSeconds) SaveNow();
        }

        void OnApplicationPause(bool paused)
        {
            if (wallet == null) return;
            if (paused) SaveNow();
            else
            {
                GameClock.Woke();
                if (!Connection.Stopped) Resumed?.Invoke();
            }
        }

        void OnApplicationQuit()
        {
            SaveNow();
        }

        void OnDestroy()
        {
            if (wallet != null) wallet.ResourceChanged -= OnResourceChanged;
        }
    }
}
