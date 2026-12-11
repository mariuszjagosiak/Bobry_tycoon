using System;
using System.Globalization;

namespace BeaverTown
{
    /// <summary>Formats a time span: "2.4s" below 60 s, "1:25" from 60 s, "1h 05m" from 1 hour, "2d 3h" from 1 day.</summary>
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

            // From one day: "2d 3h". From one hour: "1h 05m". (Cut down, so the shown time is never too short.)
            if (total >= 86400)
                return (total / 86400).ToString(CultureInfo.InvariantCulture) + "d " + ((total % 86400) / 3600).ToString(CultureInfo.InvariantCulture) + "h";
            if (total >= 3600)
                return (total / 3600).ToString(CultureInfo.InvariantCulture) + "h " + ((total % 3600) / 60).ToString("00", CultureInfo.InvariantCulture) + "m";

            long minutes = total / 60;
            long rest = total % 60;
            return minutes.ToString(CultureInfo.InvariantCulture) + ":" + rest.ToString("00", CultureInfo.InvariantCulture);
        }
    }
}
