using System;

namespace BeaverTown
{
    public enum DamPhase { NotBuilt = 0, Building = 1, Built = 2 }

    /// <summary>The state of the Twig Dam. Times are UTC seconds since 1970.</summary>
    [Serializable]
    public class DamData
    {
        public DamPhase phase = DamPhase.NotBuilt;
        /// <summary>When the construction is done (while Building).</summary>
        public long buildEndUtc;
        /// <summary>True after the construction was boosted (one boost per construction).</summary>
        public bool boosted;
        /// <summary>When the dam was finished (while Built).</summary>
        public long builtAtUtc;
        /// <summary>The moment of the last counted crossing (the next one comes one interval later).</summary>
        public long lastCrossingUtc;
        /// <summary>How many animals crossed in total (also decides who is next: mouse, squirrel, mouse...).</summary>
        public long crossings;

        public DamData Copy()
        {
            return (DamData)MemberwiseClone();
        }
    }

    /// <summary>The result of counting crossings between two moments.</summary>
    public struct CrossingResult
    {
        /// <summary>All crossings that happened (also the ones older than the cap).</summary>
        public long Total;
        /// <summary>Crossings that pay a toll (the newest ones, within the cap).</summary>
        public long Counted;
        public long Mice;
        public long Squirrels;
        public double Acorns;
        public double Nuts;
        /// <summary>True if the first counted crossing is a mouse (the crossing number is even).</summary>
        public bool FirstIsMouse;
    }

    /// <summary>Rules of the Twig Dam (no Unity code, testable outside Unity).</summary>
    public static class DamLogic
    {
        /// <summary>Pays the wood and starts the construction. Error text "not enough wood" if the wood is too little.</summary>
        public static bool TryStartBuild(DamData dam, ResourceWallet wallet, double woodCost, long nowUtc,
                                         long buildSeconds, out string error)
        {
            error = null;
            if (dam.phase != DamPhase.NotBuilt) { error = "the dam is already being built or built"; return false; }
            if (buildSeconds <= 0) { error = "the build time must be above 0"; return false; }
            if (!wallet.CanAfford(ResourceType.Wood, woodCost)) { error = "not enough wood"; return false; }

            wallet.TrySpend(ResourceType.Wood, woodCost);
            dam.phase = DamPhase.Building;
            dam.buildEndUtc = nowUtc + buildSeconds;
            dam.boosted = false;
            return true;
        }

        /// <summary>Seconds left of the construction (0..maxSeconds, so a clock set back cannot make it longer).</summary>
        public static double BuildRemaining(DamData dam, double nowUtc, double maxSeconds)
        {
            if (dam.phase != DamPhase.Building) return 0.0;
            double remaining = dam.buildEndUtc - nowUtc;
            if (remaining < 0.0) remaining = 0.0;
            if (remaining > maxSeconds) remaining = maxSeconds;
            return remaining;
        }

        /// <summary>Fixes times that are too far in the future (clock set back). True if something changed.</summary>
        public static bool NormalizeClock(DamData dam, double nowUtc, double maxBuildSeconds)
        {
            bool changed = false;
            if (dam.phase == DamPhase.Building && dam.buildEndUtc - nowUtc > maxBuildSeconds)
            {
                dam.buildEndUtc = (long)Math.Ceiling(nowUtc + maxBuildSeconds);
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
        /// Finishes the construction if its time is over. The dam counts as built at the END time of the
        /// construction, so tolls also count for the time the game was closed.
        /// </summary>
        public static bool TryFinishBuild(DamData dam, double nowUtc)
        {
            if (dam.phase != DamPhase.Building || dam.buildEndUtc > nowUtc) return false;
            dam.phase = DamPhase.Built;
            dam.builtAtUtc = dam.buildEndUtc;
            dam.lastCrossingUtc = dam.buildEndUtc;
            dam.crossings = 0;
            return true;
        }

        /// <summary>One boost per construction: the remaining time is multiplied by factor (0..1).</summary>
        public static bool TryBoost(DamData dam, double nowUtc, double factor, double maxSeconds, out string error)
        {
            error = null;
            if (dam.phase != DamPhase.Building) { error = "the dam is not being built"; return false; }
            if (dam.boosted) { error = "already boosted"; return false; }
            double remaining = BuildRemaining(dam, nowUtc, maxSeconds);
            if (remaining <= 0.0) { error = "the construction is already finished"; return false; }

            if (double.IsNaN(factor)) factor = 1.0;
            factor = Math.Min(1.0, Math.Max(0.0, factor)); // a boost never makes it longer
            dam.buildEndUtc = (long)Math.Ceiling(nowUtc + remaining * factor);
            dam.boosted = true;
            return true;
        }

        /// <summary>
        /// Counts the crossings between dam.lastCrossingUtc and now, without changing anything.
        /// One animal crosses every intervalSeconds, in turns: mouse (acorns), squirrel (nuts), mouse...
        /// Only the newest capHours of them pay a toll (the older ones still count as crossings).
        /// A negative time counts as 0.
        /// </summary>
        public static CrossingResult Calculate(DamData dam, double nowUtc, double intervalSeconds, double capHours,
                                               double mouseToll, double squirrelToll)
        {
            var result = new CrossingResult();
            if (dam.phase != DamPhase.Built || intervalSeconds <= 0.0 || double.IsNaN(intervalSeconds)) return result;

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
            bool firstIsMouse = first % 2 == 0;
            long mice = (counted + (firstIsMouse ? 1 : 0)) / 2;
            long squirrels = counted - mice;

            result.Total = total;
            result.Counted = counted;
            result.Mice = mice;
            result.Squirrels = squirrels;
            result.Acorns = mice * Math.Max(0.0, mouseToll);
            result.Nuts = squirrels * Math.Max(0.0, squirrelToll);
            result.FirstIsMouse = firstIsMouse;
            return result;
        }

        /// <summary>Counts the crossings and moves the dam forward (keeps the part of an interval that is not over yet).</summary>
        public static CrossingResult Apply(DamData dam, double nowUtc, double intervalSeconds, double capHours,
                                           double mouseToll, double squirrelToll)
        {
            CrossingResult result = Calculate(dam, nowUtc, intervalSeconds, capHours, mouseToll, squirrelToll);
            if (result.Total > 0)
            {
                dam.crossings += result.Total;
                dam.lastCrossingUtc += (long)Math.Round(result.Total * intervalSeconds);
            }
            return result;
        }
    }
}
