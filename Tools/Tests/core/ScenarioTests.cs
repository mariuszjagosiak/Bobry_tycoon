using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BeaverTown;

/// <summary>The scenario engine (parser, runner, report), the scenario files and the saves they use.</summary>
static class ScenarioTests
{
    public static int checks, failed;

    static void Check(bool ok, string what)
    {
        checks++;
        if (ok) return;
        failed++;
        Console.WriteLine("FAIL: " + what);
    }

    // A game that is a dictionary: commands are noted, questions are answered from it.
    class FakeHost : IScenarioHost
    {
        public readonly Dictionary<string, string> Answers = new Dictionary<string, string>();
        public readonly List<string> Done = new List<string>();

        public string Do(string key, string[] args)
        {
            Done.Add(key + " " + string.Join(",", args));
            if (key == "reset save") throw new InvalidOperationException("boom");
            if (key == "tap") return args[0] == "nothing" ? "there is nothing to tap" : args[0] == "note" ? "ok: a note" : null;
            return null;
        }

        public string Ask(string[] query)
        {
            string key = string.Join(" ", query);
            if (!Answers.TryGetValue(key, out string value)) throw new ScenarioError("unknown question: " + key);
            return value;
        }
    }

    public static void Run(string asset)
    {
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(asset))));
        Parser();
        Compare();
        Runner();
        Fixtures(root);
        Files(root);
        Rules(root);
        Fixes(root);
        QuestionMatching(root);
        Fourth(root);
    }

    static void Parser()
    {
        List<string> w = ScenarioParser.Words("expect  window title  contains \"clay pit\"   # comment \"x\"", out string error);
        Check(error == null && w.SequenceEqual(new[] { "expect", "window", "title", "contains", "clay pit" }), "words, quotes and comment");
        ScenarioParser.Words("tap \"open", out error);
        Check(error != null, "an open quote is an error");
        Check(ScenarioParser.Words("   # only a comment", out error).Count == 0 && error == null, "a comment line is nothing");

        List<ScenarioStep> steps = ScenarioParser.Parse("# a\n\nreset save\n  Tap  Plot:Mouse_House \nsend beavers 2\nadvance time 5m\nexpect not level == 3\nexpect window open\n" +
                                                         "expect window title contains \"clay pit\"\nremember x = resource clay\nfly away\ntap\nexpect\nexpect level ==\nremember y resource");
        Check(steps.Count == 13, "steps: " + steps.Count);
        Check(steps[0].Kind == StepKind.Command && steps[0].Key == "reset save" && steps[0].Line == 3, "a two word command");
        Check(steps[1].Key == "tap" && steps[1].Args.SequenceEqual(new[] { "Plot:Mouse_House" }), "a one word command keeps its argument");
        Check(steps[2].Key == "send beavers" && steps[2].Args[0] == "2", "send beavers 2");
        Check(steps[4].Kind == StepKind.Expect && steps[4].Not && steps[4].Query.SequenceEqual(new[] { "level" }) && steps[4].Op == "==" && steps[4].Value == "3", "expect not");
        Check(steps[5].Kind == StepKind.Expect && steps[5].Op == "" && steps[5].Query.SequenceEqual(new[] { "window", "open" }), "expect without a comparison");
        Check(steps[6].Op == "contains" && steps[6].Value == "clay pit", "a quoted value");
        Check(steps[7].Kind == StepKind.Remember && steps[7].Name == "x" && steps[7].Query.SequenceEqual(new[] { "resource", "clay" }), "remember");
        Check(steps.Skip(8).All(s => s.Kind == StepKind.Unknown && !string.IsNullOrEmpty(s.Error)), "what cannot be understood is a step that fails");

        Check(ScenarioParser.TryParseSeconds("90", out double s) && s == 90 && ScenarioParser.TryParseSeconds("5m", out s) && s == 300
              && ScenarioParser.TryParseSeconds("2h", out s) && s == 7200 && ScenarioParser.TryParseSeconds("1.5s", out s) && s == 1.5, "times");
        Check(!ScenarioParser.TryParseSeconds("soon", out _) && !ScenarioParser.TryParseSeconds("-5", out _) && !ScenarioParser.TryParseSeconds("", out _), "bad times");
    }

    static void Compare()
    {
        string problem;
        Check(ScenarioCompare.Holds("5", "==", "5.0", out problem) && ScenarioCompare.Holds("10", ">", "9", out problem) && !ScenarioCompare.Holds("10", "<", "9", out problem), "numbers are numbers");
        Check(ScenarioCompare.Holds("5", "<=", "5", out problem) && ScenarioCompare.Holds("5", ">=", "5", out problem) && ScenarioCompare.Holds("4", "!=", "5", out problem), "equal and not equal");
        Check(ScenarioCompare.Holds("Wood", "==", "wood", out problem) && ScenarioCompare.Holds("Send beavers to the Clay Pit", "contains", "clay pit", out problem), "words ignore the case");
        Check(ScenarioCompare.Holds("true", "", "", out problem) && !ScenarioCompare.Holds("false", "", "", out problem), "no comparison means true");
        Check(!ScenarioCompare.Holds("abc", "<", "5", out problem) && problem != null, "'<' needs numbers");
    }

    static void Runner()
    {
        var host = new FakeHost();
        host.Answers["level"] = "3";
        host.Answers["window title"] = "Send beavers to the forest";
        host.Answers["window open"] = "true";
        host.Answers["resource clay"] = "12.5";
        host.Answers["boom"] = "x";

        string text = "tap tree\nexpect level == 3\nexpect level == 4\nexpect not level == 4\nexpect window open\nexpect not window open\n" +
                      "expect window title contains \"forest\"\nexpect nothing == 1\ntap nothing\nreset save\nfly\nexpect level < $none\n" +
                      "remember c = resource clay\nexpect resource clay == $c\nexpect level > $c\ntap note\nadvance time 10";
        ScenarioReport report = ScenarioRunner.RunAll("demo", text, host);
        Check(report.Results.Count == 17, "every step is run, also after a FAIL: " + report.Results.Count);
        bool[] expected = { true, true, false, true, true, false, true, false, false, false, false, false, true, true, false, true, true };
        for (int i = 0; i < report.Results.Count; i++)
            Check(report.Results[i].Ok == expected[i], "step " + (i + 1) + " " + report.Results[i].Step.Text + " -> " + report.Results[i].Ok + " " + report.Results[i].Detail);
        Check(report.Results[2].Detail.Contains("expected == 4") && report.Results[2].Detail.Contains("actual 3"), "FAIL tells what was expected and what was there: " + report.Results[2].Detail);
        Check(report.Results[7].Detail.Contains("unknown question"), "an unknown question fails");
        Check(report.Results[8].Detail.Contains("nothing to tap"), "a command that fails says why");
        Check(report.Results[9].Detail.Contains("InvalidOperationException"), "an exception of the game is a FAIL, not a crash");
        Check(report.Results[10].Detail.Contains("unknown command"), "an unknown command fails");
        Check(report.Results[11].Detail.Contains("nothing remembered"), "a missing variable fails");
        Check(report.Results[15].Detail == "a note", "a note of a command is kept");
        Check(host.Done.Contains("tap tree") && host.Done.Contains("advance time 10"), "the commands reach the game");
        Check(report.OkCount + report.FailCount == report.Results.Count && report.OkCount == 9 && report.FailCount == 8, "counts " + report.Summary);

        string shown = report.ToText();
        Check(shown.StartsWith("Scenario: demo") && shown.Contains("OK   tap tree") && shown.Contains("FAIL expect level == 4") && shown.TrimEnd().EndsWith("9 OK, 8 FAIL"), "the report: " + shown);
        string all = ScenarioReport.Combine(new[] { report, ScenarioRunner.RunAll("other", "tap tree", host) });
        Check(all.Contains("FAIL demo: 9 OK, 8 FAIL") && all.Contains("OK   other: 1 OK, 0 FAIL") && all.Contains("Total: 10 OK, 8 FAIL"), "one report of a whole run: " + all);
    }

    class FakeMono : IMonotonicClock
    {
        public double Now = 5000;
        public string Boot = "boot-1";
        public double Seconds => Now;
        public string BootId => Boot;
    }

    // The second run: the shift of the clock, the folders of a run, the gaps of the windows, the labels of the grid, the view.
    static void Fixes(string root)
    {
        // (b) A shift of the game time is saved with the clock and is still there after the game is started again.
        var mono = new FakeMono();
        double device = 1_800_000_000;
        var first = new TrustedClock(mono, () => device);
        first.Load(null);
        first.ApplyServer(device);
        double before = first.Now();
        first.DevShift(150);
        Check(first.Now() >= before + 150 - 0.01, "the shift is in the clock");
        var data = TripLogic.CreateNew(5, 10).ToSave(0, 100);
        data.clock = first.Save();
        Check(SaveCodec.TryParse(SaveCodec.ToJson(data), out SaveData read, out string error) && read.clock.DevOffset == 150 && read.clock.MaxSeenUtc >= before + 150 - 0.01,
              "the shift is in the save: " + error);
        mono.Now += 3;
        var second = new TrustedClock(mono, () => device + 3);
        second.Load(read.clock);
        Check(second.Now() >= before + 150 + 3 - 0.5, "after a restart of the game the shift is still there");
        mono.Boot = "boot-2"; // the device was started again: the clock of the device is used, never earlier than the latest time seen
        var third = new TrustedClock(mono, () => device + 20);
        third.Load(read.clock);
        Check(third.Now() >= before + 150 - 0.01, "and after a restart of the device");

        string scripts = Path.Combine(root, "Assets", "_Game", "Scripts");
        Func<string, string> read2 = name => File.ReadAllText(Path.Combine(scripts, name + ".cs"));
        string boot = read2("GameBootstrap"), save = read2("SaveSystem"), panel = read2("DevInspector"), driver = read2("ScenarioDriver");
        Check(!boot.Contains("persistentDataPath") && boot.Contains("SaveSystem.Folder") && save.Contains("directory = Folder;"),
              "the clock, the save and the start read the same folder (the one of a scenario run)");

        // The one rule of the windows: the buttons stand wholly inside the frame, 3 percent of the height of the window over the
        // bottom bar and under the content above them.
        foreach (WindowSpec w in WindowGaps.All)
        {
            string who = w.Name + " (" + w.Height + ")";
            Check(w.GapToBar >= WindowGaps.Share, who + ": gap to the bottom bar " + w.GapToBar);
            Check(w.GapToContent >= WindowGaps.Share, who + ": gap to the content above " + w.GapToContent);
            Check(w.ButtonBottom > w.PaperBottom && w.ButtonTop < w.Height * 0.5f - w.BottomInset, who + ": the buttons are inside the frame");
            foreach (float[] button in w.Buttons)
                Check(Math.Abs(button[0]) + button[1] * 0.5f <= w.Width * 0.5f - w.SideInset, who + ": a button is inside at the sides");
            Check(WindowGaps.Find(w.Name, w.Height) == w, who + ": found by name and height");
        }
        Check(WindowGaps.All.Length == 9, "every window has its place");
        string orders = read2("ProgressUI"), market = read2("MarketUI"), storage = read2("StorageUI"), village = read2("VillageUI"), trips = read2("TripWindows");
        Check(orders.Contains("WindowGaps.Orders.ButtonY") && market.Contains("WindowGaps.Market.ButtonY") && storage.Contains("WindowGaps.Storage.ButtonY")
              && village.Contains("WindowGaps.Plot.ButtonY") && village.Contains("WindowGaps.Quests.ButtonY") && village.Contains("WindowGaps.Lodge.ButtonY")
              && village.Contains("WindowGaps.Source.ButtonY") && trips.Contains("WindowGaps.Trip.ButtonY"), "the windows use the places that are tested");
        Check(market.Contains("WindowGaps.Market.Height") && storage.Contains("WindowGaps.Storage.Height") && orders.Contains("OrderLayout.PanelHeight") && OrderLayout.PanelHeight == WindowGaps.Orders.Height,
              "the windows have the size that is tested");
        Check(village.Contains("WindowGaps.QuestRowPitch") && village.Contains("WindowGaps.PlotStatusY") && storage.Contains("WindowGaps.StorageHintY") && market.Contains("WindowGaps.MarketRowY"),
              "the lowest content has the tested place");

        // The writing on the signs: big against the board, and readable also on the grey board.
        float[] ink = { 0.27f, 0.13f, 0.03f };
        float[] board = Readability.SignBoard;
        float tint = Readability.SignLockedTint;
        float normal = Readability.Contrast(ink[0], ink[1], ink[2], board[0], board[1], board[2]);
        float locked = Readability.Contrast(ink[0], ink[1], ink[2], board[0] * tint, board[1] * tint, board[2] * tint);
        Check(normal >= Readability.SignContrast, "the writing on the sign: contrast " + normal);
        Check(locked >= Readability.SignContrast, "the writing on the grey sign: contrast " + locked);
        double lightNormal = Readability.Luminance(board[0], board[1], board[2]), lightLocked = Readability.Luminance(board[0] * tint, board[1] * tint, board[2] * tint);
        Check((lightNormal + 0.05) / (lightLocked + 0.05) >= 1.25, "the grey sign still looks different from the open one");
        float fieldHigh = Readability.SignFieldHeight * 475f / 1100f, fieldWide = Readability.SignFieldWidth * 1220f / 1230f;
        float letters = Readability.SignFontSize(fieldWide, fieldHigh, 0.05f, 0f); // a sign of height 1: its text size, three lines, short words
        Check(letters >= 0.15f, "the letters are at least 15 percent of the height of the sign: " + letters);
        Check(letters * 3f * Readability.SignLine <= fieldHigh, "three lines fit in the writing field");
        Check(Readability.SignFieldWidth <= 0.85f, "the nails at the sides stay free");
        string bridgeVisuals = read2("BridgeVisuals"), villageVisuals = read2("VillageVisuals");
        Check(bridgeVisuals.Contains("Readability.SignFieldHeight") && villageVisuals.Contains("Readability.SignFieldHeight") && villageVisuals.Contains("Readability.SignLockedTint")
              && !villageVisuals.Contains("0.65f, 0.65f"), "the signs use the tested numbers");

        // The labels of the grid far out: grow, but a letter of a square and a coordinate fit in the square, and the coordinates do not touch.
        float cell = 2f;
        foreach (float zoom in new[] { 2f, 0.57f, 0.3f, 0.2f, 0.145f, 0.1f })
        {
            float scale = DevGridMath.LabelScale(zoom);
            Check(scale >= 1f && scale <= 1.5f, "scale " + scale);
            Check(DevGridMath.LabelWidth(4, scale) <= cell, "a letter of a square (4 characters) fits in the square at zoom " + zoom);
            Check(DevGridMath.LabelHeight(scale) * 2f <= cell, "a letter and a coordinate fit one over the other at zoom " + zoom);
            Check(DevGridMath.LabelWidth(7, scale) <= cell * 5, "the coordinates of two main lines do not touch at zoom " + zoom);
        }
        Check(DevGridMath.LabelScale(0.145f) > DevGridMath.LabelScale(0.57f), "bigger far out");
        string grid = read2("DevGrid");
        Check(grid.Contains("row == bottom + 1") && grid.Contains("column == left && row != bottom + 1") && grid.Contains("Backed("), "the coordinates are on a dark ground and only at the edge far out");

        // The Violations counter: the checks of the player's view are off in the whole-map view of the dev tools.
        Check(panel.Contains("wideView") && panel.Contains("if (!wideView) CheckTexts") && panel.Contains("if (wideView ||"), "the checks of the player's view are off in the whole-map view");
        Check(panel.Contains("new Vector2(10f, 4f), TextAnchor.MiddleLeft, true); // bottom left"), "the line of the scenario is at the bottom left, under every window");
        Check(driver.Contains("DevGrid>()?.Set(false)"), "every scenario starts without the grid");

        // The scenarios: the grid is on for the pictures of the whole map, the panel is shown once, and the clay is counted from a mark.
        foreach (string name in new[] { "S03_level_and_dev_ui", "S05_regression_plots_and_lodge" })
        {
            string text = File.ReadAllText(Path.Combine(Folder(root), name + ".txt"));
            Check(text.IndexOf("grid on", StringComparison.Ordinal) > 0 && text.IndexOf("grid on", StringComparison.Ordinal) < text.IndexOf("whole_map_with_grid", StringComparison.Ordinal), name + ": grid on before the picture");
        }
        string s00 = File.ReadAllText(Path.Combine(Folder(root), "S00_reset_check.txt"));
        Check(s00.Contains("show scenarios") && s00.Contains("screenshot scenarios_panel_open") && s00.Contains("hide scenarios"), "S00 shows the scenario panel once");
        foreach (string name in new[] { "S02_expedition_and_save", "S06_regression_market_storage_orders" })
        {
            string text = File.ReadAllText(Path.Combine(Folder(root), name + ".txt"));
            Check(text.Contains("mark resources") && text.Contains("gained clay") && !text.Contains("expect resource clay"), name + ": clay is counted from a mark");
        }
        string s07 = File.ReadAllText(Path.Combine(Folder(root), "S07_regression_save_migration.txt"));
        Check(!s07.Contains("brickworks\n") && s07.Contains("plots built count == 1"), "S07: no Brickworks, old plots are left out");
        Func<string, string> scenario = name => File.ReadAllText(Path.Combine(Folder(root), name + ".txt"));
        Func<string, int> frames = text => (text.Length - text.Replace("expect window buttons inside frame == yes", "").Length) / "expect window buttons inside frame == yes".Length;
        Check(frames(scenario("S01_sources_window")) >= 3 && frames(scenario("S05_regression_plots_and_lodge")) >= 2 && frames(scenario("S06_regression_market_storage_orders")) >= 3
              && frames(scenario("S08_quests")) >= 2, "the windows with buttons at the bottom are checked in the scenarios");
        string s08 = scenario("S08_quests");
        Check(s08.Contains("tap button:Quests") && s08.Contains("screenshot quests_window") && s08.Contains("expect not window open"), "S08 opens, shows and closes the quests window");
        string s04b = scenario("S04_regression_core");
        Check(s04b.IndexOf("camera to plot:", StringComparison.Ordinal) < s04b.IndexOf("screenshot village_built", StringComparison.Ordinal)
              && s04b.IndexOf("screenshot village_built", StringComparison.Ordinal) < s04b.IndexOf("camera back", StringComparison.Ordinal), "S04: the view goes to the right bank for the picture and comes back");
        var camera = ScenarioParser.Parse("camera to plot:squirrel_house\ncamera at 10 2\ncamera back\nexpect window buttons inside frame == yes");
        Check(camera.All(s => s.Kind != StepKind.Unknown), "the camera commands and the frame question are understood");
        string s04 = File.ReadAllText(Path.Combine(Folder(root), "S04_regression_core.txt"));
        Check(s04.Contains("bridge 1 phase == Building") && !s04.Contains("beavers walking"), "S04: the state of the building, not the walking");
        var steps = ScenarioParser.Parse("grid on\ngrid off\nshow scenarios\nhide scenarios\nmark resources\nexpect gained clay == 4");
        Check(steps.All(s => s.Kind != StepKind.Unknown), "the new commands are understood");
    }

    // The questions: one matching for the game and the tests (the longest known question, any number of words).
    static void QuestionMatching(string root)
    {
        string[][] known =
        {
            new[] { "window", "buttons", "inside", "frame" }, new[] { "window", "open" }, new[] { "plots", "built", "count" }, new[] { "plot", "built", "burrow" },
            new[] { "grid", "fog", "overlaps" }, new[] { "level" }, new[] { "bridge", "1", "phase" }, new[] { "resource", "wood" }
        };
        string[] answers = { "window buttons inside frame", "window open", "plots built", "plot built", "grid fog overlaps", "level", "bridge", "resource" };
        for (int i = 0; i < known.Length; i++)
        {
            string q = ScenarioParser.Question(known[i], out int used);
            Check(q == answers[i] && used == answers[i].Split(' ').Length, "the question '" + string.Join(" ", known[i]) + "' is " + q);
        }
        Check(ScenarioParser.Question(new[] { "window", "buttons" }, out _) == null, "half a question is not one");
        Check(ScenarioParser.Question(new[] { "nonsense", "question" }, out _) == null, "an unknown question is not matched");
        List<ScenarioStep> bad = ScenarioParser.Parse("expect nonsense question == 1\nremember x = another one\nexpect level == 1");
        Check(ScenarioParser.MarkUnknownQuestions(bad) == 2 && bad[0].Kind == StepKind.Unknown && bad[2].Kind == StepKind.Expect, "an unknown question is an error, not a pass");
        // Every question of the table is answered by the host (a case in Ask), so no question is known to the tests only.
        string host = File.ReadAllText(Path.Combine(root, "Assets", "_Game", "Scripts", "ScenarioHost.cs"));
        string ask = host.Substring(host.IndexOf("public string Ask(", StringComparison.Ordinal));
        foreach (string q in ScenarioParser.Questions)
            Check(ask.Contains("case \"" + q + "\":") || (q == "bridge" && ask.Contains("key == \"bridge\"")), "the game answers the question: " + q);
        Check(!ask.Contains("q.Take(2)") && ask.Contains("ScenarioParser.Question(q, out _)"), "the host matches questions with the code of the tests");
    }

    // The fourth run: the quests window, the plot window, the market slider, the storage numbers, the signs, the names of the houses.
    static void Fourth(string root)
    {
        string scripts = Path.Combine(root, "Assets", "_Game", "Scripts");
        Func<string, string> read = name => File.ReadAllText(Path.Combine(scripts, name + ".cs"));
        WindowSpec q = WindowGaps.Quests;
        Check(q.Width <= 1920f - 2f * (336f + 16f), "Quests: room for the Level panel (to x = 336): " + q.Width);
        Check((1080f - q.Height) * 0.5f >= 76f, "Quests: room for the Dev buttons (down to y = 66): " + q.Height);
        Check(q.ContentBottom - q.ButtonTop >= WindowGaps.Share * q.Height, "Quests: eight rows over the Close button");
        float[] ink = WindowGaps.QuestLockedInk, back = WindowGaps.QuestLockedBack, paper = SliderLook.Paper;
        Check(Readability.Contrast(ink[0], ink[1], ink[2], back[0], back[1], back[2]) >= 7f, "locked quests: dark letters on a light ground, contrast " + Readability.Contrast(ink[0], ink[1], ink[2], back[0], back[1], back[2]));
        Check(Readability.Luminance(back[0], back[1], back[2]) > Readability.Luminance(paper[0], paper[1], paper[2]), "the locked row is lighter than the paper (it can be told)");
        Check(WindowGaps.QuestRowPitch >= 76f && WindowGaps.QuestFirstRow + 30f < WindowGaps.Quests.Height * 0.5f - WindowGaps.Quests.BottomInset - 20f, "the rows fit under the title");
        string village = read("VillageUI");
        Check(village.Contains("QuestLock") && village.Contains("QuestRowBack") && village.Contains("QuestLockedInk") && !village.Contains("alpha = status == QuestStatus.Locked"), "locked quests: a padlock and a ground, no faded letters");

        // The window of a plot: seven rows end over the status line, the status over the buttons.
        float lastRow = WindowGaps.PlotRowFirst - (WindowGaps.PlotRows - 1f) * WindowGaps.PlotRowPitch - WindowGaps.PlotRowHeight * 0.5f;
        Check(lastRow >= WindowGaps.PlotStatusY + WindowGaps.PlotStatusHeight * 0.5f, "the plot window: the last of seven rows ends over the status " + lastRow);
        Check(WindowGaps.PlotRowHeight <= WindowGaps.PlotRowPitch, "the rows do not overlap");
        Check(village.Contains("WindowGaps.PlotRowFirst") && village.Contains("(int)WindowGaps.PlotRows"), "the plot window uses the tested rows");

        // The market: the slider and the handle at least 64 high.
        Check(WindowGaps.MarketRowHeight >= 64f, "the slider row is 64 high at least");
        string market = read("MarketUI");
        Check(market.Contains("Mathf.Max(64f, size.y)") && market.Contains("new Vector2(210f, WindowGaps.MarketRowHeight)"), "the slider and the handle are 64 high at least");

        // The storage: the value and the limit on two lines, and they fit the cell also with four digits.
        string storage = read("StorageUI");
        Check(storage.Contains("\\n<size=70%>/ "), "the storage shows the value and the limit on two lines");
        float cellBox = 134f - 8f;
        foreach (string value in new[] { "9,999", "10,000", "12,500" })
        {
            Check(value.Length * WorldLabel.Letter * 34f <= cellBox, "the value fits the cell: " + value);
            Check(("/ " + value).Length * WorldLabel.Letter * 34f * 0.7f <= cellBox, "the limit fits the cell: / " + value);
        }
        Check(storage.Contains("CellWidth - 8f"), "the box of the amount is the width tested");

        // The signs: more letters than before (a quarter), no overlap of the names of the houses.
        float fieldHigh = Readability.SignFieldHeight * 475f / 1100f, fieldWide = Readability.SignFieldWidth * 1220f / 1230f;
        float three = Readability.SignFontSize(fieldWide, fieldHigh, 0.05f, 0f);
        float oldThree = 0.84f * 475f / 1100f * 0.97f / 2.75f; // the letters of the previous step, sign height 1
        Check(three >= oldThree * 1.2f, "three lines: the letters are bigger by a fifth at least: " + three + " against " + oldThree);
        float two = Readability.SignFontSize(fieldWide, fieldHigh, 0.05f, 0f, 2), one = Readability.SignFontSize(fieldWide, fieldHigh, 0.05f, 0f, 1);
        Check(two >= three && two <= three * Readability.SignFewLines + 0.0001f && one >= two - 0.0001f && one <= three * Readability.SignFewLines + 0.0001f, "fewer lines: bigger, up to a quarter more");
        Check(two * 2f * Readability.SignLine <= fieldHigh && three * 3f * Readability.SignLine <= fieldHigh, "the lines fit the writing field");
        Check(read("VillageVisuals").Contains("Split('\\n').Length") && read("BridgeVisuals").Contains("Split('\\n').Length"), "the signs count their lines");
        var plots = VillageDefaults.Plots();
        float names = 0f;
        foreach (PlotDef plot in plots)
        {
            string name = Texts.Get("building." + plot.id);
            float width = name.Length * WorldLabel.Letter * 16f / 48f; // font 16, 48 text units to a world unit
            names = Math.Max(names, width);
            foreach (PlotDef other in plots)
                if (other != plot && Math.Abs(other.row - plot.row) < 100f)
                    Check(Math.Abs(other.x - plot.x) / 100f >= (width + other.id.Length * 0f) + 0.2f || Math.Abs(other.x - plot.x) < 1f, "the names of " + plot.id + " and " + other.id + " do not touch");
        }
        Check(names <= 3.7f, "the longest name of a house is narrower than the columns of the plots: " + names);
        string visuals = read("VillageVisuals");
        Check(visuals.Contains("\"BuildingName_\"") && visuals.Contains("new Vector2(300f, 40f),\n                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 16,") && visuals.Contains("sprite.bounds.size.y + 0.05f"),
              "the name of a house is made as the name of the Great Lodge, over the house");
        Check(read("WorldText").Contains("HideAll") && read("HudUI").Contains("WorldText.HideAll("), "the texts of the map are hidden under a window");
        Check(visuals.Contains("FogTextArea") && read("DevGrid").Contains("FogTextArea") && read("DevGrid").Contains("DevFogOverlaps"), "the grid leaves the text of the fog free");
        Check(read("DevInspector").Contains("ShortStatus") && read("DevInspector").Contains("TextOverflowModes.Ellipsis") && read("DevInspector").Contains("scenarioStatus.textWrappingMode = TextWrappingModes.NoWrap"), "the line of the scenario is one line");
        string s03 = File.ReadAllText(Path.Combine(Folder(root), "S03_level_and_dev_ui.txt"));
        Check(s03.IndexOf("expect grid fog overlaps == 0", StringComparison.Ordinal) > 0, "S03 checks that the grid does not cover the fog text");
    }

    static string ShortName(string name)
    {
        string[] parts = name.Split('_');
        string word = parts.Length > 2 && parts[1] == "regression" ? parts[2] : parts.Length > 1 ? parts[1] : "";
        return (parts[0] + " " + word).Trim();
    }

    static string Folder(string root) => Path.Combine(root, "Tools", "Scenarios");

    static void Files(string root)
    {
        string[] wanted = { "S00_reset_check", "S01_sources_window", "S02_expedition_and_save", "S03_level_and_dev_ui", "S04_regression_core", "S05_regression_plots_and_lodge",
                            "S06_regression_market_storage_orders", "S07_regression_save_migration", "S08_quests" };
        foreach (string name in wanted)
        {
            string path = Path.Combine(Folder(root), name + ".txt");
            Check(File.Exists(path), "the scenario exists: " + name);
            if (!File.Exists(path)) continue;
            List<ScenarioStep> steps = ScenarioParser.Parse(File.ReadAllText(path));
            Check(steps.Count >= 8, name + " has steps");
            Check(ScenarioParser.MarkUnknownQuestions(steps) == 0, name + ": no unknown question");
            Check(steps.All(s => s.Kind != StepKind.Unknown), name + ": every line can be understood " + string.Join("; ", steps.Where(s => s.Kind == StepKind.Unknown).Select(s => s.Line + " " + s.Error)));
            Check(steps.Any(s => s.Key == "screenshot") && steps.Any(s => s.Kind == StepKind.Expect), name + " takes pictures and expects things");
            foreach (ScenarioStep s in steps.Where(s => s.Kind == StepKind.Expect || s.Kind == StepKind.Remember))
            {
                string query = string.Join(" ", s.Query).ToLowerInvariant();
                Check(ScenarioParser.Question(s.Query, out _) != null, name + " line " + s.Line + ": a question the game answers (the same matching as the game): " + query);
            }
            foreach (ScenarioStep s in steps.Where(s => s.Key == "install save"))
                Check(File.Exists(Path.Combine(Folder(root), "saves", s.Args[0] + ".json")), name + ": the save exists: " + s.Args[0]);
        }
        Check(Directory.GetFiles(Folder(root), "*.txt").Length == wanted.Length, "no other file is a scenario");
    }

    // The saves the scenarios load. BT_WRITE_FIXTURES=1 makes them again (once, when the old formats change).
    static void Fixtures(string root)
    {
        string folder = Path.Combine(Folder(root), "saves");
        if (Environment.GetEnvironmentVariable("BT_WRITE_FIXTURES") == "1")
        {
            Directory.CreateDirectory(folder);
            var v12 = TripLogic.CreateNew(5, 10).ToSave(7, 100);
            v12.nuts = 30;
            string old = SaveCodec.ToJson(v12).Replace("\"version\": 13", "\"version\": 12").Replace("\"nuts\": 30", "\"acorns\": 12.5, \"nuts\": 30");
            File.WriteAllText(Path.Combine(folder, "v12_acorns_nuts.json"), old);

            var v13 = TripLogic.CreateNew(5, 10).ToSave(50, 100);
            v13.bridges = new List<BridgeData> { new BridgeData { level = 1, targetLevel = 1 }, new BridgeData() };
            v13.plots = new List<PlotData> { new PlotData { id = "market", unlocked = true }, new PlotData { id = "beaver_house", unlocked = true, level = 1 },
                                              new PlotData { id = "brickworks", unlocked = true } };
            v13.questsDone = new List<string> { "first_crossing" };
            File.WriteAllText(Path.Combine(folder, "v13_beaver_house.json"), SaveCodec.ToJson(v13));
        }

        string a = Path.Combine(folder, "v12_acorns_nuts.json"), b = Path.Combine(folder, "v13_beaver_house.json");
        Check(File.Exists(a) && File.Exists(b), "the saves of the scenarios exist");
        if (!File.Exists(a) || !File.Exists(b)) return;
        string text = File.ReadAllText(a);
        Check(text.Contains("\"version\": 12") && text.Contains("\"acorns\": 12.5"), "an old save with acorns");
        bool ok = SaveCodec.TryParse(text, out SaveData v12data, out string error);
        Check(ok && v12data.nuts == 42.5 && v12data.wood == 7, "acorns and nuts add up: " + error);
        ok = SaveCodec.TryParse(File.ReadAllText(b), out SaveData v13data, out error);
        Check(ok && v13data.plots.Any(p => p.id == "beaver_house" && p.level == 1) && v13data.bridges.Count == 2 && v13data.bridges[0].level == 1, "an older plot list: " + error);
        VillageState state = new VillageState(VillageDefaults.Plots(), VillageDefaults.Quests(), v13data);
        Check(state.Plot("squirrel_house").level == 1 && !state.Plots.Any(p => p.id == "beaver_house"), "the Beaver House becomes the Squirrel's House");
    }

    // The rules around the scenarios: what is ignored, what the project says, what the panel and the game do.
    static void Rules(string root)
    {
        string git = File.ReadAllText(Path.Combine(root, ".gitignore"));
        Check(git.Contains("Tools/ScenarioReports"), "the reports are not in the repository");
        string rules = File.ReadAllText(Path.Combine(root, "CLAUDE.md"));
        Check(rules.Contains("Tools/Scenarios") && rules.Contains("panelu Dev"), "CLAUDE.md has the rule about the scenarios");

        string scripts = Path.Combine(root, "Assets", "_Game", "Scripts");
        Func<string, string> read = name => File.ReadAllText(Path.Combine(scripts, name + ".cs"));
        foreach (string name in new[] { "ScenarioScript", "ScenarioRunner", "ScenarioHost", "ScenarioDriver" })
            Check(read(name).StartsWith("#if UNITY_EDITOR || DEVELOPMENT_BUILD"), name + " is for the editor and the development build only");
        string panel = read("DevInspector"), driver = read("ScenarioDriver"), save = read("SaveSystem");
        Check(panel.Contains("\"Run all\"") && panel.Contains("ScenarioDriver.Names()") && panel.Contains("ShortName(names[i])") && panel.Contains("\"Scenarios\"") && panel.Contains("scenarioList.SetActive(false)"),
              "the panel is folded, lists the scenarios, Run each and Run all");
        Check(ShortName("S05_regression_plots_and_lodge") == "S05 plots" && ShortName("S01_sources_window") == "S01 sources" && ShortName("S00_reset_check") == "S00 reset", "short names");
        Check(driver.Contains("DevDirectory = SaveFolder") && driver.Contains("SaveSystem.DevDirectory = null") && save.Contains("DevDirectory"), "a run has its own save folder and gives the player's back");
        Check(driver.Contains("Scenario: \" + name + \", step \""), "the status line shows the scenario and the step");
        // The leak: a save written after "reset save" or "install save" brought the old game back.
        int restart = driver.IndexOf("IEnumerator Restart(");
        Check(restart > 0 && !driver.Substring(restart).Contains("SaveNow"), "a restart never saves");
        Check(!driver.Contains("Restart(true)") && driver.Contains("SaveFile.DeleteAll(SaveFolder);\n                    yield return Restart(false)"), "every scenario starts on a new game");
        Check(read("ScenarioHost").Contains("AddUpToLimit") && read("ScenarioHost").Contains("no window was open"), "add resource keeps to the limit, close window may find nothing");
        Check(read("WorldTapInput").Contains("public static bool Blocked") && read("HudUI").Contains("DevView.Messages"), "taps and banners are reachable for the scenarios");
    }
}
