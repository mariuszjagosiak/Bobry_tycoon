using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Connects xp, levels and the order board with the game: the resources, saving and the clock.
    /// Orders wait in real UTC time, so they also come back while the game is closed.
    /// </summary>
    public class ProgressManager : MonoBehaviour
    {
        const float CheckInterval = 0.25f;

        GameBalanceData balance;
        WoodWallet wallet;
        SaveSystem saveSystem;
        readonly List<BridgeManager> bridges = new List<BridgeManager>();
        TripManager trips;
        OrderBoard board;
        System.Random random = new System.Random();
        double xp;
        float nextCheck;
        bool started;

        /// <summary>The player reached a new level (the new level).</summary>
        public event Action<int> LevelUp;
        /// <summary>The player got xp (the amount).</summary>
        public event Action<double> XpGained;
        /// <summary>A level up gave a new task slot.</summary>
        public event Action SlotUnlocked;

        public double Xp => xp;
        public int Level => XpLogic.LevelFromXp(xp, balance.GetXpThresholds(), balance.xpGrowthAfterTable);
        public double LevelStartXp => XpLogic.ThresholdForLevel(Level, balance.GetXpThresholds(), balance.xpGrowthAfterTable);
        public double NextLevelXp => XpLogic.ThresholdForLevel(Level + 1, balance.GetXpThresholds(), balance.xpGrowthAfterTable);
        public double LevelProgress => XpLogic.Progress(xp, balance.GetXpThresholds(), balance.xpGrowthAfterTable);
        public IReadOnlyList<OrderSlot> Slots => board.Slots;
        public bool HasBoard => board != null;
        public int SlotCount => board == null ? Mathf.Max(1, balance.orderSlots) : board.Slots.Count;

        /// <summary>How much of a resource the player has.</summary>
        public double Owned(ResourceType type) => wallet.Store.Get(type);
        public int ReadyCount => board == null ? 0 : board.ReadyCount(wallet.Store);
        public bool CanDeliver(int index) => board != null && board.CanDeliver(index, wallet.Store);
        /// <summary>Everything is there, only the reward does not fit.</summary>
        public bool RewardBlocked(int index) =>
            board != null && board.HasEnough(index, wallet.Store) && !board.RewardFits(index, wallet.Store);

        public int SlotsForLevel(int level) => TaskSlotLogic.SlotsForLevel(level, balance.taskSlotUnlockLevels);
        public int TotalSlots => SlotsForLevel(Level);
        public int UsedSlots => TaskSlotLogic.Used(trips.RunningCount, BuildingCount());
        int BuildingCount()
        {
            int count = 0;
            foreach (BridgeManager b in bridges)
            {
                if (b.Phase == BridgePhase.Building) count++;
            }
            return count;
        }
        public int FreeSlots => TaskSlotLogic.Free(TotalSlots, UsedSlots);

        public void Init(GameBalanceData balanceData, WoodWallet woodWallet, SaveSystem save, IList<BridgeManager> bridgeManagers, TripManager tripManager)
        {
            trips = tripManager;
            balance = balanceData;
            wallet = woodWallet;
            saveSystem = save;
            bridges.AddRange(bridgeManagers);
        }

        /// <summary>Loads xp and the orders from the save. Subscribe to the events BEFORE the bridges start.</summary>
        public void Load(SaveData data)
        {
            xp = data != null ? data.xp : 0.0;
            board = OrderBoard.FromSave(data?.orders, Mathf.Max(1, balance.orderSlots));
            foreach (BridgeManager b in bridges) b.Built += OnBridgeBuilt;
        }

        /// <summary>Gives orders to empty slots. Call it after the bridges have started (the orders depend on them).</summary>
        public void Begin()
        {
            started = true;
            board.NormalizeClock(TripManager.NowSeconds());
            ClaimBridgeXp(); // only if a reward was not given before the game closed
            Refill();
        }

        public void OnResumed()
        {
            if (!started) return;
            board.NormalizeClock(TripManager.NowSeconds());
            Refill();
        }

        /// <summary>Copies xp and the orders into the save data.</summary>
        public void WriteTo(SaveData data)
        {
            data.xp = xp;
            data.orders = board.ToSave();
        }

        OrderContext Context()
        {
            // Orders with a resource come only after a bridge gives that resource.
            bool nuts = false, apples = false;
            foreach (BridgeManager b in bridges)
            {
                List<string> sources = b.Sources();
                nuts |= sources.Contains(SourceIds.TwigDam);
                apples |= sources.Contains(SourceIds.LogDam);
            }
            return new OrderContext { Level = Level, DamBuilt = nuts, LogDamBuilt = apples };
        }

        static long NowUtc()
        {
            return (long)Math.Floor(TripManager.NowSeconds());
        }

        void Refill()
        {
            if (board.Refill(NowUtc(), balance.GetOrderTemplates(), Context(), random, balance.orderRefillSeconds))
                saveSystem.SaveNow();
        }

        void Update()
        {
            if (!started || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckInterval;
            Refill();
        }

        public bool Deliver(int index)
        {
            if (!board.TryDeliver(index, wallet.Store, NowUtc(), balance.orderRefillSeconds, out double reward, out string error))
            {
                Debug.LogWarning("Orders: could not deliver: " + error);
                return false;
            }
            GainXp(reward);
            return true;
        }

        public bool Skip(int index)
        {
            if (!board.TrySkip(index, NowUtc(), balance.orderSkipCooldownSeconds, out string error))
            {
                Debug.LogWarning("Orders: could not skip: " + error);
                return false;
            }
            saveSystem.SaveNow();
            return true;
        }

        void OnBridgeBuilt(bool live) => ClaimBridgeXp();

        void ClaimBridgeXp()
        {
            foreach (BridgeManager b in bridges)
            {
                int before = Level;
                double reward = b.ClaimXp();
                if (reward <= 0.0) continue;
                xp = XpLogic.AddXp(xp, reward);
                AnnounceXp(reward, before);
                saveSystem.SaveNow(); // keeps the xp and the "reward given" mark together
            }
        }

        /// <summary>Debug: adds xp through the normal path (banners, save).</summary>
        public void AddXpDebug(double amount)
        {
            GainXp(amount);
            Debug.Log("Debug: added " + amount + " XP. Level " + Level + ", xp " + xp);
        }

        void GainXp(double amount)
        {
            int before = Level;
            xp = XpLogic.AddXp(xp, amount);
            AnnounceXp(amount, before);
            saveSystem.SaveNow();
        }

        void AnnounceXp(double amount, int levelBefore)
        {
            // The level messages come first, so they are not hidden behind the "+XP" message in the banner queue.
            int after = Level;
            if (after > levelBefore)
            {
                LevelUp?.Invoke(after);
                if (SlotsForLevel(after) > SlotsForLevel(levelBefore)) SlotUnlocked?.Invoke();
            }
            XpGained?.Invoke(amount);
        }

        void OnDestroy()
        {
            foreach (BridgeManager b in bridges)
            {
                if (b != null) b.Built -= OnBridgeBuilt;
            }
        }
    }
}
