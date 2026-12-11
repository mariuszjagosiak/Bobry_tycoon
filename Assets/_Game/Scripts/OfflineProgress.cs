using System;

namespace BeaverTown
{
    /// <summary>Result of the offline calculation.</summary>
    public readonly struct OfflineResult
    {
        /// <summary>Seconds that count (never negative, cut to the cap).</summary>
        public readonly double AwaySeconds;
        /// <summary>Wood the beaver chopped in that time.</summary>
        public readonly double Wood;

        public OfflineResult(double awaySeconds, double wood)
        {
            AwaySeconds = awaySeconds;
            Wood = wood;
        }
    }

    /// <summary>Pure calculation of the offline gain (no Unity code, testable outside Unity).</summary>
    public static class OfflineProgress
    {
        public static OfflineResult Calculate(long lastSavedUtc, long nowUtc, double capHours, double efficiency,
                                              double chopSeconds, double woodPerChop)
        {
            // A negative time (the clock was set back) counts as 0.
            double away = Math.Max(0.0, (double)nowUtc - lastSavedUtc);

            double capSeconds = Math.Max(0.0, capHours) * 3600.0;
            if (away > capSeconds) away = capSeconds;

            if (chopSeconds <= 0.0 || efficiency <= 0.0 || woodPerChop <= 0.0
                || double.IsNaN(chopSeconds) || double.IsNaN(efficiency) || double.IsNaN(woodPerChop))
                return new OfflineResult(away, 0.0);

            double chops = Math.Floor(away * efficiency / chopSeconds);
            return new OfflineResult(away, chops * woodPerChop);
        }
    }
}
