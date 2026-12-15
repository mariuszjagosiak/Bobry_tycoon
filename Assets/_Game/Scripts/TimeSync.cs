using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;

namespace BeaverTown
{
    /// <summary>
    /// The monotonic clock of the platform.
    /// Android: SystemClock.elapsedRealtime (counts in sleep) and the boot counter of the system.
    /// iOS: CLOCK_MONOTONIC_RAW (counts in sleep) and the id of the boot session.
    /// Editor and desktop: Stopwatch; no boot id, and it may stand still while the computer sleeps.
    /// </summary>
    public class DeviceMonotonicClock : IMonotonicClock
    {
        int frame = -1;
        double seconds;

        public double Seconds
        {
            get
            {
                // Asked many times in a frame: the system is asked once.
                if (frame != Time.frameCount)
                {
                    frame = Time.frameCount;
                    seconds = Read();
                }
                return seconds;
            }
        }

        public string BootId { get; } = ReadBootId();

        /// <summary>After a pause the same frame number may stand for a later moment.</summary>
        public void Forget() => frame = -1;

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaClass systemClock;

        double Read()
        {
            if (systemClock == null) systemClock = new AndroidJavaClass("android.os.SystemClock");
            return systemClock.CallStatic<long>("elapsedRealtime") / 1000.0;
        }

        static string ReadBootId()
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
                using (var settings = new AndroidJavaClass("android.provider.Settings$Global"))
                    return settings.CallStatic<int>("getInt", resolver, "boot_count").ToString();
            }
            catch (Exception)
            {
                return "";
            }
        }
#elif UNITY_IOS && !UNITY_EDITOR
        const int MonotonicRaw = 4;

        [DllImport("__Internal")] static extern ulong clock_gettime_nsec_np(int clock);
        [DllImport("__Internal")] static extern int sysctlbyname(string name, byte[] value, ref IntPtr length, IntPtr newValue, IntPtr newLength);

        double Read() => clock_gettime_nsec_np(MonotonicRaw) / 1e9;

        static string ReadBootId()
        {
            var text = new byte[64];
            var length = (IntPtr)text.Length;
            if (sysctlbyname("kern.bootsessionuuid", text, ref length, IntPtr.Zero, IntPtr.Zero) != 0) return "";
            return System.Text.Encoding.ASCII.GetString(text).TrimEnd('\0');
        }
#else
        double Read() => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

        static string ReadBootId() => "";
