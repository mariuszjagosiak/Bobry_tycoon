using System;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Connects the rules of one dam (DamLogic) with the game: wood, the toll resources, beavers, saving and the clock.
    /// There is one DamManager for each dam; its numbers are in Spec.
    /// The dam is built by beavers (the same beavers as the trips use) and works in real UTC time,
    /// so it also builds and collects tolls while the game is closed.
    /// </summary>
    public class DamManager : MonoBehaviour
    {
        const float CheckInterval = 0.2f;

        GameBalanceData balance;
        WoodWallet wallet;
        SaveSystem saveSystem;
        TripManager trips;
        DamSpec spec;
        DamData dam = new DamData();
        float nextCheck;
        bool started;

        /// <summary>The player started the construction (in the running game).</summary>
        public event Action BuildStarted;
        /// <summary>The construction is finished. live = false when it ended while the game was closed.</summary>
        public event Action<bool> Built;
        /// <summary>One animal paid the toll right now (in the running game): the animal and the amounts by ResourceType.</summary>
        public event Action<int, double[]> TollPaid;
        /// <summary>Several tolls at once (after the game was closed or paused): the amounts by ResourceType.</summary>
        public event Action<double[]> TollSummary;

        /// <summary>Gives the player level (set by the session). Null = everything is unlocked.</summary>
        public Func<int> LevelProvider;
        public bool IsUnlocked => LevelProvider == null || DamLogic.IsUnlocked(dam, LevelProvider(), spec.UnlockLevel);

        public DamSpec Spec => spec;
        public string Id => spec.Id;
        public string Name => spec.Name;
        public DamPhase Phase => dam.phase;
        public bool Boosted => dam.boosted;
        public int BuilderCount => dam.builderIds.Count;
        public long CrossingCount => dam.crossings;
        public long LastCrossingUtc => dam.lastCrossingUtc;
        public double Cost => spec.WoodCost;
        public int Stages => Mathf.Max(1, balance.constructionStages);
        public float CrossingInterval => Mathf.Max(1f, (float)spec.CrossingInterval);
        public float BoostFactor => balance.boostRemainingFactor;
        public int FreeBeavers => trips.Logic.FreeCount;
        public int MaxBuilders => spec.MaxBuilders;

        /// <summary>Gives the number of free task slots (set by the session). Null = no limit.</summary>
        public System.Func<int> FreeSlotsProvider;
        public int FreeSlots => FreeSlotsProvider == null ? int.MaxValue : FreeSlotsProvider();

        /// <summary>Progress of the construction 0..1 (1 when built).</summary>
        public double Progress => DamLogic.BuildProgress(dam, TripManager.NowSeconds());

        /// <summary>How many stages of the construction are done (0..Stages).</summary>
        public int Stage => ConstructionMath.Stage(Progress, Stages, dam.phase == DamPhase.Built);

        public void Init(GameBalanceData balanceData, WoodWallet woodWallet, SaveSystem save, TripManager tripManager, string damId)
        {
            balance = balanceData;
            spec = balanceData.GetDamSpec(damId);
            wallet = woodWallet;
            saveSystem = save;
            trips = tripManager;
        }

        /// <summary>Time of the construction with this many builders (the first free beavers).</summary>
        public double BuildSecondsFor(int builders)
        {
            return DamLogic.BuildSecondsFor(spec.BuildSeconds, trips.Logic.PreviewBuildPower(builders), balance.buildPowerExponent);
        }

        /// <summary>A copy of the dam state for the save file.</summary>
        public DamData Snapshot()
        {
            return dam.Copy();
        }

        /// <summary>Starts from a save (null = new game). The trips must have started already.</summary>
        public void Begin(SaveData data)
        {
            DamData saved = data == null ? null : data.GetDam(spec.Id);
            dam = saved != null ? saved.Copy() : new DamData();
            DamLogic.Reconcile(dam, trips.Logic, spec.BuildSeconds);
            started = true;
            Tick(false);
        }

        public void OnResumed()
        {
            if (started) Tick(false);
        }

        public double RemainingBuildSeconds()
        {
            return DamLogic.BuildRemaining(dam, TripManager.NowSeconds());
        }

        /// <summary>Sends builders, pays the wood and starts building. False and the reason if it is not possible.</summary>
        public bool TryBuild(int builders, out string error)
        {
            if (!IsUnlocked) { error = "locked"; return false; }
            long now = (long)Math.Floor(TripManager.NowSeconds());
            if (!DamLogic.TryStartBuild(dam, wallet.Store, trips.Logic, builders, spec.WoodCost, now,
                                        spec.BuildSeconds, out error,
                                        balance.buildPowerExponent, spec.MaxBuilders, FreeSlots))
                return false;
            saveSystem.SaveNow();
            BuildStarted?.Invoke();
            return true;
        }

        public bool Boost()
        {
            if (!DamLogic.TryBoost(dam, TripManager.NowSeconds(), balance.boostRemainingFactor, out string error))
            {
                Debug.LogWarning("Dam: could not boost: " + error);
                return false;
            }
            saveSystem.SaveNow();
            return true;
        }

        void Update()
        {
            if (!started || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckInterval;
            Tick(true);
        }

        // live = the game is running normally (a single crossing is shown as an animal).
        void Tick(bool live)
        {
            double now = TripManager.NowSeconds();
            DamLogic.NormalizeClock(dam, now);

            if (DamLogic.TryFinishBuild(dam, now, trips.Logic))
            {
                saveSystem.SaveNow();
                Built?.Invoke(live);
            }

            if (dam.phase != DamPhase.Built) return;

            CrossingResult result = DamLogic.Apply(dam, now, CrossingInterval, spec.CapHours, spec.Animals);
            if (result.Total == 0) return;

            double sum = 0.0;
            for (int i = 0; i < result.Amounts.Length; i++)
            {
                wallet.Store.Add((ResourceType)i, result.Amounts[i]);
                sum += result.Amounts[i];
            }
            saveSystem.SaveNow();

            if (live && result.Total == 1) TollPaid?.Invoke(result.FirstAnimal, result.Amounts);
            else if (sum > 0.0) TollSummary?.Invoke(result.Amounts);
        }
    }
}
