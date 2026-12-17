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
            // A save from before the building time: every chamber that is open stands (no animation). Later ones are built when the player sees them open.
            if (data != null && data.version < 14)
                foreach (ChamberDef c in VillageDefaults.Chambers())
                    if (LodgeScreen.StateOf(c, PlayerLevel, LandPercent) == LodgeScreen.Lock.Open) State.Lodge.MarkBuilt(c.id);
        }

        /// <summary>Call after the bridges have started: the plots and quests depend on their levels.</summary>
        public void Begin()
        {
            started = true;
            Check(false);
        }

        public void WriteTo(SaveData data) => State?.WriteTo(data);

        /// <summary>The seconds of the walk and of the work of the building (chamber 0-3) or the burrow (4-8) with this number: the same everywhere.</summary>
        public void LodgeTimes(int k, out float walk, out float build)
        {
            build = VillageUI.BuildSecondsOverride >= 0f ? VillageUI.BuildSecondsOverride : k < 4 ? balance.lodgeBuildSeconds : balance.lodgeBurrowBuildSeconds2;
            if (VillageUI.BuildSecondsOverride >= 0f) { walk = VillageUI.BuildSecondsOverride * 0.25f; return; }
            int idx = k < 4 ? k : k - 4;
            LodgeRoute[] routes = k < 4 ? balance.lodgeRoutes : balance.lodgeBurrowRoutes;
            if (routes == null || routes.Length <= idx) routes = k < 4 ? LodgeLayout.Routes() : LodgeLayout.BurrowRoutes();
            LodgePlace[] r = routes[idx].points;
            walk = Mathf.Min(6f, LodgeScreen.PathLength(LodgeScreen.BuilderPath(r, false, 0f, 0f)) / Mathf.Max(50f, balance.lodgeBuilderSpeed));
        }

        /// <summary>How many chambers of the Great Lodge are built (the work is done), now.</summary>
        public int LodgeBuiltCount()
        {
            if (State == null) return 0;
            long now = (long)Math.Floor(TripManager.NowSeconds() * 1000.0);
            int count = 0;
            List<ChamberDef> chambers = VillageDefaults.Chambers();
            for (int i = 0; i < chambers.Count && i < 4; i++)
            {
                LodgeTimes(i, out float walk, out float build);
                if (State.Lodge.Stage(chambers[i].id, now, walk, build, out _) >= LodgeBuildStage.Appearing) count++;
            }
            return count;
        }

        /// <summary>Debug (scenarios): exactly the first count chambers are built.</summary>
        public void DevSetLodgeBuilt(int count)
        {
            List<ChamberDef> chambers = VillageDefaults.Chambers();
            for (int i = 0; i < chambers.Count; i++)
            {
                if (i < count) State.Lodge.ForceBuilt(chambers[i].id);
                else State.Lodge.Remove(chambers[i].id);
            }
        }

        /// <summary>The player sees a chamber open for the first time: its building starts now (real time, saved).</summary>
        public void StartLodgeBuild(string id)
        {
            if (State == null || State.Lodge.Known(id)) return;
            State.Lodge.Start(id, (long)Math.Floor(TripManager.NowSeconds() * 1000.0));
            saveSystem?.SaveNow();
        }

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
