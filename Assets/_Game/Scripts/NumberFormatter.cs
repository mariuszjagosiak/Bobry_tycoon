using System;
using System.Globalization;

namespace BeaverTown
{
    /// <summary>Turns big numbers into short text: 1200 -> "1.2K", 3400000 -> "3.4M".</summary>
    public static class NumberFormatter
    {
        // Index 0 = no suffix, 1 = thousands, 2 = millions, and so on.
        static readonly string[] Suffixes =
        {
            "", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No", "Dc"
        };

        public static string Format(double value)
        {
            if (double.IsNaN(value)) return "0";
            if (double.IsInfinity(value)) return value > 0 ? "Inf" : "-Inf";
            if (value < 0) return "-" + Format(-value);
            if (value < 1000) return Math.Floor(value).ToString("0", CultureInfo.InvariantCulture);

            // Find the group of three digits (1 = thousands, 2 = millions...).
            int group = (int)Math.Floor(Math.Log10(value) / 3.0);
            double scaled = value / Math.Pow(1000.0, group);
            // Fix tiny rounding errors of Log10 at the group borders.
            if (scaled >= 1000.0) { group++; scaled /= 1000.0; }
            else if (scaled < 1.0) { group--; scaled *= 1000.0; }

            if (group < Suffixes.Length)
                return Truncate(scaled) + Suffixes[group];

            // Beyond the last suffix: scientific notation like 1.2e45.
            int exponent = (int)Math.Floor(Math.Log10(value));
            double mantissa = value / Math.Pow(10.0, exponent);
            if (mantissa >= 10.0) { exponent++; mantissa /= 10.0; }
            return Truncate(mantissa) + "e" + exponent.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Like Format, but a part of a piece is kept below 1000: tolls pay "0.6".</summary>
        public static string Amount(double value)
        {
            return value > 0 && value < 1000 && value != Math.Floor(value)
                ? value.ToString("0.##", CultureInfo.InvariantCulture) : Format(value);
        }

        // Cut (not round) to one decimal, so 999.99K never shows as "1000K".
        static string Truncate(double number)
        {
            double cut = Math.Floor(number * 10.0) / 10.0;
            return cut.ToString("0.#", CultureInfo.InvariantCulture);
        }
    }
}
