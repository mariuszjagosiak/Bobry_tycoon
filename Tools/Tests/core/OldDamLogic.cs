using System;
using BeaverTown;
using System.Collections.Generic;

namespace Old
{
    public enum DamPhase { NotBuilt = 0, Building = 1, Built = 2 }

    /// <summary>The ids of the dams.</summary>
    public static class DamIds
    {
        public const string Twig = "twig";
        public const string Log = "log";
    }

    /// <summary>One thing an animal pays when it crosses a dam.</summary>
    public struct TollPart
    {
        public ResourceType Resource;
        public double Amount;

        public TollPart(ResourceType resource, double amount)
        {
            Resource = resource;
            Amount = amount;
        }
    }

    /// <summary>A kind of animal that crosses a dam and pays.</summary>
    public class TollAnimal
    {
        public string Name;
        public TollPart[] Pays;

        public TollAnimal(string name, params TollPart[] pays)
        {
            Name = name;
            Pays = pays;
        }
    }

    /// <summary>The numbers of one dam (they come from GameBalance).</summary>
    public class DamSpec
    {
        public string Id;
        public string Name;
        /// <summary>The building site shows up from this player level on.</summary>
        public int UnlockLevel = 1;
        public double WoodCost;
        /// <summary>Build time for one beaver of power 1.0.</summary>
        public double BuildSeconds;
        public int MaxBuilders;
        public double BuiltXp;
        public double CrossingInterval;
        public double CapHours;
        /// <summary>The animals cross in turns, in this order.</summary>
        public TollAnimal[] Animals;
    }

    /// <summary>The state of one dam. Times are UTC seconds since 1970.</summary>
    [Serializable]
    public class DamData
    {
        public DamPhase phase = DamPhase.NotBuilt;
        /// <summary>The beavers that build the dam (while Building). They are busy until it is done.</summary>
        public List<int> builderIds = new List<int>();
        /// <summary>When the construction started (while Building).</summary>
        public long buildStartUtc;
        /// <summary>How long the construction takes in total (seconds, fixed at the start; a boost does not change it).</summary>
        public long buildTotalSeconds;
        /// <summary>When the construction is done (while Building).</summary>
        public long buildEndUtc;
        /// <summary>True after the construction was boosted (one boost per construction).</summary>
        public bool boosted;
        /// <summary>When the dam was finished (while Built).</summary>
        public long builtAtUtc;
        /// <summary>The moment of the last counted crossing (the next one comes one interval later).</summary>
        public long lastCrossingUtc;
        /// <summary>How many animals crossed in total (also decides who is next: they take turns).</summary>
        public long crossings;

        public DamData Copy()
        {
            var copy = (DamData)MemberwiseClone();
            copy.builderIds = new List<int>(builderIds ?? new List<int>());
            return copy;
        }
    }

    /// <summary>The result of counting crossings between two moments.</summary>
    public struct CrossingResult
    {
        /// <summary>All crossings that happened (also the ones older than the cap).</summary>
        public long Total;
        /// <summary>Crossings that pay a toll (the newest ones, within the cap).</summary>
        public long Counted;
        /// <summary>How many of the paying crossings each animal made (same order as the animals of the dam).</summary>
        public long[] AnimalCounts;
        /// <summary>What was paid, indexed by ResourceType.</summary>
        public double[] Amounts;
        /// <summary>The animal of the first paying crossing (index into the animals of the dam).</summary>
        public int FirstAnimal;

        public double Amount(ResourceType type)
        {
            return Amounts == null ? 0.0 : Amounts[(int)type];
        }
    }

    /// <summary>Rules of a dam (no Unity code, testable outside Unity). The same rules for every dam.</summary>
    public static class DamLogic
    {
        /// <summary>A dam that is already started stays visible, whatever the level is.</summary>
        public static bool IsUnlocked(DamData dam, int level, int unlockLevel)
        {
            return dam.phase != DamPhase.NotBuilt || level >= unlockLevel;
        }

        /// <summary>
        /// Time of the construction: baseSeconds (for ONE beaver of power 1.0) divided by the effective power
        /// = (total power of the builders) ^ exponent. Never below 1 second.
        /// </summary>
        public static double BuildSecondsFor(double baseSeconds, double totalPower, double exponent = 1.0)
        {
            if (double.IsNaN(baseSeconds) || double.IsNaN(totalPower) || baseSeconds <= 0.0 || totalPower <= 0.0) return baseSeconds > 0.0 ? baseSeconds : 1.0;
            if (double.IsNaN(exponent) || exponent <= 0.0) exponent = 1.0;
            double effective = Math.Pow(totalPower, exponent); // many beavers help less and less
            return Math.Max(1.0, baseSeconds / effective);
        }

