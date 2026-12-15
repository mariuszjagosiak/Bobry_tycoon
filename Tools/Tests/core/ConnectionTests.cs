using System;
using System.IO;
using BeaverTown;

// The game is played only with a connection: the gate, the stopped game time and the ads.
static class ConnectionTests
{
    public static int checks, failed;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failed++; Console.WriteLine("FAIL: " + what); }
    }

    // Runs the gate the way the game does, one step a second; returns the second it got blocked (or -1).
    static double Run(ConnectionGate gate, double from, double to, bool network, ref double now)
    {
        double blockedAt = -1;
        for (now = from; now <= to; now++)
        {
            gate.Tick(now);
            if (gate.Due(now))
            {
                gate.Began(now);
                if (network) gate.Succeeded(now);
                else gate.Failed(now);
            }
            if (blockedAt < 0 && gate.State == ConnectionState.Blocked) blockedAt = now;
        }
        return blockedAt;
    }

    public static void Run(string asset)
    {
        double now = 0;

        // start without a server: checking, blocked after 10 s, nothing moves
        var gate = new ConnectionGate(1000);
        Check(gate.State == ConnectionState.Checking && gate.Stopped && !gate.Online, "starts checking");
        Run(gate, 1000, 1009, false, ref now);
        Check(gate.State == ConnectionState.Checking, "9 seconds: still checking");
        Check(Run(gate, 1010, 1100, false, ref now) == 1010, "blocked after 10 seconds");
        Check(gate.Due(now + 10) && !gate.Due(now - 10), "asks again while blocked");
        gate.Succeeded(1200);
        Check(gate.State == ConnectionState.Playing && !gate.Stopped && gate.Online, "the block goes away by itself");

        // start with a server
        gate = new ConnectionGate(0);
        gate.Began(0);
        gate.Succeeded(1);
        gate.Tick(100);
        Check(gate.State == ConnectionState.Playing && !gate.Due(299) && gate.Due(300), "starts, asks every 5 minutes");
        Check(!gate.MayAskOnReturn(30) && gate.MayAskOnReturn(60), "at most once a minute on return");

        // the network is lost while playing
        gate = new ConnectionGate(0);
        Run(gate, 0, 100, true, ref now);
        Check(Run(gate, 101, 599, false, ref now) < 0 && !gate.Stopped && !gate.Online, "lost for less than 5 minutes of attempts: nothing blocks");
        double at = Run(gate, 600, 900, false, ref now);
        Check(at >= 600 && at <= 660 && gate.Stopped, "then the game is blocked: " + at);
        Run(gate, now, now + 10, true, ref now);
        Check(gate.State == ConnectionState.Playing && !gate.Stopped, "the network is back: unblocked");

        // a short loss, even right when the game asks, blocks nothing
        gate = new ConnectionGate(0);
        Run(gate, 0, 0, true, ref now);
        Check(Run(gate, 1, 500, false, ref now) < 0, "3 minutes without signal");
        Check(Run(gate, 501, 2000, true, ref now) < 0 && gate.Online, "and back");

        // after a long time in the background the whole absence counts
        gate = new ConnectionGate(0);
        Run(gate, 0, 0, true, ref now);
        gate.Away(10);
        gate.Returned(1000);
        gate.Began(1000);
        gate.Failed(1005);
        Check(gate.State == ConnectionState.Blocked, "back after 16 minutes without signal: blocked at once");
        gate = new ConnectionGate(0);
        Run(gate, 0, 0, true, ref now);
        gate.Away(250);
        gate.Returned(320);
        gate.Failed(325);
        Check(gate.State == ConnectionState.Playing, "a short absence does not block");

        // the game time stands still while blocked and tasks still end at their own hour
        gate = new ConnectionGate(0);
        gate.Succeeded(0);
        var logic = TripLogic.CreateNew(1, 10);
        logic.TrySend(1, 5000, 300, out Trip trip, out _);
        Check(gate.GameTime(5100) == 5100, "time runs");
        gate.Failed(400); gate.Failed(800);
        Check(gate.Stopped && gate.GameTime(5200) == 5200 && gate.GameTime(9000) == 5200, "time stands still");
        Check(logic.Deliver(gate.GameTime(9000), 1000).Stored == 0, "nothing is collected while blocked");
        gate.Succeeded(900);
        Check(gate.GameTime(9100) == 9100 && trip.endUtc == 5300, "the end hour stays");
        Check(logic.Deliver(gate.GameTime(9100), 1000).Stored == 10, "collected once the time is confirmed");

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        gate = new ConnectionGate(0) { AllowOffline = true };
        gate.Tick(100);
        Check(!gate.Stopped && gate.GameTime(7) == 7 && gate.GameTime(8) == 8, "dev: allow offline");
        Check(!new ConnectionGate(0).AllowOffline && !new ConnectionGate(0).SimulateNoInternet, "dev switches start off");
#endif

        // ads: missing ones never block the game
        Check(!RewardedAds.Current.Available, "no ads by default");
        bool? rewarded = null;
        RewardedAds.Current.Show(watched => rewarded = watched);
        Check(rewarded == false, "no ad, no reward");
        RewardedAds.Current = null;
        Check(RewardedAds.Current != null, "never null");
        gate = new ConnectionGate(0);
        gate.Succeeded(1);
        Check(!gate.Stopped, "the game runs without any ad");

        Check(Texts.Get("connection.checking") == "Checking connection…" && Texts.Get("connection.title") == "Connection required"
              && Texts.Get("connection.note") == "Turn off airplane mode or check your signal to play."
              && Texts.Get("connection.retry") == "Try again", "texts");

        var balance = new GameBalanceData();
        Check(balance.syncIntervalSeconds == 300 && balance.connectionGraceSeconds == 300 && balance.connectionTimeoutSeconds == 10
              && balance.connectionRetrySeconds == 10, "connection numbers");
        string text = File.ReadAllText(asset).Replace("\r\n", "\n");
        foreach (string line in new[] { "syncIntervalSeconds: 300", "connectionGraceSeconds: 300", "connectionTimeoutSeconds: 10", "connectionRetrySeconds: 10" })
            Check(text.Contains("  " + line + "\n"), "asset: " + line);
    }
}
