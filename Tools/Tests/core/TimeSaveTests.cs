using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BeaverTown;

// The trusted time, the rules of the timers, the safe save and the limits of the times.
static class TimeSaveTests
{
    public static int checks, failed;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failed++; Console.WriteLine("FAIL: " + what); }
    }

    static bool Near(double a, double b) => Math.Abs(a - b) < 1e-6;

    class Fake : IMonotonicClock
    {
        public double Seconds { get; set; } = 1000;
        public string BootId { get; set; } = "boot1";
    }

    const double T0 = 1800000000;

    class Device
    {
        public readonly Fake Mono = new Fake();
        public double Utc = T0;
        public TrustedClock Clock;

        public Device(ClockState saved = null)
        {
            Clock = new TrustedClock(Mono, () => Utc);
            Clock.Load(saved);
        }

        public void Pass(double seconds) { Utc += seconds; Mono.Seconds += seconds; }

        // The phone starts again: the monotonic clock starts from 0, the game is opened anew.
        public void Restart(double away, string boot)
        {
            ClockState saved = Clock.Save();
            Utc += away;
            Mono.Seconds = 30;
            Mono.BootId = boot;
            Clock = new TrustedClock(Mono, () => Utc);
            Clock.Load(saved);
        }
    }

    public static void Run(string root, string asset)
    {
        Clock();
        Server();
        Tasks();
        Renewable();
        Save(root);
        Limits(asset);
    }

    static void Clock()
    {
        var d = new Device();
        Check(Near(d.Clock.Now(), T0) && !d.Clock.Confirmed, "new game: the device time, not confirmed");
        d.Pass(100);
        Check(Near(d.Clock.Now(), T0 + 100), "time passes");

        // (a) set back and forward by hand: nothing changes
        d.Utc -= 100000;
        Check(Near(d.Clock.Now(), T0 + 100), "set back changes nothing");
        d.Pass(10);
        Check(Near(d.Clock.Now(), T0 + 110), "and time goes on");
        d.Utc += 1000000;
        Check(Near(d.Clock.Now(), T0 + 110), "set forward changes nothing while the phone runs");

        // forward jump without a server, after a restart: at most one hour past the latest time seen
        d = new Device();
        d.Clock.Now();
        d.Restart(864000, "boot2");
        Check(Near(d.Clock.Now(), T0 + 3600) && !d.Clock.Confirmed, "restart, device far ahead: one hour");
        d.Pass(5);
        d.Utc += 999999;
        Check(Near(d.Clock.Now(), T0 + 3605), "asked again: no second hour");
        d.Restart(-5000000, "boot3");
        Check(Near(d.Clock.Now(), T0 + 3605), "restart, device behind: the latest time seen");
        d.Restart(0, "boot4");
        d = new Device();
        d.Clock.Now();
        d.Restart(120, "boot2");
        Check(Near(d.Clock.Now(), T0 + 120), "restart, honest device");

        // without a boot id a restart is seen from the numbers
        d = new Device();
        d.Mono.BootId = "";
        d.Mono.Seconds = 50000;
        d.Clock.Now();
        d.Pass(10);
        d.Clock.Now();
        d.Restart(600, "");
        Check(Near(d.Clock.Now(), T0 + 610), "no boot id: the smaller reading shows the restart");

        // daylight saving: only the text of the local time changes, the UTC seconds do not
        long before = new DateTimeOffset(2027, 3, 28, 1, 59, 59, TimeSpan.FromHours(1)).ToUnixTimeSeconds();
        long after = new DateTimeOffset(2027, 3, 28, 3, 0, 0, TimeSpan.FromHours(2)).ToUnixTimeSeconds();
        Check(after - before == 1, "summer time: one second is one second");
        d = new Device { Utc = before };
        d.Clock.Now();
        d.Pass(after - before);
        Check(Near(d.Clock.Now(), after), "the game time goes over the change");

        // the development shift moves the trusted time and keeps it confirmed
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        d = new Device();
        d.Clock.ApplyServer(T0);
        d.Clock.DevShift(7200);
        Check(Near(d.Clock.Now(), T0 + 7200) && d.Clock.Confirmed, "shifted");
        d.Clock.DevShift(-100);
        d.Clock.ApplyServer(T0);
        Check(Near(d.Clock.Now(), T0 + 7200), "the server keeps the shift");
#endif
    }

    static void Server()
    {
        var d = new Device();
        d.Utc = T0 - 40000; // a wrong clock
        d.Clock.Now();
        d.Clock.ApplyServer(T0);
        Check(Near(d.Clock.Now(), T0) && d.Clock.Confirmed, "server: forward jump taken, confirmed");
        d.Utc += 555555;
        d.Pass(50);
        Check(Near(d.Clock.Now(), T0 + 50) && d.Clock.Confirmed, "counted on by the monotonic clock");

        // the app closed and opened again, the phone never off: still confirmed
        ClockState saved = d.Clock.Save();
        var again = new Device(saved);
        again.Mono.Seconds = d.Mono.Seconds + 5000;
        again.Utc = 0;
        Check(Near(again.Clock.Now(), T0 + 5050) && again.Clock.Confirmed, "confirmed across a restart of the app");

        // restart of the phone: no longer confirmed, until the server answers
        d.Restart(20000, "boot2");
        Check(!d.Clock.Confirmed, "restart: not confirmed");
        d.Clock.ApplyServer(T0 + 25000);
        Check(Near(d.Clock.Now(), T0 + 25000) && d.Clock.Confirmed, "confirmed again");

        // a later server answer that is behind: the time does not go back
        d.Clock.ApplyServer(T0 + 24000);
        Check(Near(d.Clock.Now(), T0 + 25000), "never back");
        d.Pass(1500);
        Check(Near(d.Clock.Now(), T0 + 25500), "goes on once the server has caught up");

        // the very first answer may correct a device that was far ahead
        var wrong = new Device { Utc = T0 + 100000000 };
        wrong.Clock.Now();
        wrong.Clock.ApplyServer(T0);
        Check(Near(wrong.Clock.Now(), T0), "first answer ever corrects the date of the device");

        Check(ServerTime.TryParseDate("Sun, 13 Dec 2026 20:47:05 GMT", out double utc)
              && utc == new DateTimeOffset(2026, 12, 13, 20, 47, 5, TimeSpan.Zero).ToUnixTimeSeconds() + 0.5, "date header");
        foreach (string bad in new[] { null, "", "today", "Thu, 01 Jan 1970 00:00:00 GMT" })
            Check(!ServerTime.TryParseDate(bad, out _), "not a time: " + bad);
        Check(ServerTime.Median(new double[] { 5, 100, 6 }) == 6 && ServerTime.Median(new double[] { 4, 8 }) == 6
              && ServerTime.Median(new double[] { 7 }) == 7 && ServerTime.Median(new double[0]) == 0, "median");
    }

    static void Tasks()
    {
        Check(TimeRules.MayCollect(3599, 3600, false) && !TimeRules.MayCollect(3600, 3600, false) && TimeRules.MayCollect(3600, 3600, true), "the threshold");

        // trips: a short one ends without internet, a long one waits with all its wood
        foreach (long length in new long[] { 300, 3600, 20000 })
        {
            var logic = TripLogic.CreateNew(2, 10);
            logic.TrySend(2, 1000, length, out Trip trip, out _);
            bool confirmed = false;
            Predicate<Trip> may = t => TimeRules.MayCollect(t.endUtc - t.startUtc, 3600, confirmed);
            TripDelivery first = logic.Deliver(1000 + length, 1000, may);
            if (length < 3600) Check(first.Stored == 20 && logic.Trips.Count == 0, "short trip without internet");
            else
            {
                Check(first.Stored == 0 && !first.Changed && trip.load == 20 && logic.Trips.Count == 1 && logic.FreeCount == 0, "long trip waits " + length);
                confirmed = true;
                Check(logic.Deliver(1000 + length, 1000, may).Stored == 20 && logic.Trips.Count == 0, "collected once confirmed");
            }
        }

        // bridges: the same, nothing is lost
        IList<BridgeLevel> levels = new GameBalanceData().GetBridgeLevels();
        var beavers = TripLogic.CreateNew(1, 10);
        var bridge = new BridgeData { level = 4, targetLevel = 5, xpLevel = 4, builderIds = new List<int> { 1 }, buildStartUtc = 1000, buildEndUtc = 4600, buildTotalSeconds = 3600 };
        var r = BridgeLogic.Advance(bridge, 999999, levels, 8, beavers, null, null, false, false);
        Check(!r.Finished && bridge.level == 4 && bridge.targetLevel == 5 && bridge.builderIds.Count == 1, "long build waits");
        r = BridgeLogic.Advance(bridge, 999999, levels, 8, beavers, null, null, false, true);
        Check(r.Finished && bridge.level == 5 && bridge.builtAtUtc == 4600, "long build ends at its own time");

        // research: the same, with start and end in the save
        var data = new BuildingData { level = 1 };
        data.TryStartTask("short", 100, 1000);
        data.TryStartTask("long", 3600, 1000);
        Check(data.tasks[1].startUtc == 1000 && data.tasks[1].endUtc == 4600, "start and end");
        Check(data.TakeFinishedTasks(99999, false, 3600).Single().id == "short" && data.tasks.Count == 1, "long task waits");
        Check(data.TakeFinishedTasks(99999, true, 3600).Single().id == "long", "long task collected");
        Check(Texts.Get("time.connect") == "Connect to the internet to collect"
              && Texts.Get("save.newer") == "This save is from a newer version. Update the game to continue."
              && Texts.Get("save.unreadable") == "Your save could not be read. Start a new game?" && Texts.Get("save.newStart") == "Start new game", "texts");
    }

    static void Renewable()
    {
        Check(TimeRules.LostSeconds(0, T0, 28800) == 0, "new game loses nothing");
        Check(TimeRules.LostSeconds(T0, T0 + 28800, 28800) == 0, "8 hours count in full");
        Check(TimeRules.LostSeconds(T0, T0 + 30000, 28800) == 1200, "the rest does not count");
        Check(TimeRules.LostSeconds(T0, T0 - 100, 28800) == 0, "never backwards");
        var board = OrderBoard.FromSave((IList<OrderSlot>)null, 2);
        board.Slots[0].state = OrderState.Waiting;
        board.Slots[0].waitEndUtc = 40000;
        board.Slots[0].waitTotalSeconds = 40000;
        double away = 86400;
        board.Delay(TimeRules.LostSeconds(0.5, 0.5 + away, 28800));
        Check(OrderBoard.WaitRemaining(board.Slots[0], away) == Math.Min(40000, 40000 + (86400 - 28800) - 86400), "a day away counts as 8 hours");
        Check(board.Slots[0].waitEndUtc - away == 40000 - 28800, "what is left of the wait");
        Check(board.Slots[1].waitEndUtc == 0, "a slot that waits for nothing stays");
    }

    static SaveData Data(double wood) => new SaveData { wood = wood, lastSavedUtc = 5, beavers = new List<Beaver>() };

    static string Folder(string root, string name)
    {
        string dir = Path.Combine(root, "time_" + name);
        Directory.CreateDirectory(dir);
        SaveFile.DeleteAll(dir);
        return dir;
    }

    static void Save(string root)
    {
        string dir = Folder(root, "a");
        string main = Path.Combine(dir, SaveFile.FileName), bak = Path.Combine(dir, SaveFile.BackupName),
               older = Path.Combine(dir, SaveFile.OlderBackupName), temp = Path.Combine(dir, SaveFile.TempName);
        Check(SaveFile.ReadState(dir, null).Status == SaveStatus.NoFile, "no file");
        for (int i = 1; i <= 3; i++) SaveFile.Write(dir, Data(i));
        Func<string, double> wood = path => { SaveCodec.TryParse(File.ReadAllText(path), out SaveData s, out _); return s.wood; };
        Check(wood(main) == 3 && wood(bak) == 2 && wood(older) == 1 && !File.Exists(temp), "the save and two backups");

        // the check sum
        string text = File.ReadAllText(main);
        Check(SaveSeal.Verify(text) && text.Contains("\"seal\": \""), "sealed");
        Check(!SaveSeal.Verify(text.Replace("\"wood\": 3", "\"wood\": 999")), "edited by hand");
        Check(!SaveSeal.Verify(SaveCodec.ToJson(Data(3))) && !SaveSeal.Verify("") && !SaveSeal.Verify(null), "no seal");
        File.WriteAllText(main, text.Replace("\"wood\": 3", "\"wood\": 999"));
        var read = SaveFile.ReadState(dir, null);
        Check(read.Status == SaveStatus.Ok && read.Data.wood == 2 && read.From == SaveFile.BackupName, "edited: the backup");
        File.WriteAllText(main, SaveCodec.ToJson(Data(999)));
        Check(SaveFile.Read(dir, null).wood == 2, "seal removed: the backup");

        // damaged files one after another
        File.WriteAllText(main, "garbage");
        File.WriteAllText(bak, "{");
        read = SaveFile.ReadState(dir, null);
        Check(read.Status == SaveStatus.Ok && read.Data.wood == 1 && read.From == SaveFile.OlderBackupName, "the older backup");
        SaveFile.Write(dir, Data(4));
        Check(wood(main) == 4 && File.ReadAllText(bak) == "{" && wood(older) == 1, "a damaged save pushes no backup away");

        File.WriteAllText(main, "x"); File.WriteAllText(bak, "y"); File.WriteAllText(older, "z");
        Check(SaveFile.ReadState(dir, null).Status == SaveStatus.Unreadable && File.ReadAllText(main) == "x", "unreadable, left as it is");
        SaveFile.SetAside(dir);
        Check(SaveFile.ReadState(dir, null).Status == SaveStatus.NoFile && File.ReadAllText(main + ".unreadable") == "x", "a new game keeps the old files aside");

        // broken off while writing
        dir = Folder(root, "b");
        main = Path.Combine(dir, SaveFile.FileName);
        temp = Path.Combine(dir, SaveFile.TempName);
        SaveFile.Write(dir, Data(1)); SaveFile.Write(dir, Data(2));
        File.WriteAllText(temp, File.ReadAllText(main).Substring(0, 40));
        Check(SaveFile.Read(dir, null).wood == 2, "half a temp file: the save is whole");
        File.Delete(main);
        Check(SaveFile.Read(dir, null).wood == 1, "half a temp file and no save: the backup");
        SaveFile.Write(dir, Data(3));
        File.Copy(main, temp, true);
        File.Delete(main);
        Check(SaveFile.ReadState(dir, null).From == SaveFile.TempName && SaveFile.Read(dir, null).wood == 3, "stopped before the swap: the finished temp file");

        // a newer version is never written over
        dir = Folder(root, "c");
        main = Path.Combine(dir, SaveFile.FileName);
        SaveFile.Write(dir, Data(1)); SaveFile.Write(dir, Data(2));
        string newer = File.ReadAllText(main).Replace("\"version\": 14", "\"version\": 15");
        File.WriteAllText(main, newer);
        Check(SaveFile.ReadState(dir, null).Status == SaveStatus.Newer && SaveFile.Read(dir, null) == null, "newer: no older backup instead");
        bool refused = false;
        try { SaveFile.Write(dir, Data(5)); } catch (InvalidOperationException) { refused = true; }
        SaveFile.SetAside(dir);
        Check(refused && File.ReadAllText(main) == newer, "newer stays untouched");

        // an older version loads without a seal and is written sealed
        dir = Folder(root, "d");
        main = Path.Combine(dir, SaveFile.FileName);
        File.WriteAllText(main, "{ \"version\": 1, \"wood\": 7, \"lastSavedUtc\": 100 }");
        read = SaveFile.ReadState(dir, null);
        Check(read.Status == SaveStatus.Ok && read.Data.wood == 7 && read.Data.clock == null, "version 1 loads");
        SaveFile.Write(dir, read.Data);
        Check(SaveSeal.Verify(File.ReadAllText(main)) && File.ReadAllText(Path.Combine(dir, SaveFile.BackupName)).Contains("\"version\": 1,"), "old file kept as backup");

        // the clock in the save
        var data = Data(1);
        data.clock = new ClockState { MaxSeenUtc = T0 + 0.25, AnchorUtc = T0, AnchorMono = 12.5, BootId = "b\"1", FromServer = true, EverFromServer = true };
        SaveFile.Write(dir, data);
        ClockState c = SaveFile.Read(dir, null).clock;
        Check(c.MaxSeenUtc == T0 + 0.25 && c.AnchorUtc == T0 && c.AnchorMono == 12.5 && c.BootId == "b\"1" && c.FromServer && c.EverFromServer, "clock saved");
        Check(!SaveCodec.TryParse(SaveCodec.ToJson(data).Replace("\"anchorMono\": 12.5", "\"anchorMono\": -1"), out _, out _), "broken clock");
        SaveFile.DeleteAll(dir);
    }

    static void Limits(string asset)
    {
        var b = new GameBalanceData();
        Check(b.maxBuildSeconds == 86400 && b.maxExpeditionSeconds == 432000 && b.longTimerThresholdSeconds == 3600
              && b.offlineRefillCapSeconds == 28800 && b.trustedForwardJumpMaxSeconds == 3600, "the limits");
        Check(b.TimeLimitProblems().Count == 0, "built-in numbers keep them: " + string.Join("; ", b.TimeLimitProblems()));
        b.bridgeLevels[4].buildSeconds = 90000;
        b.tripDurationSeconds = 500000;
        Check(b.TimeLimitProblems().Count == 2, "too long is reported");
        Check(b.timeServers.Count >= 2 && b.timeServers.Count <= 3 && b.timeServers.All(u => u.StartsWith("https://") && !u.Contains("?")), "servers: https, nothing sent");
        Check(b.timeSyncTimeoutSeconds == 5 && b.timeSyncMinIntervalSeconds == 60, "timeout and pause");

        string text = File.ReadAllText(asset).Replace("\r\n", "\n");
        foreach (string line in new[] { "trustedForwardJumpMaxSeconds: 3600", "longTimerThresholdSeconds: 3600", "maxBuildSeconds: 86400", "maxExpeditionSeconds: 432000",
                                        "offlineRefillCapSeconds: 28800", "timeSyncTimeoutSeconds: 5", "timeSyncMinIntervalSeconds: 60" })
            Check(text.Contains("  " + line + "\n"), "asset: " + line);
        foreach (string url in b.timeServers) Check(text.Contains("  - " + url + "\n"), "asset server " + url);
        var times = Regex.Matches(text, @"    buildSeconds: ([0-9.]+)\n").Cast<Match>().Select(m => double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Check(times.Count > 0 && times.All(s => s <= 86400), "asset: no level over the limit");
        double trip = double.Parse(Regex.Match(text, @"tripDurationSeconds: ([0-9.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Check(trip <= 432000, "asset: trip inside the limit");
    }
}