        /// <summary>
        /// Sends count free beavers to build, pays the wood and starts the construction.
        /// Errors (nothing changes): "all beavers are busy", "send at least 1 beaver", "only N beavers are free",
        /// "not enough wood".
        /// </summary>
        public static bool TryStartBuild(DamData dam, ResourceWallet wallet, TripLogic beavers, int count, double woodCost,
                                         long nowUtc, double baseBuildSeconds, out string error,
                                         double buildPowerExponent = 1.0, int maxBuilders = 0, int freeSlots = int.MaxValue)
        {
            error = null;
            if (dam.phase != DamPhase.NotBuilt) { error = "the dam is already being built or built"; return false; }
            if (freeSlots < 1) { error = "No free task slot"; return false; }
            if (baseBuildSeconds <= 0.0) { error = "the build time must be above 0"; return false; }
            int free = beavers.FreeCount;
            if (free < 1) { error = "all beavers are busy"; return false; }
            if (count < 1) { error = "send at least 1 beaver"; return false; }
            if (maxBuilders > 0 && count > maxBuilders) { error = "max " + maxBuilders + " beavers"; return false; }
            if (count > free) { error = "only " + free + " beavers are free"; return false; }
            if (!wallet.CanAfford(ResourceType.Wood, woodCost)) { error = "not enough wood"; return false; }

            double power = beavers.PreviewBuildPower(count);
            long total = (long)Math.Ceiling(BuildSecondsFor(baseBuildSeconds, power, buildPowerExponent));

            wallet.TrySpend(ResourceType.Wood, woodCost);
            dam.builderIds = beavers.TakeBuilders(count);
            dam.phase = DamPhase.Building;
            dam.buildStartUtc = nowUtc;
            dam.buildTotalSeconds = total;
            dam.buildEndUtc = nowUtc + total;
            dam.boosted = false;
            return true;
        }

        /// <summary>Seconds left of the construction (0..total, so a clock set back cannot make it longer).</summary>
        public static double BuildRemaining(DamData dam, double nowUtc)
        {
            if (dam.phase != DamPhase.Building) return 0.0;
            double remaining = dam.buildEndUtc - nowUtc;
            if (remaining < 0.0) remaining = 0.0;
            if (dam.buildTotalSeconds > 0 && remaining > dam.buildTotalSeconds) remaining = dam.buildTotalSeconds;
            return remaining;
        }

        /// <summary>Progress of the construction 0..1 (1 when built).</summary>
        public static double BuildProgress(DamData dam, double nowUtc)
        {
            if (dam.phase == DamPhase.Built) return 1.0;
            if (dam.phase != DamPhase.Building) return 0.0;
            return ConstructionMath.Progress(BuildRemaining(dam, nowUtc), dam.buildTotalSeconds);
        }

        /// <summary>Fixes times that are too far in the future (clock set back). True if something changed.</summary>
        public static bool NormalizeClock(DamData dam, double nowUtc)
        {
            bool changed = false;
            if (dam.phase == DamPhase.Building && dam.buildTotalSeconds > 0 && dam.buildEndUtc - nowUtc > dam.buildTotalSeconds)
            {
                dam.buildEndUtc = (long)Math.Ceiling(nowUtc + dam.buildTotalSeconds);
                changed = true;
            }
            if (dam.phase == DamPhase.Built && dam.lastCrossingUtc > nowUtc)
            {
                dam.lastCrossingUtc = (long)Math.Floor(nowUtc);
                changed = true;
            }
            return changed;
        }

        /// <summary>
        /// Repairs the builders after loading (one beaver, one task): beavers that do not exist or are already
        /// on a trip are dropped. An old construction (from a version 3 save) gets one free beaver if there is one,
        /// and its start and total time are worked out backwards from the end time.
        /// Call it once for every dam, after the trips were loaded (loading the trips marks all beavers as
        /// not building, so a beaver listed at two dams stays only at the first one).
        /// </summary>
        public static void Reconcile(DamData dam, TripLogic beavers, double baseBuildSeconds)
        {
            if (dam.phase != DamPhase.Building)
            {
                dam.builderIds = new List<int>();
                return;
            }

            if (dam.buildTotalSeconds <= 0)
            {
                dam.buildTotalSeconds = (long)Math.Ceiling(Math.Max(1.0, baseBuildSeconds));
                dam.buildStartUtc = dam.buildEndUtc - dam.buildTotalSeconds;
                dam.builderIds = beavers.TakeBuilders(1);
                return;
            }

            var kept = new List<int>();
            foreach (int id in dam.builderIds ?? new List<int>())
            {
                Beaver b = beavers.FindBeaver(id);
                if (b == null || !b.IsFree) continue; // unknown beaver, or busy with a trip / listed twice
                b.onBuild = true;
                kept.Add(id);
            }
            dam.builderIds = kept;
        }

