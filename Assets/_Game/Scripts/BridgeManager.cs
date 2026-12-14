using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Connects the rules of one bridge (BridgeLogic) with the game: wood, the toll resources, beavers, saving and the
    /// clock. There is one BridgeManager for each bridge; the numbers of its levels are in GameBalance.
    /// A bridge is built and upgraded by beavers (the same beavers as the trips use) in real UTC time,
    /// so it also builds and collects tolls while the game is closed. During an upgrade it cannot be used: no animals, no toll.
    /// </summary>
    public class BridgeManager : BuildingManager
    {
        const float CheckInterval = 0.2f;

        GameBalanceData balance;
        WoodWallet wallet;
        SaveSystem saveSystem;
        TripManager trips;
        IList<BridgeLevel> levels;
        int index;
        BridgeData bridge = new BridgeData();
        float nextCheck;
        bool started;
        readonly DeckWait deck = new DeckWait();

        /// <summary>How many animals are on the bridge and its ramps (set by the visuals). Null = none.</summary>
        public Func<int> DeckAnimals;
        /// <summary>The animals on the bridge have to vanish now.</summary>
        public event Action DeckMustClear;
        int OnDeck => DeckAnimals == null ? 0 : DeckAnimals();
        /// <summary>An upgrade runs and its builder waits for the animals to leave.</summary>
        public bool WaitingForAnimals => BridgeLogic.BuilderMustWait(bridge, OnDeck);

        /// <summary>The player started a construction (in the running game).</summary>
        public event Action BuildStarted;
        /// <summary>A construction is finished. live = false when it ended while the game was closed.</summary>
        public event Action<bool> Built;
        // Tolls are switched off (GameBalance tollEnabled = false); this handling stays in the code.
        // TollPaid is also raised without tolls: it makes an animal walk for each crossing.
        /// <summary>One animal paid the toll right now (in the running game): the animal and the amounts by ResourceType.</summary>
        public event Action<string, double[]> TollPaid;
        /// <summary>Several tolls at once (after the game was closed or paused): the amounts by ResourceType.</summary>
        public event Action<double[]> TollSummary;

        /// <summary>Gives the player level (set by the session). Null = no requirement.</summary>
        public Func<int> LevelProvider;
        public int PlayerLevel => LevelProvider == null ? int.MaxValue : LevelProvider();

        /// <summary>Gives the number of free task slots (set by the session). Null = no limit.</summary>
        public Func<int> FreeSlotsProvider;
        public int FreeSlots => FreeSlotsProvider == null ? int.MaxValue : FreeSlotsProvider();

        public int Index => index;
        public string Name => "Bridge " + (index + 1);
        public override BuildingData Building => bridge;
        protected override void Save() => saveSystem.SaveNow();
        protected override double MaxTaskSeconds => balance.maxBuildSeconds;
        protected override double LongTaskSeconds => balance.longTimerThresholdSeconds;
        /// <summary>The finished level (0 = not built).</summary>
        public int Level => bridge.level;
        public int TargetLevel => bridge.targetLevel;
        public BridgePhase Phase => bridge.Phase;
        public bool Boosted => bridge.boosted;
        public int BuilderCount => bridge.builderIds.Count;
        public long CrossingCount => bridge.crossings;
        public long LastCrossingUtc => bridge.lastCrossingUtc;
        /// <summary>The wood the player has now.</summary>
        public double OwnedWood => wallet.Store.Get(ResourceType.Wood);
        /// <summary>The level that can be built next, or null.</summary>
        public BridgeLevel Next => BridgeLogic.NextLevel(levels, bridge);
        /// <summary>The player level the next bridge level asks for (0 if there is none).</summary>
        public int NextRequiredLevel => Next == null ? 0 : BridgeLogic.RequiredPlayerLevel(Next, balance.StorageCapacity);
        /// <summary>The most wood the player can keep now.</summary>
        public double WoodLimit => wallet.Store.Capacity(ResourceType.Wood);
        /// <summary>The level the bridge works at, or null while not built.</summary>
        public BridgeLevel Current => BridgeLogic.ForLevel(levels, bridge.level);
        public TollAnimal[] Animals => BridgeLogic.Animals(Current);
        public int Stages => Mathf.Max(1, balance.constructionStages);
        public float CrossingInterval => Current == null ? 1f : Mathf.Max(1f, Current.tollIntervalSeconds);
        public float BoostFactor => balance.boostRemainingFactor;
        public bool TollEnabled => balance.tollEnabled;
        public int FreeBeavers => trips.Logic.FreeCount;

        /// <summary>Progress of the construction 0..1 (1 when built).</summary>
        public double Progress => BridgeLogic.BuildProgress(bridge, TripManager.NowSeconds());

        /// <summary>How many stages of the construction are done (0..Stages).</summary>
        public int Stage => ConstructionMath.Stage(Progress, Stages, bridge.Phase == BridgePhase.Built);

        public void Init(GameBalanceData balanceData, WoodWallet woodWallet, SaveSystem save, TripManager tripManager, int bridgeIndex)
        {
            balance = balanceData;
            levels = balanceData.GetBridgeLevels();
            wallet = woodWallet;
            saveSystem = save;
            trips = tripManager;
            index = bridgeIndex;
        }

        /// <summary>Time of the next level with this many builders (the first free beavers).</summary>
        public double BuildSecondsFor(int builders)
        {
            BridgeLevel next = Next;
            return next == null ? 0.0 : Math.Min(balance.maxBuildSeconds,
                BridgeLogic.BuildSecondsFor(next.buildSeconds, trips.Logic.PreviewBuildPower(builders), balance.buildPowerExponent));
        }

        /// <summary>A copy of the bridge state for the save file.</summary>
        public BridgeData Snapshot()
        {
            return bridge.Copy();
        }

        /// <summary>Gives the xp of the reached levels that was not given yet (only once).</summary>
        public double ClaimXp()
        {
            return BridgeLogic.ClaimXp(bridge, levels);
        }

        /// <summary>The resource sources this bridge has given.</summary>
        public List<string> Sources()
        {
            return BridgeLogic.Sources(bridge, levels);
        }

        /// <summary>Starts from a save (null = new game). The trips must have started already.</summary>
        public void Begin(SaveData data)
        {
            bool saved = data != null && data.bridges != null && index < data.bridges.Count && data.bridges[index] != null;
            bridge = saved ? data.bridges[index].Copy() : new BridgeData();
            BridgeLogic.Reconcile(bridge, trips.Logic, levels);
            started = true;
            Tick(false);
        }

        public void OnResumed()
        {
            if (started) Tick(false);
        }

        bool MayFinish => TimeRules.MayCollect(bridge.buildTotalSeconds, balance.longTimerThresholdSeconds, GameClock.Confirmed);

        /// <summary>A long construction is over, but the time is not confirmed: it waits.</summary>
        public bool NeedsConnection => Phase == BridgePhase.Building && RemainingBuildSeconds() <= 0.0 && !MayFinish;

        public double RemainingBuildSeconds()
        {
            return BridgeLogic.BuildRemaining(bridge, TripManager.NowSeconds());
        }

        /// <summary>Sends builders, pays the wood and builds the next level. False and the reason if it is not possible.</summary>
        public bool TryBuild(int builders, out string error)
        {
            if (started) Tick(true); // the tolls up to now are counted first
            long now = (long)Math.Floor(TripManager.NowSeconds());
            if (!BridgeLogic.TryStartBuild(bridge, wallet.Store, trips.Logic, levels, builders, PlayerLevel, now, out error,
                                           balance.buildPowerExponent, FreeSlots, balance.StorageCapacity))
                return false;
            // No construction is longer than the limit, whatever the numbers of a level say.
            if (bridge.buildTotalSeconds > balance.maxBuildSeconds)
            {
                bridge.buildEndUtc = bridge.buildStartUtc + (long)balance.maxBuildSeconds;
                bridge.buildTotalSeconds = (long)balance.maxBuildSeconds;
            }
            saveSystem.SaveNow();
            BuildStarted?.Invoke();
            return true;
        }

        public bool Boost()
        {
            if (!BridgeLogic.TryBoost(bridge, TripManager.NowSeconds(), balance.boostRemainingFactor, out string error))
            {
                Debug.LogWarning("Bridge: could not boost: " + error);
                return false;
            }
            saveSystem.SaveNow();
            return true;
        }

        void Update()
        {
            if (!started || Connection.Stopped || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckInterval;
            Tick(true);
        }

        // live = the game is running normally (a single crossing is shown as an animal).
        void Tick(bool live)
        {
            double now = TripManager.NowSeconds();
            BridgeLogic.NormalizeClock(bridge, now);
            var room = new double[ResourceWallet.TypeCount];
            for (int i = 0; i < room.Length; i++) room[i] = wallet.Store.Free((ResourceType)i);
            // An upgrade ends only on an empty bridge. After a pause or a load nothing is waited for.
            if (live)
            {
                deck.Look(BridgeLogic.IsUpgrade(bridge), OnDeck > 0, now);
                if (deck.Expired(now, balance.waitForClearMaxSeconds)) DeckMustClear?.Invoke();
            }
            else
            {
                deck.Forget();
                if (BridgeLogic.IsUpgrade(bridge) && bridge.buildEndUtc <= now) DeckMustClear?.Invoke();
            }
            BridgeAdvance result = BridgeLogic.Advance(bridge, now, levels, balance.bridgeOfflineCapHours, trips.Logic, room, deck, balance.tollEnabled, MayFinish);

            double sum = 0.0;
            for (int i = 0; i < result.Amounts.Length; i++)
            {
                wallet.Store.Add((ResourceType)i, result.Amounts[i]);
                sum += result.Amounts[i];
            }
            if (result.Finished || result.Total > 0) saveSystem.SaveNow();
            if (result.Finished) Built?.Invoke(live);

            // Without tolls an animal still walks for each crossing: just for the look.
            if (live && result.Total == 1 && !string.IsNullOrEmpty(result.Animal) && (sum > 0.0 || !balance.tollEnabled))
                TollPaid?.Invoke(result.Animal, result.Amounts);
            else if (sum > 0.0) TollSummary?.Invoke(result.Amounts);
        }
    }
}