#endif
    }

    /// <summary>The clock of the running game. Everything that needs the time asks here.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GameClock
    {
        static TrustedClock clock;
        static DeviceMonotonicClock monotonic;

        public static TrustedClock Clock
        {
            get
            {
                if (clock == null) Reset();
                return clock;
            }
        }

        /// <summary>A new clock (at the start of the game; static values can survive between Play sessions).</summary>
        public static void Reset()
        {
            monotonic = new DeviceMonotonicClock();
            clock = new TrustedClock(monotonic, () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0);
        }

        public static void Woke() => monotonic?.Forget();

        public static double Monotonic
        {
            get
            {
                if (clock == null) Reset();
                return monotonic.Seconds;
            }
        }

        public static double Now => Clock.Now();
        public static bool Confirmed => Clock.Confirmed;
    }

    /// <summary>
    /// Asks a few big public web sites for the time (the "Date" line of their answer): at the start, every time
    /// the game comes to the front and every few minutes. Nothing about the player or the device is sent.
    /// It also keeps the ConnectionGate: the game starts only after an answer and stands still after too long without.
    /// </summary>
    public class TimeSync : MonoBehaviour
    {
        const string ClientName = "GameClient/1.0";
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        public const string AllowOfflineKey = "dev.allowOffline", NoInternetKey = "dev.noInternet";
#endif

        GameBalanceData balance;
        ConnectionGate gate;
        ConnectionScreen screen;
        Action ready;
        bool running, started, wasStopped;
        float scaleBefore = 1f;

        /// <summary>start runs once, as soon as the game may be played.</summary>
        public void Init(GameBalanceData balanceData, Action start)
        {
            balance = balanceData;
            ready = start;
            gate = new ConnectionGate(GameClock.Monotonic)
            {
                SyncInterval = balance.syncIntervalSeconds,
                Grace = balance.connectionGraceSeconds,
                StartTimeout = balance.connectionTimeoutSeconds,
                RetryBlocked = balance.connectionRetrySeconds,
                MinInterval = balance.timeSyncMinIntervalSeconds
            };
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            gate.AllowOffline = PlayerPrefs.GetInt(AllowOfflineKey, 0) == 1;
            gate.SimulateNoInternet = PlayerPrefs.GetInt(NoInternetKey, 0) == 1;
#endif
            Connection.Gate = gate;
            screen = gameObject.AddComponent<ConnectionScreen>();
            screen.Retry += AskNow;
            AskNow();
            Apply();
        }

        public void AskNow()
        {
            if (gate == null || running || !isActiveAndEnabled) return;
            gate.Began(GameClock.Monotonic);
            StartCoroutine(Ask());
        }

        void Update()
        {
            if (gate == null) return;
            double now = GameClock.Monotonic;
            gate.Tick(now);
            if (gate.Due(now)) AskNow();
            Apply();
        }

        void OnApplicationPause(bool paused)
        {
            if (gate == null) return;
            GameClock.Woke();
            if (paused) gate.Away(GameClock.Monotonic);
            else Return();
        }

        void OnApplicationFocus(bool focused)
        {
            if (gate != null && focused) Return();
        }

        void Return()
        {
            GameClock.Woke();
            double now = GameClock.Monotonic;
            gate.Returned(now);
            if (gate.MayAskOnReturn(now)) AskNow();
        }

        // Shows or hides the screen, stops or starts the game.
        void Apply()
        {
            bool stopped = gate.Stopped;
            screen.Show(gate.State, stopped, running);
            if (stopped != wasStopped)
            {
                wasStopped = stopped;
                var save = GetComponent<SaveSystem>();
                if (stopped)
                {
                    if (save != null) save.SaveNow(); // what happened before the stop
                    scaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
                    Time.timeScale = 0f;
                }
                else
                {
                    Time.timeScale = scaleBefore;
                    if (save != null) save.RaiseResumed();
                }
            }
            if (!stopped && !started)
            {
                started = true;
                ready?.Invoke();
            }
        }

        void OnDestroy()
        {
            if (wasStopped) Time.timeScale = scaleBefore;
            if (Connection.Gate == gate) Connection.Gate = null;
        }

        IEnumerator Ask()
        {
            running = true;
            var requests = new List<UnityWebRequest>();
            var sent = new List<double>();
            var done = new List<double>(); // the realtime at which each answer came
            var servers = balance.timeServers ?? new List<string>();
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            if (gate.SimulateNoInternet) servers = new List<string>();
#endif
            foreach (string url in servers)
            {
                if (string.IsNullOrEmpty(url) || !url.StartsWith("https://", StringComparison.Ordinal)) continue;
                UnityWebRequest.ClearCookieCache(new Uri(url)); // no cookie says who asks
                UnityWebRequest request = UnityWebRequest.Head(url);
                request.timeout = Mathf.Max(1, balance.timeSyncTimeoutSeconds);
                request.SetRequestHeader("User-Agent", ClientName);
                sent.Add(Time.realtimeSinceStartupAsDouble);
                done.Add(-1.0);
                request.SendWebRequest();
                requests.Add(request);
            }

            bool waiting = true;
            while (waiting)
            {
                waiting = false;
                for (int i = 0; i < requests.Count; i++)
                {
                    if (done[i] >= 0.0) continue;
                    if (requests[i].isDone) done[i] = Time.realtimeSinceStartupAsDouble;
                    else waiting = true;
                }
                if (waiting) yield return null;
            }

            // Each answer is carried on to this moment (from the middle of its way there and back).
            double end = Time.realtimeSinceStartupAsDouble;
            var times = new List<double>();
            for (int i = 0; i < requests.Count; i++)
            {
                if (ServerTime.TryParseDate(requests[i].GetResponseHeader("Date"), out double utc))
                    times.Add(utc + (end - (sent[i] + done[i]) / 2.0));
                requests[i].Dispose();
            }
            GameClock.Woke();
            if (times.Count > 0)
            {
                GameClock.Clock.ApplyServer(ServerTime.Median(times));
                gate.Succeeded(GameClock.Monotonic);
            }
            else gate.Failed(GameClock.Monotonic);
            running = false;
        }
    }
}
