using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Saves the game to save.json: every 10 seconds, after the wood changes (at most once per second),
    /// when the app is paused and when it quits.
    /// </summary>
    public class SaveSystem : MonoBehaviour
    {
        const float AutoSaveSeconds = 10f;
        const float MinSecondsBetweenChangeSaves = 1f;

        WoodWallet wallet;
        string directory;
        float lastSaveTime;
        bool dirty;

        /// <summary>UTC time (seconds since 1970) of the last save.</summary>
        public long LastSavedUtc { get; private set; }

        /// <summary>Raised when the app comes back after a pause (phone: the player returned to the game).</summary>
        public event Action Resumed;

        public static long NowUtc()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        public void Init(WoodWallet woodWallet)
        {
            wallet = woodWallet;
            directory = Application.persistentDataPath;
            lastSaveTime = Time.unscaledTime;
            LastSavedUtc = NowUtc();
            wallet.Changed += OnWoodChanged;
        }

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
            if (wallet == null) return;
            var data = new SaveData { wood = wallet.Wood, lastSavedUtc = NowUtc() };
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

        void OnWoodChanged(double wood)
        {
            dirty = true;
        }

        void Update()
        {
            float sinceSave = Time.unscaledTime - lastSaveTime;
            if (dirty && sinceSave >= MinSecondsBetweenChangeSaves) SaveNow();
            else if (sinceSave >= AutoSaveSeconds) SaveNow();
        }

        void OnApplicationPause(bool paused)
        {
            if (wallet == null) return;
            if (paused) SaveNow();
            else Resumed?.Invoke();
        }

        void OnApplicationQuit()
        {
            SaveNow();
        }

        void OnDestroy()
        {
            if (wallet != null) wallet.Changed -= OnWoodChanged;
        }
    }
}