        /// <summary>
        /// Finishes the construction if its time is over and frees the builders. The dam counts as built at the
        /// END time of the construction, so tolls also count for the time the game was closed.
        /// </summary>
        public static bool TryFinishBuild(DamData dam, double nowUtc, TripLogic beavers)
        {
            if (dam.phase != DamPhase.Building || dam.buildEndUtc > nowUtc) return false;
            beavers.ReleaseBuilders(dam.builderIds);
            dam.builderIds = new List<int>();
            dam.phase = DamPhase.Built;
            dam.builtAtUtc = dam.buildEndUtc;
            dam.lastCrossingUtc = dam.buildEndUtc;
            dam.crossings = 0;
            return true;
        }

        /// <summary>One boost per construction: the remaining time is multiplied by factor (0..1).</summary>
        public static bool TryBoost(DamData dam, double nowUtc, double factor, out string error)
        {
            error = null;
            if (dam.phase != DamPhase.Building) { error = "the dam is not being built"; return false; }
            if (dam.boosted) { error = "already boosted"; return false; }
            double remaining = BuildRemaining(dam, nowUtc);
            if (remaining <= 0.0) { error = "the construction is already finished"; return false; }

            if (double.IsNaN(factor)) factor = 1.0;
            factor = Math.Min(1.0, Math.Max(0.0, factor)); // a boost never makes it longer
            dam.buildEndUtc = (long)Math.Ceiling(nowUtc + remaining * factor);
            dam.boosted = true;
            return true;
        }

        /// <summary>
        /// Counts the crossings between dam.lastCrossingUtc and now, without changing anything.
        /// One animal crosses every intervalSeconds, in turns (the order of the animals list).
        /// Only the newest capHours of them pay a toll (the older ones still count as crossings).
        /// A negative time counts as 0.
        /// </summary>
        public static CrossingResult Calculate(DamData dam, double nowUtc, double intervalSeconds, double capHours,
                                               IList<TollAnimal> animals)
        {
            var result = new CrossingResult { Amounts = new double[ResourceWallet.TypeCount],
                                              AnimalCounts = new long[animals == null ? 0 : animals.Count] };
            if (dam.phase != DamPhase.Built || intervalSeconds <= 0.0 || double.IsNaN(intervalSeconds)) return result;
            if (animals == null || animals.Count == 0) return result;

            double elapsed = nowUtc - dam.lastCrossingUtc;
            if (double.IsNaN(elapsed) || elapsed < 0.0) elapsed = 0.0;

            double totalD = Math.Floor(elapsed / intervalSeconds);
            if (totalD > 1e12) totalD = 1e12; // protects against absurd times
            long total = (long)totalD;
            double capCount = Math.Floor(Math.Max(0.0, capHours) * 3600.0 / intervalSeconds);
            long counted = (long)Math.Min(total, capCount);
            long skipped = total - counted;

            // The number of the first counted crossing decides who comes first.
            long first = dam.crossings + skipped;
            int kinds = animals.Count;
            int firstAnimal = (int)(first % kinds);
            for (int i = 0; i < kinds; i++)
            {
                int offset = (i - firstAnimal + kinds) % kinds; // how many turns after the first one
                long times = counted / kinds + (offset < counted % kinds ? 1 : 0);
                result.AnimalCounts[i] = times;
                foreach (TollPart part in animals[i].Pays)
                    result.Amounts[(int)part.Resource] += times * Math.Max(0.0, part.Amount);
            }

            result.Total = total;
            result.Counted = counted;
            result.FirstAnimal = firstAnimal;
            return result;
        }

        /// <summary>Counts the crossings and moves the dam forward (keeps the part of an interval that is not over yet).</summary>
        public static CrossingResult Apply(DamData dam, double nowUtc, double intervalSeconds, double capHours,
                                           IList<TollAnimal> animals)
        {
            CrossingResult result = Calculate(dam, nowUtc, intervalSeconds, capHours, animals);
            if (result.Total > 0)
            {
                dam.crossings += result.Total;
                dam.lastCrossingUtc += (long)Math.Round(result.Total * intervalSeconds);
            }
            return result;
        }
    }
}
