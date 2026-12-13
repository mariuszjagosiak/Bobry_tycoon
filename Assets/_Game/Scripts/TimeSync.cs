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

        public static double Now => Clock.Now();
        public static bool Confirmed => Clock.Confirmed;
    }

    /// <summary>
    /// Asks a few big public web sites for the time (the "Date" line of their answer), at the start and every time
    /// the game comes to the front. Nothing about the player or the device is sent.
    /// </summary>
    public class TimeSync : MonoBehaviour
    {
        const string ClientName = "GameClient/1.0";

        GameBalanceData balance;
        double lastTry = double.NegativeInfinity;
        bool running;

        public void Init(GameBalanceData balanceData)
        {
            balance = balanceData;
            Sync();
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused) Sync();
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused) Sync();
        }

        void Sync()
        {
            if (balance == null || running || !isActiveAndEnabled) return;
            GameClock.Woke();
            double now = Time.realtimeSinceStartupAsDouble;
            if (now - lastTry < balance.timeSyncMinIntervalSeconds) return;
            lastTry = now;
            StartCoroutine(Ask());
        }

        IEnumerator Ask()
        {
            running = true;
            var requests = new List<UnityWebRequest>();
            var sent = new List<double>();
            var done = new List<double>(); // the realtime at which each answer came
            foreach (string url in balance.timeServers ?? new List<string>())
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
            if (times.Count > 0)
            {
                GameClock.Woke();
                GameClock.Clock.ApplyServer(ServerTime.Median(times));
            }
            running = false;
        }
    }
}
