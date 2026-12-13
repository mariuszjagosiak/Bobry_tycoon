using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Connects the trip rules (TripLogic) with the game: the wood store, saving and the clock.
    /// Trips use real UTC time, so they also finish while the game is closed.
    /// </summary>
    public class TripManager : MonoBehaviour
    {
        // How often the game looks for finished trips (seconds).
        const float CheckInterval = 0.2f;

        GameBalanceData balance;
        WoodWallet wallet;
        SaveSystem saveSystem;
        TripLogic logic;
        float nextCheck;

        /// <summary>A trip was started by the player.</summary>
        public event Action<Trip> TripStarted;
        /// <summary>A trip came back. animate = false when it ended while the game was closed.</summary>
        public event Action<Trip, bool> TripReturned;
        /// <summary>Wood came back from one or more trips (total, animate).</summary>
        public event Action<double, bool> WoodReturned;
        /// <summary>Beavers came back and their wood does not fit.</summary>
        public event Action StorageWaiting;

        public static double NowSeconds()
        {
            // The trusted time, never the clock of the device alone; it stands still while the game is stopped.
            return Connection.Gate == null ? GameClock.Now : Connection.Gate.GameTime(GameClock.Now);
        }

        /// <summary>The beavers and trips. The Twig Dam builders share the same beavers.</summary>
        public TripLogic Logic => logic;
        public IReadOnlyList<Trip> Trips => logic.Trips;
        public int FreeCount => logic.FreeCount;
        public float TripSeconds => Mathf.Max(1f, balance.tripDurationSeconds);
        public float BoostFactor => balance.boostRemainingFactor;
        public double PreviewLoad(int count) => logic.PreviewLoad(count);
        public int MaxBeavers => balance.forestMaxBeavers;

        /// <summary>Gives the number of free task slots (set by the session). Null = no limit.</summary>
        public Func<int> FreeSlotsProvider;
        public int FreeSlots => FreeSlotsProvider == null ? int.MaxValue : FreeSlotsProvider();

        public void Init(GameBalanceData balanceData, WoodWallet woodWallet, SaveSystem save)
        {
            balance = balanceData;
            wallet = woodWallet;
            saveSystem = save;
        }

        /// <summary>
        /// Starts the trip system from a save (null = new game). Trips that ended while the game was off
        /// are finished here: the wood is added at once. Subscribe to the events BEFORE calling this.
        /// </summary>
        public void Begin(SaveData data)
        {
            int startCount = Mathf.Min(balance.startBeavers, balance.GetPopulationCap());
            logic = TripLogic.FromSave(data, startCount, balance.basicBeaverCapacity, balance.basicBeaverBuildPower);
            logic.NormalizeClock(NowSeconds(), TripSeconds);
            FinishDue(false);
            saveSystem.SaveNow(); // also writes old (version 1) saves as version 2
        }

        /// <summary>The game was paused and now continues: finish the trips that ended meanwhile.</summary>
        public void OnResumed()
        {
            if (logic == null) return;
            logic.NormalizeClock(NowSeconds(), TripSeconds);
            FinishDue(false);
        }

        /// <summary>What goes into save.json.</summary>
        public SaveData Snapshot()
        {
            return logic == null ? null : logic.ToSave(wallet.Wood, (long)Math.Floor(NowSeconds()));
        }

        /// <summary>No new trip starts while the wood store is full.</summary>
        public bool StorageFull => !StorageRules.CanStartTrip(wallet.Store);

        public bool IsRunning(Trip trip)
        {
            return logic != null && logic.Trips.Contains(trip);
        }

        /// <summary>The beavers are back and hold wood that does not fit.</summary>
        public bool IsWaiting(Trip trip) => TripLogic.IsWaiting(trip, NowSeconds());

        public int RunningCount => logic == null ? 0 : logic.RunningCount(NowSeconds());

        public double RemainingSeconds(Trip trip)
        {
            return TripLogic.RemainingSeconds(trip, NowSeconds(), TripSeconds);
        }

        /// <summary>Sends count free beavers to the forest. False (and a warning) if it is not possible.</summary>
        public bool Send(int count)
        {
            if (StorageFull) return false;
            long now = (long)Math.Floor(NowSeconds());
            if (!logic.TrySend(count, now, (long)Math.Round(TripSeconds), out Trip trip, out string error,
                              balance.forestMaxBeavers, FreeSlots))
            {
                Debug.LogWarning("Trip: could not send beavers: " + error);
                return false;
            }
            saveSystem.SaveNow();
            TripStarted?.Invoke(trip);
            return true;
        }

        /// <summary>The (for now fake) ad was watched: shortens the trip. One boost per trip.</summary>
        public bool Boost(Trip trip)
        {
            if (!logic.TryBoost(trip, NowSeconds(), balance.boostRemainingFactor, TripSeconds, out string error))
            {
                Debug.LogWarning("Trip: could not boost: " + error);
                return false;
            }
            saveSystem.SaveNow();
            return true;
        }

        void Update()
        {
            if (logic == null || Connection.Stopped || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckInterval;
            FinishDue(true);
        }

        /// <summary>The trip is over, but it is a long one and the time is not confirmed.</summary>
        public bool NeedsConnection(Trip trip) => IsWaiting(trip) && !MayCollect(trip);

        bool MayCollect(Trip trip) => TimeRules.MayCollect(Math.Max(trip.endUtc - trip.startUtc, (long)TripSeconds),
                                                           balance.longTimerThresholdSeconds, GameClock.Confirmed);

        // Also called while loads wait: they go in as soon as there is room.
        void FinishDue(bool animate)
        {
            TripDelivery delivery = logic.Deliver(NowSeconds(), wallet.Store.Free(ResourceType.Wood), MayCollect);
            if (!delivery.Changed) return;

            // The wood goes into the store at once and is saved, so nothing is lost if the game closes now.
            if (delivery.Stored > 0.0) wallet.Add(delivery.Stored);
            saveSystem.SaveNow();

            foreach (Trip trip in delivery.Arrived) TripReturned?.Invoke(trip, animate);
            if (delivery.Stored > 0.0) WoodReturned?.Invoke(delivery.Stored, animate);
            if (delivery.Arrived.Exists(t => logic.Trips.Contains(t)) && wallet.Store.IsFull(ResourceType.Wood)) StorageWaiting?.Invoke();
        }
    }
}
