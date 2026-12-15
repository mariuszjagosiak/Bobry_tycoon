using System;
using System.Collections.Generic;
using System.Globalization;

namespace BeaverTown
{
    /// <summary>A clock of the device that nobody can set by hand: seconds since the system started.</summary>
    public interface IMonotonicClock
    {
        double Seconds { get; }
        /// <summary>Changes with every start of the system. Empty if the platform cannot tell.</summary>
        string BootId { get; }
    }

    /// <summary>What the clock keeps in the save file.</summary>
    public class ClockState
    {
        /// <summary>The latest time the game has ever seen (UTC seconds since 1970).</summary>
        public double MaxSeenUtc;
        /// <summary>A known time and the monotonic reading at that moment (0 = none).</summary>
        public double AnchorUtc;
        public double AnchorMono;
        public string BootId = "";
        /// <summary>The anchor came from a server.</summary>
        public bool FromServer;
        /// <summary>A server has answered at least once in this game.</summary>
        public bool EverFromServer;
        /// <summary>Time added by the development tools (always 0 in a released game).</summary>
        public double DevOffset;

        public ClockState Copy() => (ClockState)MemberwiseClone();
    }

    /// <summary>
    /// The one time of the game, in UTC seconds since 1970 (no Unity code, testable outside Unity).
    /// It is the last known time plus what the monotonic clock has counted since. Only after a restart of the
    /// system (or with no known time yet) the clock of the device is used, and then at most forwardJump seconds
    /// past the latest time seen. The time never goes back.
    /// </summary>
    public class TrustedClock
    {
        readonly IMonotonicClock monotonic;
        readonly Func<double> deviceUtc;
        ClockState state = new ClockState();

        public double ForwardJumpMax = 3600.0;

        public TrustedClock(IMonotonicClock monotonicClock, Func<double> deviceUtcSeconds)
        {
            monotonic = monotonicClock;
            deviceUtc = deviceUtcSeconds;
        }

        public void Load(ClockState saved)
        {
            state = saved != null ? saved.Copy() : new ClockState();
            if (state.BootId == null) state.BootId = "";
        }

        public ClockState Save()
        {
            Now();
            return state.Copy();
        }

        /// <summary>The monotonic clock has run without a break since the known time was taken.</summary>
        bool Continuous(double mono)
        {
            if (state.AnchorUtc <= 0.0 || mono < state.AnchorMono) return false;
            string boot = monotonic.BootId ?? "";
            if (boot != state.BootId) return false;
            // Without a boot id a restart can only be seen from the numbers: the time would fall behind.
            return boot.Length > 0 || state.AnchorUtc + (mono - state.AnchorMono) >= state.MaxSeenUtc - 5.0;
        }

        /// <summary>The time comes from a server, counted on by a monotonic clock that has not broken since.</summary>
        public bool Confirmed
        {
            get
            {
                Now();
                return state.FromServer && Continuous(monotonic.Seconds);
            }
        }

        public double Now()
        {
            double mono = monotonic.Seconds;
            if (!Continuous(mono))
            {
                double device = deviceUtc() + state.DevOffset;
                double max = state.MaxSeenUtc;
                double start = max <= 0.0 ? device : Math.Min(Math.Max(device, max), max + ForwardJumpMax);
                Anchor(start, mono, false);
            }
            double now = Math.Max(state.AnchorUtc + (mono - state.AnchorMono), state.MaxSeenUtc);
            state.MaxSeenUtc = now;
            return now;
        }

        /// <summary>A server told the time (utc = the time at this very moment).</summary>
        public void ApplyServer(double utc)
        {
            double mono = monotonic.Seconds;
            double server = utc + state.DevOffset;
            // Before the first answer ever, the latest time seen is only the word of the device: it may be corrected.
            if (!state.EverFromServer) state.MaxSeenUtc = server;
            Anchor(server, mono, true);
            state.EverFromServer = true;
            Now();
        }

        void Anchor(double utc, double mono, bool fromServer)
        {
            state.AnchorUtc = utc;
            state.AnchorMono = mono;
            state.BootId = monotonic.BootId ?? "";
            state.FromServer = fromServer;
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Development tools only: the time of the game moves forward.</summary>
        public void DevShift(double seconds)
        {
            if (!(seconds > 0.0)) return;
            Now();
            state.DevOffset += seconds;
            state.AnchorUtc += seconds;
            state.MaxSeenUtc += seconds;
        }

        /// <summary>Development tools only: forward to just after the next midnight UTC.</summary>
        public void DevNewDay()
        {
            double now = Now();
            DevShift((Math.Floor(now / 86400.0) + 1.0) * 86400.0 - now + 1.0);
        }
#endif
    }

    /// <summary>Reading the time a server writes into its answer (no Unity code).</summary>
    public static class ServerTime
    {
        // 2025-01-01: an answer before this is not a time.
        const double Earliest = 1735689600.0;

        /// <summary>The "Date" header, for example "Sun, 13 Dec 2026 20:47:05 GMT", as UTC seconds.</summary>
        public static bool TryParseDate(string header, out double utc)
        {
            utc = 0.0;
            if (string.IsNullOrEmpty(header)) return false;
            if (!DateTimeOffset.TryParseExact(header.Trim(), "r", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset time))
                return false;
            utc = time.ToUnixTimeSeconds() + 0.5; // the header has whole seconds only
            return utc >= Earliest;
        }

        /// <summary>The middle one of the answers (of two: between them). 0 if there is none.</summary>
        public static double Median(IList<double> values)
        {
            if (values == null || values.Count == 0) return 0.0;
            var sorted = new List<double>(values);
            sorted.Sort();
            int half = sorted.Count / 2;
            return sorted.Count % 2 == 1 ? sorted[half] : (sorted[half - 1] + sorted[half]) / 2.0;
        }
    }

    /// <summary>The rules for timers (no Unity code).</summary>
    public static class TimeRules
    {
        /// <summary>A task this long is only collected with a confirmed time.</summary>
        public static bool MayCollect(double taskSeconds, double longThreshold, bool confirmed) =>
            confirmed || taskSeconds < longThreshold;

        /// <summary>
        /// Things that fill up again make up for at most cap seconds of one absence: how many seconds their end
        /// has to move later after the time went from lastSeen to now.
        /// </summary>
        public static long LostSeconds(double lastSeenUtc, double nowUtc, double cap)
        {
            if (lastSeenUtc <= 0.0) return 0;
            return (long)Math.Floor(Math.Max(0.0, nowUtc - lastSeenUtc - cap));
        }
    }
}
