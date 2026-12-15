namespace BeaverTown
{
    public enum ConnectionState
    {
        /// <summary>The game has just started and asks for the time.</summary>
        Checking,
        Playing,
        /// <summary>No server for too long: the game stands still behind the "Connection required" screen.</summary>
        Blocked
    }

    /// <summary>
    /// When the game may be played: only with a time confirmed by a server in this run, and not too long without one
    /// (no Unity code, testable outside Unity). All "now" values are seconds of the monotonic clock.
    /// </summary>
    public class ConnectionGate
    {
        const double RetryChecking = 1.0;

        public double SyncInterval = 300.0;
        public double Grace = 300.0;
        public double StartTimeout = 10.0;
        /// <summary>How often the game asks again while it is blocked.</summary>
        public double RetryBlocked = 10.0;
        /// <summary>The shortest time between two attempts while the game runs.</summary>
        public double MinInterval = 60.0;

        public ConnectionState State { get; private set; } = ConnectionState.Checking;

        readonly double startedAt;
        double lastSuccess;
        double lastAttempt = double.NegativeInfinity;
        double failingSince = -1.0; // the first of the failed attempts in a row
        double awaySince = -1.0;
        bool longAbsence;
        double heldAt;

        public ConnectionGate(double now)
        {
            startedAt = now;
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Development tools only: play without a server.</summary>
        public bool AllowOffline;
        /// <summary>Development tools only: every attempt fails.</summary>
        public bool SimulateNoInternet;
#endif

        /// <summary>The game stands still: nothing is counted or collected and the game time does not move.</summary>
        public bool Stopped
        {
            get
            {
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                if (AllowOffline) return false;
#endif
                return State != ConnectionState.Playing;
            }
        }

        /// <summary>The last attempt to reach a server worked.</summary>
        public bool Online => State == ConnectionState.Playing && failingSince < 0.0;

        /// <summary>It is time for the next attempt.</summary>
        public bool Due(double now)
        {
            double wait = State == ConnectionState.Checking ? RetryChecking
                        : State == ConnectionState.Blocked ? RetryBlocked
                        : failingSince >= 0.0 ? MinInterval : SyncInterval;
            return now - lastAttempt >= wait;
        }

        /// <summary>The game came to the front: may it ask at once?</summary>
        public bool MayAskOnReturn(double now) => !Online || now - lastAttempt >= MinInterval;

        public void Began(double now) => lastAttempt = now;

        /// <summary>The game goes to the background.</summary>
        public void Away(double now)
        {
            if (awaySince < 0.0) awaySince = now;
        }

        public void Returned(double now)
        {
            if (awaySince >= 0.0 && now - awaySince > Grace) longAbsence = true;
            awaySince = -1.0;
        }

        public void Succeeded(double now)
        {
            lastSuccess = now;
            failingSince = -1.0;
            longAbsence = false;
            State = ConnectionState.Playing;
        }

        public void Failed(double now)
        {
            if (State != ConnectionState.Playing) return;
            // A short loss of signal blocks nothing: the attempts have to fail for the whole grace time.
            // After a long absence the whole time since the last answer counts.
            if (failingSince < 0.0) failingSince = longAbsence ? lastSuccess : now;
            longAbsence = false;
            if (now - lastSuccess > Grace && now - failingSince >= Grace) State = ConnectionState.Blocked;
        }

        public void Tick(double now)
        {
            if (State == ConnectionState.Checking && now - startedAt >= StartTimeout) State = ConnectionState.Blocked;
        }

        /// <summary>The time the game shows and counts with: it stands still while the game is stopped.</summary>
        public double GameTime(double trustedNow)
        {
            if (!Stopped)
            {
                heldAt = 0.0;
                return trustedNow;
            }
            if (heldAt <= 0.0) heldAt = trustedNow;
            return heldAt;
        }
    }

    /// <summary>The gate of the running game (null in tests of other things: then nothing is stopped).</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Connection
    {
        public static ConnectionGate Gate;

        public static bool Stopped => Gate != null && Gate.Stopped;
    }
}
