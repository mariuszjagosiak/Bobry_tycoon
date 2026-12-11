using System;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Connects the Twig Dam rules (DamLogic) with the game: wood, acorns, nuts, saving and the clock.
    /// The dam uses real UTC time, so it also builds and collects tolls while the game is closed.
    /// </summary>
    public class DamManager : MonoBehaviour
    {
        const float CheckInterval = 0.2f;

        GameBalanceData balance;
        WoodWallet wallet;
        SaveSystem saveSystem;
        DamData dam = new DamData();
        float nextCheck;
        bool started;

        /// <summary>The construction is finished. live = false when it ended while the game was closed.</summary>
        public event Action<bool> Built;
        /// <summary>One animal paid the toll right now (in the running game).</summary>
        public event Action<bool, ResourceType, double> TollPaid; // (isMouse, resource, amount)
        /// <summary>Several tolls at once (after the game was closed or paused): acorns, nuts.</summary>
        public event Action<double, double> TollSummary;

        public DamPhase Phase => dam.phase;
        public bool Boosted => dam.boosted;
        public long CrossingCount => dam.crossings;
        public long LastCrossingUtc => dam.lastCrossingUtc;
        public double Cost => balance.twigDamWoodCost;
        public float BuildSeconds => Mathf.Max(1f, balance.twigDamBuildSeconds);
        public float CrossingInterval => Mathf.Max(1f, balance.crossingIntervalSeconds);
        public double MouseToll => balance.mouseTollAcorns;
        public double SquirrelToll => balance.squirrelTollNuts;
        public float BoostFactor => balance.boostRemainingFactor;
        public bool CanAfford => wallet.Store.CanAfford(ResourceType.Wood, balance.twigDamWoodCost);

        public void Init(GameBalanceData balanceData, WoodWallet woodWallet, SaveSystem save)
        {
            balance = balanceData;
            wallet = woodWallet;
            saveSystem = save;
        }

        /// <summary>A copy of the dam state for the save file.</summary>
        public DamData Snapshot()
        {
            return dam.Copy();
        }

        /// <summary>Starts from a save (null = new game). Finishes what happened while the game was closed.</summary>
        public void Begin(SaveData data)
        {
            dam = data != null && data.dam != null ? data.dam.Copy() : new DamData();
            started = true;
            Tick(false);
        }

        public void OnResumed()
        {
            if (started) Tick(false);
        }

        public double RemainingBuildSeconds()
        {
            return DamLogic.BuildRemaining(dam, TripManager.NowSeconds(), BuildSeconds);
        }

        /// <summary>Pays the wood and starts building. False and the reason if it is not possible.</summary>
        public bool TryBuild(out string error)
        {
            long now = (long)Math.Floor(TripManager.NowSeconds());
            if (!DamLogic.TryStartBuild(dam, wallet.Store, balance.twigDamWoodCost, now, (long)Math.Round(BuildSeconds), out error))
                return false;
            saveSystem.SaveNow();
            return true;
        }

        public bool Boost()
        {
            if (!DamLogic.TryBoost(dam, TripManager.NowSeconds(), balance.boostRemainingFactor, BuildSeconds, out string error))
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
            DamLogic.NormalizeClock(dam, now, BuildSeconds);

            if (DamLogic.TryFinishBuild(dam, now))
            {
                saveSystem.SaveNow();
                Built?.Invoke(live);
            }

            if (dam.phase != DamPhase.Built) return;

            CrossingResult result = DamLogic.Apply(dam, now, CrossingInterval, balance.damOfflineCapHours,
                                                   balance.mouseTollAcorns, balance.squirrelTollNuts);
            if (result.Total == 0) return;

            wallet.Store.Add(ResourceType.Acorns, result.Acorns);
            wallet.Store.Add(ResourceType.Nuts, result.Nuts);
            saveSystem.SaveNow();

            if (live && result.Total == 1)
            {
                if (result.FirstIsMouse) TollPaid?.Invoke(true, ResourceType.Acorns, result.Acorns);
                else TollPaid?.Invoke(false, ResourceType.Nuts, result.Nuts);
            }
            else if (result.Acorns > 0.0 || result.Nuts > 0.0)
            {
                TollSummary?.Invoke(result.Acorns, result.Nuts);
            }
        }
    }
}
