using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>Runs the plots and quests in the game: opening, building, rewards, saving.</summary>
    public class VillageManager : MonoBehaviour
    {
        const float CheckInterval = 0.25f;

        GameBalanceData balance;
        WoodWallet wallet;
        SaveSystem saveSystem;
        ProgressManager progress;
        float nextCheck;
        bool started;

        public VillageState State { get; private set; }
        public event Action<PlotDef> Built;
        public event Action<PlotDef> PlotOpened;
        public event Action<QuestDef> QuestCompleted;

        public int BridgeLevel => progress.BridgeLevel;
        public int PlayerLevel => progress.Level;
        /// <summary>How much of the land is restored (percent). Nothing restores it yet.</summary>
        public int LandPercent => 0;
        public ResourceWallet Store => wallet.Store;

        public void Init(GameBalanceData balanceData, WoodWallet woodWallet, SaveSystem save, ProgressManager progressManager)
        {
            balance = balanceData;
            wallet = woodWallet;
            saveSystem = save;
            progress = progressManager;
        }

        public void Load(SaveData data)
        {
            State = new VillageState(balance.GetPlots(), balance.GetQuests(), data);
        }

        /// <summary>Call after the bridges have started: the plots and quests depend on their levels.</summary>
        public void Begin()
        {
            started = true;
            Check(false);
        }

        public void WriteTo(SaveData data) => State?.WriteTo(data);

        public double Remaining(PlotData plot) => VillageState.Remaining(plot, TripManager.NowSeconds());

        public bool TryBuild(string id)
        {
            if (!State.TryBuild(id, wallet.Store, BridgeLevel, (long)Math.Floor(TripManager.NowSeconds()), out string error))
            {
                Debug.LogWarning("Village: could not build: " + error);
                return false;
            }
            saveSystem.SaveNow();
            return true;
        }

        void Update()
        {
            if (!started || Connection.Stopped || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckInterval;
            Check(true);
        }

        // live = the player is watching: newly opened plots are told then.
        void Check(bool live)
        {
            int bridge = BridgeLevel;
            List<PlotDef> opened = State.Unlock(bridge);
            List<PlotDef> built = State.Finish(TripManager.NowSeconds(),
                total => TimeRules.MayCollect(total, balance.longTimerThresholdSeconds, GameClock.Confirmed));
            List<QuestDef> completed = State.CompleteQuests(bridge);
            if (opened.Count == 0 && built.Count == 0 && completed.Count == 0) return;

            // The quest is marked and paid before anything saves, so a reward is never lost or given twice.
            foreach (QuestDef q in completed)
                foreach (OrderRequirement r in q.rewards) wallet.Store.Add(r.resource, r.amount);
            double xp = 0.0;
            foreach (QuestDef q in completed) xp += q.xpReward;

            foreach (PlotDef p in built) Built?.Invoke(p);
            foreach (QuestDef q in completed) QuestCompleted?.Invoke(q);
            if (live)
                foreach (PlotDef p in opened)
                    if (p.bridgeLevel > 0) PlotOpened?.Invoke(p);
            if (xp > 0.0) progress.AddXp(xp);
            saveSystem.SaveNow();
        }
    }
}
