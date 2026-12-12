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
        DamManager twigDam;
        DamManager logDam;
        TripManager trips;
        OrderBoard board;
        System.Random random = new System.Random();
        double xp;
        bool damXpGranted;
        bool logDamXpGranted;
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

        public int SlotsForLevel(int level) => TaskSlotLogic.SlotsForLevel(level, balance.taskSlotUnlockLevels);
        public int TotalSlots => SlotsForLevel(Level);
        public int UsedSlots => TaskSlotLogic.Used(trips.Logic == null ? 0 : trips.Logic.Trips.Count, Building(twigDam) + Building(logDam));
        static int Building(DamManager d) => d.Phase == DamPhase.Building ? 1 : 0;
        public int FreeSlots => TaskSlotLogic.Free(TotalSlots, UsedSlots);

        public void Init(GameBalanceData balanceData, WoodWallet woodWallet, SaveSystem save, DamManager twig, DamManager log, TripManager tripManager)
        {
            trips = tripManager;
            balance = balanceData;
            wallet = woodWallet;
            saveSystem = save;
            twigDam = twig;
            logDam = log;
        }

        /// <summary>Loads xp and the orders from the save. Subscribe to the events and the dam BEFORE the dam starts.</summary>
        public void Load(SaveData data)
        {
            xp = data != null ? data.xp : 0.0;
            damXpGranted = data != null && data.damXpGranted;
            logDamXpGranted = data != null && data.logDamXpGranted;
            board = OrderBoard.FromSave(data?.orders, Mathf.Max(1, balance.orderSlots));
            twigDam.Built += OnTwigDamBuilt;
            logDam.Built += OnLogDamBuilt;
        }

        /// <summary>Gives orders to empty slots. Call it after the dam has started (the orders depend on it).</summary>
        public void Begin()
        {
            started = true;
            board.NormalizeClock(TripManager.NowSeconds());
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
            data.damXpGranted = damXpGranted;
            data.logDamXpGranted = logDamXpGranted;
            data.orders = board.ToSave();
        }

        OrderContext Context()
        {
            return new OrderContext { Level = Level, DamBuilt = twigDam.Phase == DamPhase.Built,
                                      LogDamBuilt = logDam.Phase == DamPhase.Built };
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

        void OnTwigDamBuilt(bool live) => GrantDamXp(ref damXpGranted, twigDam.Spec.BuiltXp);

        void OnLogDamBuilt(bool live) => GrantDamXp(ref logDamXpGranted, logDam.Spec.BuiltXp);

        void GrantDamXp(ref bool granted, double reward)
        {
            int before = Level;
            double given = XpLogic.TryGrantDamXp(ref granted, ref xp, true, reward);
            if (given > 0.0) AnnounceXp(given, before);
            saveSystem.SaveNow(); // the dam saves too, this one also keeps the xp and the "reward given" mark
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
            if (twigDam != null) twigDam.Built -= OnTwigDamBuilt;
            if (logDam != null) logDam.Built -= OnLogDamBuilt;
        }
    }
}
