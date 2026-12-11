using System;

namespace BeaverTown
{
    /// <summary>What is stored in save.json. No Unity code here, so it can be tested outside Unity.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        /// <summary>Amount of wood.</summary>
        public double wood;
        /// <summary>When the game was saved: UTC time in seconds since 1970-01-01.</summary>
        public long lastSavedUtc;
    }
}
