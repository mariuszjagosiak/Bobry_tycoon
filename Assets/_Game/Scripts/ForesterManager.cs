using System;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>Runs the Forester's Nursery in the game: building and upgrading it, saving, and what the trips to the forest get from it.</summary>
    public class ForesterManager : BuildingManager
    {
        /// <summary>The place on the map (VillageDefaults.Sources) where it stands.</summary>
        public const string PlaceId = "foresters_lodge";
        const float CheckInterval = 0.25f;

        GameBalanceData balance;
        WoodWallet wallet;
        SaveSystem saveSystem;
        ProgressManager progress;
        ForesterData data = new ForesterData();
        ForesterRules rules;
        float nextCheck;
        bool started;

        /// <summary>A level was finished.</summary>
        public event Action<int> LevelFinished;

        public override BuildingData Building => data;
        public ForesterData Data => data;
        public ForesterRules Rules => rules;
        public int Level => data.level;
        public int PlayerLevel => progress.Level;
        public ResourceWallet Store => wallet.Store;
        /// <summary>The seconds of a trip to the forest without the nursery.</summary>
        public double TripSeconds => balance.tripDurationSeconds;
        public float PictureShift => balance.foresterPictureShift;
        public float PictureScale => balance.foresterPictureScale;
        public double Remaining => ForesterLogic.Remaining(data, TripManager.NowSeconds());
        public string WhyNot => ForesterLogic.WhyNot(data, rules, wallet.Store, progress.Level);

        protected override void Save() => saveSystem.SaveNow();
        protected override double MaxTaskSeconds => balance.maxBuildSeconds;
        protected override double LongTaskSeconds => balance.longTimerThresholdSeconds;

        public void Init(GameBalanceData balanceData, WoodWallet woodWallet, SaveSystem save, ProgressManager progressManager)
        {
            balance = balanceData;
            wallet = woodWallet;
            saveSystem = save;
            progress = progressManager;
            rules = balance.GetForesterRules();
        }

        /// <summary>A save without it (older than version 15) or a new game: not built.</summary>
        public void Load(SaveData save) => data = save != null && save.forester != null ? save.forester.CopyData() : new ForesterData();

        public void Begin()
        {
            started = true;
            Check();
        }

        public void WriteTo(SaveData save) => save.forester = data.CopyData();

        public bool TryBuild()
        {
            if (!ForesterLogic.TryStart(data, rules, wallet.Store, progress.Level, (long)Math.Floor(TripManager.NowSeconds()), out string error))
            {
                Debug.LogWarning("Forester: could not build: " + error);
                return false;
            }
            saveSystem.SaveNow();
            return true;
        }

        void Update()
        {
            if (!started || Connection.Stopped || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckInterval;
            Check();
        }

        void Check()
        {
            if (!ForesterLogic.Finish(data, TripManager.NowSeconds(), total => TimeRules.MayCollect(total, balance.longTimerThresholdSeconds, GameClock.Confirmed))) return;
            saveSystem.SaveNow();
            LevelFinished?.Invoke(data.level);
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>The Dev panel and scenarios: the nursery has this level now (0 = not built), without cost and time.</summary>
        public void DevSetForester(int level)
        {
            data = new ForesterData { level = Mathf.Clamp(level, 0, rules.MaxLevel) };
            saveSystem.SaveNow();
        }

        /// <summary>The next level of the button of the Dev panel: 1 to the highest, then 1 again.</summary>
        public void DevNextForester() => DevSetForester(data.level >= rules.MaxLevel ? 1 : data.level + 1);
#endif
    }
}
