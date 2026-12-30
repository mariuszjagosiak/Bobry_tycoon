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
        public event Action<ResourceType, double, bool> GoodsReturned;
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

        /// <summary>How many beavers share one house (the houses of the village follow the number of beavers).</summary>
        public GameBalanceData Balance => balance;

        public int BeaversPerHouse => balance != null ? Mathf.Max(1, balance.beaversPerHouse) : 5;

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>The Dev panel and scenarios: this many more basic beavers (there is no limit of the population in the balance).</summary>
        public void DevAddBeavers(int extra) => DevSetBeavers((logic != null ? logic.Beavers.Count : 0) + Mathf.Max(0, extra));

        /// <summary>Scenarios: the village has this many beavers (new ones are basic beavers; only free ones are taken away).</summary>
        public void DevSetBeavers(int count)
        {
            if (logic == null) return;
            while (logic.Beavers.Count < count)
            {
                int id = 0;
                foreach (Beaver b in logic.Beavers) id = Mathf.Max(id, b.id + 1);
                logic.Beavers.Add(new Beaver { id = id, capacity = balance.basicBeaverCapacity, buildPower = balance.basicBeaverBuildPower });
            }
            for (int i = logic.Beavers.Count - 1; i >= 0 && logic.Beavers.Count > count; i--)
                if (logic.Beavers[i].IsFree) logic.Beavers.RemoveAt(i);
        }
#endif
        public float TripSeconds => Mathf.Max(1f, balance.tripDurationSeconds);
        public float BoostFactor => balance.boostRemainingFactor;
        public double PreviewLoad(int count, ResourceType goods) => logic.PreviewLoad(count) * ShareFor(count, goods);

        /// <summary>The Forester's Nursery (set by the game): more wood and shorter trips to the forest.</summary>
        public ForesterManager Forester;

        /// <summary>The seconds of a trip that starts now. TripSeconds is the longest one.</summary>
        public float SecondsFor(ResourceType goods) =>
            goods == ResourceType.Wood && Forester != null ? Mathf.Max(1f, (float)Math.Round(TripSeconds * ForesterLogic.TimeFactor(Forester.Data, Forester.Rules))) : TripSeconds;

        // The part of its capacity a group carries; a trip keeps it, so an upgrade changes only the trips that start later.
        double ShareFor(int count, ResourceType goods)
        {
            double share = Share(goods);
            if (goods != ResourceType.Wood || Forester == null) return share;
            int places = ForesterLogic.PlacesFor(Forester.Data, Forester.Rules, logic.BeaversOut(goods, NowSeconds()), count);
            return share * ForesterLogic.LoadFactor(Forester.Data, Forester.Rules, logic.PreviewLoad(places), logic.PreviewLoad(count));
        }
        /// <summary>Has the player a source of this resource (set by the game).</summary>
        public Func<ResourceType, bool> Available;
        public bool IsFull(ResourceType type) => wallet.Store.IsFull(type);
        double Share(ResourceType type) => balance.ExpeditionShare(type);
        /// <summary>A trip can fetch this resource now (its place is open).</summary>
        public bool CanFetch(ResourceType type) => Share(type) > 0.0 && (type == ResourceType.Wood || (Available != null && Available(type)));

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

        /// <summary>Sends count free beavers for this resource. False (and a warning) if it is not possible.</summary>
        public bool Send(int count, ResourceType goods)
        {
            if (!CanFetch(goods) || IsFull(goods)) return false;
            long now = (long)Math.Floor(NowSeconds());
            if (!logic.TrySend(count, now, (long)Math.Round(SecondsFor(goods)), out Trip trip, out string error,
                              balance.forestMaxBeavers, FreeSlots, goods, ShareFor(count, goods)))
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

        /// <summary>The beavers are back but the store has no room for what they carry (not: they wait for the internet).</summary>
        public bool WaitsForRoom(Trip trip) => IsWaiting(trip) && !NeedsConnection(trip) && wallet.Store.IsFull(trip.resource);

        /// <summary>The trip is over, but it is a long one and the time is not confirmed.</summary>
        public bool NeedsConnection(Trip trip) => IsWaiting(trip) && !MayCollect(trip);

        bool MayCollect(Trip trip) => TimeRules.MayCollect(Math.Max(trip.endUtc - trip.startUtc, (long)TripSeconds),
                                                           balance.longTimerThresholdSeconds, GameClock.Confirmed);

        // Also called while loads wait: they go in as soon as there is room.
        void FinishDue(bool animate)
        {
            var rooms = new double[ResourceWallet.TypeCount];
            for (int i = 0; i < rooms.Length; i++) rooms[i] = wallet.Store.Free((ResourceType)i);
            TripDelivery delivery = logic.Deliver(NowSeconds(), rooms, MayCollect);
            if (!delivery.Changed) return;

            // The load goes into the store at once and is saved, so nothing is lost if the game closes now.
            for (int i = 0; i < delivery.StoredBy.Length; i++) wallet.Store.Add((ResourceType)i, delivery.StoredBy[i]);
            saveSystem.SaveNow();

            foreach (Trip trip in delivery.Arrived) TripReturned?.Invoke(trip, animate);
            for (int i = 0; i < delivery.StoredBy.Length; i++)
                if (delivery.StoredBy[i] > 0.0) GoodsReturned?.Invoke((ResourceType)i, delivery.StoredBy[i], animate);
            if (delivery.Arrived.Exists(t => logic.Trips.Contains(t) && wallet.Store.IsFull(t.resource))) StorageWaiting?.Invoke();
        }
    }
}
