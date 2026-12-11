using System;
using System.Globalization;

namespace BeaverTown
{
    /// <summary>Formats a time span for the chop countdown: "2.4s" below 60 s, "1:25" from 60 s.</summary>
    public static class TimeFormatter
    {
        public static string Format(double seconds)
        {
            if (double.IsNaN(seconds) || seconds < 0.0) seconds = 0.0;

            if (seconds < 60.0)
            {
                // Cut (not round) to one decimal, so 59.99 never shows as "60.0s".
                double cut = Math.Floor(seconds * 10.0) / 10.0;
                return cut.ToString("0.0", CultureInfo.InvariantCulture) + "s";
            }

            // From one minute on: minutes:seconds, rounding the seconds up.
            long total = (long)Math.Ceiling(seconds);
            long minutes = total / 60;
            long rest = total % 60;
            return minutes.ToString(CultureInfo.InvariantCulture) + ":" + rest.ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>Time away for the welcome window: "3h 20m", or "12m" below one hour.</summary>
        public static string FormatAway(double seconds)
        {
            if (double.IsNaN(seconds) || seconds < 0.0) seconds = 0.0;
            long total = (long)Math.Floor(seconds);
            long hours = total / 3600;
            long minutes = (total % 3600) / 60;
            string m = minutes.ToString(CultureInfo.InvariantCulture) + "m";
            return hours > 0 ? hours.ToString(CultureInfo.InvariantCulture) + "h " + m : m;
        }
    }
}
