using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>
    /// Experience and levels (no Unity code, testable outside Unity). The thresholds are TOTAL xp:
    /// thresholds[0] is the xp for level 2, thresholds[1] for level 3 and so on. After the table every next
    /// threshold is the one before times growth. There is no top level, and the numbers have no upper limit.
    /// </summary>
    public static class XpLogic
    {
        const double DefaultGrowth = 1.8;

        static IList<double> Table(IList<double> thresholds)
        {
            return thresholds != null && thresholds.Count > 0 ? thresholds : OrderDefaults.Thresholds();
        }

        static double Growth(double growth)
        {
            return double.IsNaN(growth) || growth <= 1.0 ? DefaultGrowth : growth;
        }

        /// <summary>The total xp needed to reach this level (level 1 = 0).</summary>
        public static double ThresholdForLevel(int level, IList<double> thresholds, double growth)
        {
            if (level <= 1) return 0.0;
            IList<double> table = Table(thresholds);
            int index = level - 2;
            if (index < table.Count) return table[index];

            double value = table[table.Count - 1];
            double g = Growth(growth);
            for (int i = table.Count - 1; i < index; i++)
            {
                value *= g;
                if (double.IsInfinity(value)) return double.PositiveInfinity;
            }
            return value;
        }

        public static int LevelFromXp(double xp, IList<double> thresholds, double growth)
        {
            if (double.IsNaN(xp) || xp <= 0.0) return 1;
            int level = 1;
            while (true)
            {
                double next = ThresholdForLevel(level + 1, thresholds, growth);
                if (double.IsInfinity(next) || xp < next) return level;
                level++;
            }
        }

        /// <summary>How far the player is between this level and the next one (0..1).</summary>
        public static double Progress(double xp, IList<double> thresholds, double growth)
        {
            int level = LevelFromXp(xp, thresholds, growth);
            double start = ThresholdForLevel(level, thresholds, growth);
            double next = ThresholdForLevel(level + 1, thresholds, growth);
            if (double.IsInfinity(next) || next <= start) return 0.0;
            double progress = (xp - start) / (next - start);
            return Math.Max(0.0, Math.Min(1.0, progress));
        }

        /// <summary>Adds xp. NaN, zero and negative amounts are refused (the xp stays as it was).</summary>
        public static double AddXp(double xp, double amount)
        {
            if (double.IsNaN(amount) || amount <= 0.0) return xp;
            double sum = xp + amount;
            return double.IsInfinity(sum) ? double.MaxValue : sum;
        }

        /// <summary>
        /// The one-time xp for building the dam. Gives it only if the dam is built and it was not given before;
        /// remembers that in granted. Returns the xp that was given (0 if none).
        /// </summary>
        public static double TryGrantDamXp(ref bool granted, ref double xp, bool damBuilt, double reward)
        {
            if (granted || !damBuilt) return 0.0;
            granted = true;
            double before = xp;
            xp = AddXp(xp, reward);
            return xp - before;
        }
    }
}
