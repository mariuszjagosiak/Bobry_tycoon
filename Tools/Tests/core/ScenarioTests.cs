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
        Seventh(root);
        Eighth(root);
        Ninth(root);
        Tenth(root);
        Eleventh(root);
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
        Check(shown.StartsWith("Scenario: demo") && shown.Contains("OK   tap tree") && shown.Contains("FAIL expect level == 4") && shown.Contains("9 OK, 8 FAIL\nLog errors: 0\nViolations: 0") && shown.TrimEnd().EndsWith("Violations: 0"), "the report: " + shown);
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
        Check(WindowGaps.All.Length == 13, "every window has its place");
        string orders = read2("ProgressUI"), market = read2("MarketUI"), storage = read2("StorageUI"), village = read2("VillageUI"), trips = read2("TripWindows");
        Check(orders.Contains("WindowGaps.Orders.ButtonY") && market.Contains("WindowGaps.Market.ButtonY") && storage.Contains("WindowGaps.Storage.ButtonY")
              && storage.Contains("WindowGaps.Discard.ButtonY") && village.Contains("WindowGaps.Forester") && village.Contains("WindowGaps.Plot.ButtonY") && village.Contains("WindowGaps.Quests.ButtonY") && village.Contains("WindowGaps.Construction.ButtonY")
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
        Check(letters >= 0.135f, "three lines: the letters are 13.5 percent of the height of the sign at least: " + letters);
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
        string s09 = scenario("S09_looks");
        Check(s09.Contains("expect trips list overlaps == 0") && s09.Contains("expect window title gap == yes") && s09.Contains("sign_willow_dam") && s09.Contains("expect map texts hidden == 0"), "S09 checks the trip list, the titles, the signs and the map texts");
        Check(scenario("S06_regression_market_storage_orders").Contains("expect market slider == yes") && scenario("S03_level_and_dev_ui").Contains("expect grid fog line overlaps == 0")
              && scenario("S02_expedition_and_save").Contains("expect trips list overlaps == 0"), "the regression scenarios check the slider, the grid lines and the trip list");
        var looks = ScenarioParser.Parse("expect market slider == yes\nexpect window title gap == yes\nexpect trips list overlaps == 0\nexpect map texts hidden == 0\nexpect grid fog line overlaps == 0");
        Check(looks.All(s => s.Kind != StepKind.Unknown), "the new questions are understood");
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
        Check(WindowGaps.QuestFirstRow + WindowGaps.QuestTitleHeight <= WindowGaps.QuestTitleY - WindowGaps.QuestHeadHeight * 0.5f && WindowGaps.QuestRowPitch >= WindowGaps.QuestTitleHeight + WindowGaps.QuestDetailHeight + 4f, "the rows fit under the title");
        string village = read("VillageUI");
        Check(village.Contains("QuestLock") && village.Contains("QuestRowBack") && village.Contains("QuestLockedInk") && !village.Contains("alpha = status == QuestStatus.Locked"), "locked quests: a padlock and a ground, no faded letters");

        // The window of a plot: seven rows end over the status line, the status over the buttons.
        float lastRow = WindowGaps.PlotRowFirst - (WindowGaps.PlotRows - 1f) * WindowGaps.PlotRowPitch - WindowGaps.PlotRowHeight * 0.5f;
        Check(lastRow >= WindowGaps.PlotStatusY + WindowGaps.PlotStatusHeight * 0.5f, "the plot window: the last of seven rows ends over the status " + lastRow);
        Check(WindowGaps.PlotRowHeight <= WindowGaps.PlotRowPitch, "the rows do not overlap");
        Check(village.Contains("WindowGaps.PlotRowFirst") && village.Contains("(int)WindowGaps.PlotRows"), "the plot window uses the tested rows");

        // The market: the slider and the handle at least 64 high.
        Check(WindowGaps.MarketRowHeight >= 72f, "the slider row is 72 high at least");
        Check(WindowGaps.MarketSliderWidth >= 0.7f * (WindowGaps.Market.Width - 2f * WindowGaps.Market.SideInset), "the track is 70 percent of the paper at least: " + WindowGaps.MarketSliderWidth);
        string market = read("MarketUI");
        Check(market.Contains("Mathf.Max(WindowGaps.MarketHandle, size.y)") && WindowGaps.MarketHandle >= 72f && market.Contains("Part(\"Face\", handle, new Vector2(grip, grip)") && market.Contains("new Vector2(WindowGaps.MarketSliderWidth, WindowGaps.MarketRowHeight)"), "the slider and the handle are 72 at least");
        float sliderLeft = WindowGaps.MarketSliderX - WindowGaps.MarketSliderWidth * 0.5f, sliderRight = WindowGaps.MarketSliderX + WindowGaps.MarketSliderWidth * 0.5f;
        float paperEdge = WindowGaps.Market.Width * 0.5f - WindowGaps.Market.SideInset;
        Check(WindowGaps.MarketMinusX + WindowGaps.MarketRowHeight * 0.5f <= sliderLeft && sliderRight <= WindowGaps.MarketPlusX - WindowGaps.MarketRowHeight * 0.5f
              && WindowGaps.MarketPlusX + WindowGaps.MarketRowHeight * 0.5f <= WindowGaps.MarketMaxX - WindowGaps.MarketMaxWidth * 0.5f
              && WindowGaps.MarketMaxX + WindowGaps.MarketMaxWidth * 0.5f <= paperEdge && WindowGaps.MarketMinusX - WindowGaps.MarketRowHeight * 0.5f >= -paperEdge, "the minus, the slider, the plus and Max stand in one row inside the paper");
        Check(WindowGaps.MarketPreviewY - WindowGaps.MarketPreviewHeight * 0.5f >= WindowGaps.MarketRowY + WindowGaps.MarketRowHeight * 0.5f, "the preview stands over the slider row");

        // The titles keep 3 percent of the height of the window from the top bar.
        foreach (WindowSpec w in WindowGaps.All)
            if (w.TitleHeight > 0f) Check(w.TitleGap >= WindowGaps.Share, w.Name + " (" + w.Height + "): the title is " + w.TitleGap + " from the top bar");
        Check(WindowGaps.Quests.TitleGap >= WindowGaps.Share && WindowGaps.Source.TitleGap >= WindowGaps.Share && WindowGaps.Plot.TitleGap >= WindowGaps.Share && WindowGaps.Orders.TitleGap >= WindowGaps.Share, "quests, source, plot and orders: the title is away from the top bar");
        string village2 = read("VillageUI"), progress = read("ProgressUI");
        Check(village2.Contains("WindowGaps.QuestTitleY") && village2.Contains("WindowGaps.PlotTitleY") && progress.Contains("new Vector2(0f, 345f)") && WindowGaps.OrdersTitleY == 345f, "the windows use the tested places of the titles");

        // The quests: the requirements stand in one line, apart by commas, 22 points.
        Check(Texts.Get("quests.separator") == ", " && read("VillageUI").Contains("string.Join(Texts.Get(\"quests.separator\")"), "the requirements are listed with commas");
        Check(read("VillageUI").Contains("QuestText\" + i, 22,") && read("VillageUI").Contains("detail.enableAutoSizing = false"), "the requirements are 22 points, not shrunk");
        Check(Texts.Get("building.beaver_home") == "Beaver Home" && read("SmoothVillage").Contains("BeaverHomeName"), "the first house has its name");

        // The signs: a long name takes two lines; the letters are 18 percent of the height of the sign at least (two lines).
        Check(SignText.Wrap("Forester's Nursery") == "Forester's\nNursery" && SignText.Wrap("Hedgehog House") == "Hedgehog\nHouse" && SignText.Wrap("Clay Pit") == "Clay Pit", "names are split between words");
        float fieldH = Readability.SignFieldHeight * 475f / 1100f, fieldW = Readability.SignFieldWidth * 1220f / 1100f; // sign height 1
                var Em = new Dictionary<string, float> { { "Forester's", 4.32f }, { "Nursery", 3.46f }, { "Lodge", 2.52f }, { "Squirrel's", 4.16f }, { "House", 2.64f }, { "Hedgehog", 4.23f }, { "Willow Dam", 5.14f },
            { "Beaver", 3.00f }, { "Burrow", 3.19f }, { "Mouse", 2.90f }, { "Hare House", 4.87f }, { "Clay Pit", 3.29f }, { "Flint", 1.94f }, { "Field", 2.07f }, { "Great", 2.39f }, { "Hare", 2.04f } };
        var signNames = new List<string>();
        foreach (PlotDef plot in VillageDefaults.Plots()) signNames.Add(Texts.Get("building." + plot.id));
        foreach (string id in new[] { "foresters_lodge", "clay_pit", "flint_field" }) signNames.Add(Texts.Get("source." + id));
        foreach (string name in signNames)
        {
            string[] lines = SignText.Wrap(name).Split('\n');
            int longest = 0;
            float em = 0f; // the widest line, in font sizes (measured in LilitaOne-Regular.ttf)
            foreach (string line in lines) { longest = Math.Max(longest, line.Length); em = Math.Max(em, Em[line]); }
            Check(lines.Length <= 2, name + ": at most two lines");
            float size = Readability.SignFontSize(fieldW, fieldH, em, 0f, lines.Length);
            Check(size >= (em > 5f ? 0.16f : 0.18f), name + ": the letters are 18 percent of the height of the sign (16 for a line wider than 5 font sizes): " + size);
            Check(size * lines.Length * Readability.SignLine <= fieldH + 0.0001f, name + ": the lines fit the writing field");
            Check(em * size <= fieldW + 0.0001f, name + ": the line is not wider than the writing field");
            Check(em * size <= (1230f - 2f * 125f) / 1100f - 0.04f, name + ": the letters stay between the nails, 0.02 of the height from each");
        }
        Check(Readability.SignLine >= 0.9f, "the lines of a sign are 0.9 apart at least");
        // A place that is not open: the name only (two lines at most), a padlock, grey. No third line of words.
        string vv = read("VillageVisuals");
        Check(!vv.Contains("village.lockedSign") && !vv.Contains("common.comingSoon") && vv.Contains("spot.padlock.enabled = !plot.Building && (def.comingSoon || !plot.unlocked)"), "locked signs: no third line of words");
        foreach (PlotDef plot in VillageDefaults.Plots())
            Check(SignText.Wrap(Texts.Get("building." + plot.id)).Split('\n').Length <= 2, plot.id + ": the locked sign has two lines at most");
        // The second line of a source sign does not repeat the first.
        foreach (string id in new[] { "foresters_lodge", "clay_pit", "flint_field" })
        {
            string text = SignText.WithAbout(SignText.Wrap(Texts.Get("source." + id)), Texts.Get("source." + id + ".about"));
            string[] parts = text.Split('\n');
            if (parts.Length > 1) Check(parts[0].IndexOf(parts[parts.Length - 1], StringComparison.OrdinalIgnoreCase) < 0, id + ": the last line repeats the name: " + text);
            else Check(true, id + ": the name only");
        }
        Check(SignText.WithAbout("Clay Pit", "Clay") == "Clay Pit" && SignText.WithAbout("Forest", "Wood") == "Forest\nWood", "a word of the name is not said again");

        // The grid: a thick line at the very edge of the text is cut as well; the cutting and the counting use one rule.
        var fogBox = new ScreenBox(10f, 0f, 2f, 4f);
        foreach (float at in new[] { 9.97f, 10f, 11f, 12f, 12.03f, 13f })
            foreach (float thick in new[] { 0.03f, 0.08f })
            {
                bool touches = DevGridMath.LineBox(at, -5f, 9f, thick, true).Overlaps(fogBox);
                foreach (float[] piece in DevGridMath.Pieces(at, -5f, 9f, thick, true, fogBox))
                    Check(!DevGridMath.LineBox(at, piece[0], piece[1], thick, true).Overlaps(fogBox), "a piece of the line " + at + " (" + thick + " thick) crosses the text");
                Check(touches == (DevGridMath.Pieces(at, -5f, 9f, thick, true, fogBox).Count != 1 || DevGridMath.Pieces(at, -5f, 9f, thick, true, fogBox)[0][1] != 9f || DevGridMath.Pieces(at, -5f, 9f, thick, true, fogBox)[0][0] != -5f), "the line " + at + " is cut when it touches");
            }
        Check(DevGridMath.Pieces(12.03f, -5f, 9f, 0.08f, true, fogBox).Count == 2, "a thick line at the edge of the text is cut in two");
        Check(DevGridMath.Pieces(12.05f, -5f, 9f, 0.08f, true, fogBox).Count == 1, "a line that does not touch stays whole");
        Check(DevGridMath.Pieces(6f, 0f, 20f, 0.03f, false, fogBox).Count == 1 && DevGridMath.Pieces(4.05f, 0f, 20f, 0.03f, false, fogBox).Count == 1, "horizontal lines beside the text stay");
        Check(DevGridMath.Pieces(2f, 0f, 20f, 0.03f, false, fogBox).Count == 2 && DevGridMath.Pieces(3.99f, 0f, 20f, 0.08f, false, fogBox).Count == 2, "horizontal lines are cut too");
        string dg = read("DevGrid");
        Check(dg.Contains("DevGridMath.Pieces(") && dg.Contains("DevGridMath.LineBox(") && !dg.Contains("side0 - Thin"), "the grid cuts and counts with the same functions");

        // Closing the windows: every kind has a button that the scenario presses.
        string ok = Texts.Get("common.ok");
        Check(WindowClose.Pick(new[] { "CloseButton" }, new[] { "Close" }, ok) == 0, "close: a window with Close");
        Check(WindowClose.Pick(new[] { "PrimaryButton" }, new[] { ok }, ok) == 0, "close: a message (Storage full) with OK");
        Check(WindowClose.Pick(new[] { "PrimaryButton", "SecondaryButton" }, new[] { "Send", "Cancel" }, ok) == 1, "close: the window of a trip with Cancel");
        Check(WindowClose.Pick(new[] { "YesButton", "CancelButton" }, new[] { "Yes, trade", "Cancel" }, ok) == 1, "close: a confirmation with Cancel");
        Check(WindowClose.Pick(new[] { "PrimaryButton" }, new[] { "Send" }, ok) == -1, "close: a Send button is never pressed");
        Check(WindowClose.Pick(new[] { "PrimaryButton", "CloseButton" }, new[] { ok, "Close" }, ok) == 1, "close: Close first");
        Check(WindowClose.Pick(new string[0], new string[0], ok) == -1, "close: nothing open");
        Check(read("ScenarioHost").Contains("WindowClose.Pick("), "the scenario closes windows with the tested rule");

        // The texts of the map near a window: the soft edges and the bar count; a sign is hidden only when most of it is covered.
        var storageBox = new ScreenBox((1920f - WindowGaps.Storage.Width) * 0.5f, (1080f - WindowGaps.Storage.Height) * 0.5f, WindowGaps.Storage.Width, WindowGaps.Storage.Height);
        var storageWithEdge = new List<ScreenBox> { TextCover.WithEdge(storageBox, storageBox.Height * WindowGaps.Share) };
        var lodgeName = new ScreenBox(880f, storageBox.YMax + 10f, 160f, 30f); // the name of the Great Lodge, just over the top bar
        Check(!TextCover.Hidden(lodgeName, new List<ScreenBox> { storageBox }) && TextCover.Hidden(lodgeName, storageWithEdge), "Storage: a name over the top bar is hidden with the edge, not without it");
        Check(TextCover.Hidden(new ScreenBox(880f, storageBox.YMax - 10f, 160f, 30f), storageWithEdge), "Storage: a name on the bar is hidden");
        Check(!TextCover.Hidden(new ScreenBox(20f, 500f, 160f, 30f), storageWithEdge), "Storage: a name far from the window stays");
        var sign = new ScreenBox(500f, 500f, 100f, 40f);
        Check(TextCover.Hidden(sign, new List<ScreenBox> { new ScreenBox(400f, 400f, 150f, 300f) }, TextCover.SignShare), "a sign covered by half is hidden: a window never cuts the letters");
        Check(TextCover.Hidden(sign, new List<ScreenBox> { new ScreenBox(400f, 400f, 170f, 300f) }, TextCover.SignShare), "a sign covered by 70 percent is hidden");
        Check(!TextCover.Hidden(sign, new List<ScreenBox> { new ScreenBox(601f, 400f, 300f, 300f) }, TextCover.SignShare) && TextCover.Hidden(sign, new List<ScreenBox> { new ScreenBox(560f, 400f, 300f, 300f) }, TextCover.SignShare), "a sign beside the window stays, one that the window touches is hidden");
        Check(Math.Abs(TextCover.Covered(sign, new ScreenBox(500f, 500f, 50f, 40f)) - 0.5f) < 0.001f && TextCover.Covered(sign, new ScreenBox(0f, 0f, 10f, 10f)) == 0f, "the covered part is measured");
        Check(read("WorldText").Contains("MarkSign") && read("VillageVisuals").Contains("WorldText.MarkSign(label, sign)") && read("BridgeVisuals").Contains("WorldText.MarkSign(signLabel, sign)"), "the writing of the signs is marked");

        // The market: a hint over the slider, never an empty place; the handle is a picture of 72.
        Check(MarketLogic.PreviewLine("", false, false) == Texts.Get("market.chooseGive") && MarketLogic.PreviewLine(" ", true, false) == Texts.Get("market.chooseGet")
              && MarketLogic.PreviewLine("", true, true) == Texts.Get("market.setAmount") && MarketLogic.PreviewLine("5 Wood", true, true) == "5 Wood", "the preview line is never empty");

        // The orders: two lines (the animals, the trade), none of them too long, no lonely word.
        Check(Texts.Get("orders.line").StartsWith("{0}\n") && read("ProgressUI").Contains("c.body.textWrappingMode = TextWrappingModes.NoWrap"), "an order is two lines, without wrapping");
        float orderBox = OrderLayout.CardWidth(3) - 70f;
        foreach (string[] example in new[] { new[] { "Mouse + Squirrel", "120 Wood", "20 Nuts" }, new[] { "Hedgehog + Hare", "100 Clay, 40 Wood", "20 Nuts" }, new[] { "Squirrel + Mouse", "250 Wood", "25 Nuts" } })
        {
            string[] lines = string.Format(Texts.Get("orders.line"), example[0], example[1], example[2]).Split('\n');
            Check(lines.Length == 2, "an order has two lines: " + example[0]);
            foreach (string line in lines) Check(line.Length * 0.5f * 20f <= orderBox + 0.01f, "the order line fits at 20 points (the smallest): " + line);
        }
        Check(read("VillageVisuals").Contains("SignText.Wrap("), "the signs split long names");

        // The map texts under a window are hidden, the others stay.
        var windowBoxes = new List<ScreenBox> { new ScreenBox(400f, 100f, 1000f, 800f) };
        Check(TextCover.Hidden(new ScreenBox(500f, 500f, 100f, 40f), windowBoxes), "a text over the window is hidden");
        Check(TextCover.Hidden(new ScreenBox(1300f, 800f, 200f, 40f), windowBoxes), "a text on the edge of the window is hidden");
        Check(!TextCover.Hidden(new ScreenBox(100f, 500f, 200f, 40f), windowBoxes), "a text beside the window stays");
        Check(!TextCover.Hidden(new ScreenBox(500f, 950f, 100f, 40f), windowBoxes), "a text over the top of the window stays");
        Check(!TextCover.Hidden(new ScreenBox(500f, 500f, 100f, 40f), null) && !TextCover.Hidden(new ScreenBox(500f, 500f, 100f, 40f), new List<ScreenBox>()), "no window: no text is hidden");

        // The list of trips does not cover the doors and the names.
        var safe = new ScreenBox(0f, 0f, 1920f, 1080f);
        var door = new ScreenBox(800f, 400f, 300f, 300f);
        var listAbove = new ScreenBox(850f, 600f, 250f, 80f);
        ScreenBox placed = ListPlacement.Place(listAbove, new ScreenBox(1300f, 600f, 250f, 80f), safe, new ScreenBox(16f, 910f, 320f, 154f), new List<ScreenBox> { door });
        Check(!placed.Overlaps(door) && placed.Inside(safe), "the list of trips does not cover a door");
        Check(ListPlacement.Place(new ScreenBox(100f, 100f, 250f, 80f), new ScreenBox(500f, 100f, 250f, 80f), safe, new ScreenBox(16f, 910f, 320f, 154f), new List<ScreenBox> { door }).X == 100f, "the list stays where it is if it covers nothing");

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
        Check(three >= oldThree, "three lines: the letters are not smaller than before (the lines are 0.9 apart now): " + three + " against " + oldThree);
        float two = Readability.SignFontSize(fieldWide, fieldHigh, 0.05f, 0f, 2), one = Readability.SignFontSize(fieldWide, fieldHigh, 0.05f, 0f, 1);
        Check(two >= three && two <= three * Readability.SignFewLines + 0.0001f && one >= two - 0.0001f && one <= three * Readability.SignFewLines + 0.0001f, "fewer lines: bigger, up to a quarter more");
        Check(two * 2f * Readability.SignLine <= fieldHigh && three * 3f * Readability.SignLine <= fieldHigh, "the lines fit the writing field");
        Check(read("VillageVisuals").Contains("Split('\\n').Length"), "the signs count their lines");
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
        Check(read("WorldText").Contains("HideBehind") && read("HudUI").Contains("WorldText.HideBehind(") && !read("HudUI").Contains("HideAll"), "only the texts under a window are hidden");
        Check(visuals.Contains("FogTextArea") && read("DevGrid").Contains("FogTextArea") && read("DevGrid").Contains("DevFogOverlaps") && read("DevGrid").Contains("DevFogLineOverlaps") && visuals.Contains("FogOutlineWidth"), "the grid leaves the text of the fog free");
        Check(read("DevInspector").Contains("ShortStatus") && read("DevInspector").Contains("TextOverflowModes.Ellipsis") && read("DevInspector").Contains("scenarioStatus.textWrappingMode = TextWrappingModes.NoWrap"), "the line of the scenario is one line");
        string s03 = File.ReadAllText(Path.Combine(Folder(root), "S03_level_and_dev_ui.txt"));
        Check(s03.IndexOf("expect grid fog overlaps == 0", StringComparison.Ordinal) > 0, "S03 checks that the grid does not cover the fog text");
    }

    // The touches after the seventh run: the end plaque, the line of the grid, the windows, the signs, the sorting.
    static void Seventh(string root)
    {
        string scripts = Path.Combine(root, "Assets", "_Game", "Scripts");
        Func<string, string> read = name => File.ReadAllText(Path.Combine(scripts, name + ".cs"));

        // The plaque at the end of a run.
        Check(ScenarioFinish.Title(450, 3) == "Scenarios finished: 450 OK, 3 FAIL" && ScenarioFinish.Title(12, 0) == "Scenarios finished: 12 OK, 0 FAIL", "the plaque says how many are OK and FAIL");
        float[] green = ScenarioFinish.Color(0), red = ScenarioFinish.Color(1);
        Check(green[1] > green[0] && green[1] > green[2] && red[0] > red[1] && red[0] > red[2] && ScenarioFinish.Color(5)[0] == red[0], "the plaque is green without a FAIL, red with one");
        Check(ScenarioFinish.ReportLine("C:/x/_ALL") == "Report: C:/x/_ALL" && ScenarioFinish.FinishedLine(new DateTime(2026, 12, 15, 13, 5, 9)) == "FINISHED at 13:05:09", "the report line and the finish line");
        Check(!ScenarioFinish.Stalled(10.0, 14.9) && ScenarioFinish.Stalled(10.0, 15.1), "a run that does not move for 5 seconds is a stalled run");
        string driver = read("ScenarioDriver"), inspector = read("DevInspector");
        Check(driver.Contains("Application.runInBackground = true") && driver.Contains("Application.runInBackground = inBackground") && driver.Contains("ScenarioFinish.FinishedLine("), "the run goes on in the background, and the finish is written to the report");
        Check(inspector.Contains("ScenarioFinish.Color(") && inspector.Contains("DoneOk") && inspector.Contains("DismissDone") && !inspector.Contains("Destroy(plaque, "), "the plaque stays until OK is pressed");
        Check(driver.Contains("DevButtonsHidden = true") && driver.Contains("DevButtonsHidden = false") && inspector.Contains("DevView.DevButtonsHidden"), "the pictures of the whole map have no dev buttons");

        // The grid: a line that only touches the edge of the text does not cross it, one that enters by a pixel does.
        var text = new ScreenBox(10f, 0f, 2f, 4f);
        float pixel = 1f / 48f;
        Check(!DevGridMath.Crosses(DevGridMath.LineBox(12.015f, -5f, 9f, 0.03f, true), text), "a thin line that touches the right edge does not cross");
        Check(!DevGridMath.Crosses(DevGridMath.LineBox(9.985f, -5f, 9f, 0.03f, true), text), "a thin line that touches the left edge does not cross");
        Check(DevGridMath.Crosses(DevGridMath.LineBox(12.015f - pixel, -5f, 9f, 0.03f, true), text), "a line that enters by one pixel crosses");
        Check(DevGridMath.Crosses(DevGridMath.LineBox(9.985f + pixel, -5f, 9f, 0.03f, true), text), "a line that enters by one pixel from the left crosses");
        Check(!DevGridMath.Crosses(DevGridMath.LineBox(4.04f, 0f, 20f, 0.08f, false), text) && DevGridMath.Crosses(DevGridMath.LineBox(4.04f - pixel, 0f, 20f, 0.08f, false), text), "a horizontal line: touching is not crossing, a pixel is");
        Check(!DevGridMath.Crosses(DevGridMath.LineBox(11f, -5f, 0f, 0.03f, true), text) && !DevGridMath.Crosses(DevGridMath.LineBox(11f, 4f, 9f, 0.03f, true), text), "a line that ends at the edge does not cross");
        Check(DevGridMath.Pieces(12.015f, -5f, 9f, 0.03f, true, text).Count == 1 && DevGridMath.Pieces(12.015f - pixel, -5f, 9f, 0.03f, true, text).Count == 2, "a line that touches is not cut, one that enters by a pixel is");
        foreach (float awkward in new[] { -5.123457f, -4.999999f, -0.3f })
            foreach (float[] piece in DevGridMath.Pieces(11f, awkward, 9.3f, 0.03f, true, text))
                Check(!DevGridMath.Crosses(DevGridMath.LineBox(11f, piece[0], piece[1], 0.03f, true), text), "a piece of a cut line does not cross, whatever the rounding: " + awkward);
        Check(read("DevGrid").Contains("DevGridMath.Crosses(") && read("DevGridMath").Contains("Crosses(LineBox("), "the cutting and the counting use Crosses");

        // The windows hide the texts of the map under their whole outline; the bottom bar is hidden while a window is open.
        foreach (WindowSpec w in WindowGaps.All)
        {
            var frame = new ScreenBox((1920f - w.Width) * 0.5f, (1080f - w.Height) * 0.5f, w.Width, w.Height);
            var edged = new List<ScreenBox> { TextCover.WithEdge(frame, frame.Height * WindowGaps.Share) };
            foreach (var at in new[] { new[] { 0.5f, 0.5f }, new[] { 0.5f, 1.01f }, new[] { 0.5f, -0.01f }, new[] { 0f, 0.5f }, new[] { 1f, 0.5f }, new[] { 0.02f, 0.98f } })
            {
                var name = new ScreenBox(frame.X + frame.Width * at[0] - 80f, frame.Y + frame.Height * at[1] - 15f, 160f, 30f);
                if (name.Overlaps(edged[0])) Check(TextCover.Hidden(name, edged), w.Name + ": a name that touches the outline is hidden " + at[0] + "," + at[1]);
            }
        }
        foreach (WindowSpec w in WindowGaps.All) Check(!HudButtons.Visible(true), w.Name + ": no button of the bar while a window is open");
        Check(HudButtons.Visible(false) && HudButtons.Names.Length == 4, "the bar is seen when nothing is open");
        foreach (string name in HudButtons.Names)
            Check(new[] { "ProgressUI", "MarketUI", "StorageUI", "VillageUI" }.Any(f => read(f).Contains("\"" + name + "\"")), "the button exists: " + name);
        Check(read("HudUI").Contains("HudButtons.Visible(open)") && read("HudUI").Contains("watch.Scan("), "the bar hides, and a new window is scanned at once");
        // A sign keeps its writing when the frame itself covers less than half of it, even if the edge would cover more.
        var signText = new ScreenBox(850f, 250f, 45f, 40f);
        var rawFrame = new ScreenBox(420f, 180f, 448f, 240f);
        var edgeFrame = TextCover.WithEdge(rawFrame, rawFrame.Height * WindowGaps.Share);
        Check(TextCover.Covered(signText, rawFrame) < 0.5f && TextCover.Covered(signText, edgeFrame) > 0.5f, "(test set-up) the edge would cover more of the sign");
        Check(TextCover.Hidden(signText, new List<ScreenBox> { rawFrame }, TextCover.SignShare) && TextCover.Hidden(signText, new List<ScreenBox> { edgeFrame }), "a sign that the frame touches is hidden whole, not cut");
        Check(!TextCover.Hidden(new ScreenBox(rawFrame.XMax + 1f, 250f, 45f, 40f), new List<ScreenBox> { rawFrame }, TextCover.SignShare) && TextCover.Hidden(new ScreenBox(rawFrame.XMax + 1f, 250f, 45f, 40f), new List<ScreenBox> { edgeFrame }), "a sign beside the frame stays (the soft edge is only for the names)");
        Check(read("WorldText").Contains("e.share > 0f ? frames : windows") && read("HudUI").Contains("frameBoxes.Add(box)"), "the signs are measured against the frames");

        // The market: the preview stands in the panels, left and right of the wooden bar, over nothing.
        float half = WindowGaps.MarketPreviewWidth * 0.5f;
        float leftEnd = -WindowGaps.MarketPreviewX + half, rightStart = WindowGaps.MarketPreviewX - half;
        Check(leftEnd <= -WindowGaps.MarketDividerHalf && rightStart >= WindowGaps.MarketDividerHalf, "the two lines of the preview do not touch the wooden bar");
        float previewTop = WindowGaps.MarketPreviewY + WindowGaps.MarketPreviewHeight * 0.5f, previewBottom = WindowGaps.MarketPreviewY - WindowGaps.MarketPreviewHeight * 0.5f;
        Check(previewBottom >= WindowGaps.MarketRowY + WindowGaps.MarketRowHeight * 0.5f - 1f, "the preview stands over the slider row");
        Check(previewBottom >= WindowGaps.MarketDividerBottom - 100f && previewTop < WindowGaps.MarketDividerTop, "the preview stands in the lower part of the panels");
        Check(-WindowGaps.MarketPreviewX - half >= -(WindowGaps.Market.Width * 0.5f - WindowGaps.Market.SideInset) && WindowGaps.MarketPreviewX + half <= WindowGaps.Market.Width * 0.5f - WindowGaps.Market.SideInset, "the preview stays on the paper");
        Check(Texts.Get("market.chooseGive").Length * WorldLabel.Letter * 24f <= WindowGaps.MarketPreviewWidth && Texts.Get("market.chooseGive") == "Choose what you give", "the hint fits one line");
        string first = MarketLogic.PreviewParts("100 Wood → 20 Nuts\nWood 500/100", true, true, out string second);
        Check(first == "100 Wood → 20 Nuts" && second == "Wood 500/100", "the preview is split in the first line and what you have");
        first = MarketLogic.PreviewParts("", false, false, out second);
        Check(first == Texts.Get("market.chooseGive") && second == "" && MarketLogic.PreviewParts(null, true, false, out _) == Texts.Get("market.chooseGet"), "the hint is shown at once");
        Check(read("MarketUI").Contains("previewText2") && read("MarketUI").Contains("PreviewParts("), "the market shows two lines");

        // The signs: the padlock hangs above the writing, never over a letter; one size for all lines; every locked sign has one.
        const float signH = 1.3f, signW = 1.3f * 1230f / 1100f;
        ScreenBox field = SignLock.Field(signW, signH), lockBox = SignLock.Box(signW, signH);
        Check(lockBox.Y >= field.YMax && !lockBox.Overlaps(field), "the padlock is over the writing field, not in it");
        Check(lockBox.X >= -signW * 0.5f && lockBox.XMax <= signW * 0.5f, "the padlock is not wider than the sign");
        float nails = (1230f - 2f * 125f) / 1100f * signH * 0.5f;
        Check(lockBox.XMax <= nails + 0.0001f, "the padlock stays between the nails");
        foreach (string name in new[] { "building.squirrel_house", "building.burrow", "building.hedgehog_house", "building.willow_dam", "building.hare_house", "building.mouse_house", "source.foresters_lodge", "source.clay_pit", "source.flint_field" })
        {
            string v = Texts.Get(name);
            if (v == name) continue;
            string[] lines = SignText.Wrap(v).Split('\n');
            Check(lines.Length <= 2 && !v.Contains("<size"), name + ": two lines at most, one size");
        }
        foreach (PlotDef plot in VillageDefaults.Plots())
        {
            string[] lines = SignText.Wrap(Texts.Get("building." + plot.id)).Split('\n');
            float em = 0f;
            foreach (string line in lines) { float e; if (new Dictionary<string, float> { { "Forester's", 4.32f }, { "Nursery", 3.46f }, { "Lodge", 2.52f }, { "Squirrel's", 4.16f }, { "House", 2.64f }, { "Hedgehog", 4.23f }, { "Willow Dam", 5.14f }, { "Beaver", 3.00f }, { "Burrow", 3.19f }, { "Mouse", 2.90f }, { "Hare House", 4.87f }, { "Hare", 2.04f }, { "Great", 2.39f } }.TryGetValue(line, out e)) em = Math.Max(em, e); }
            float fieldH = Readability.SignFieldHeight * 475f / 1100f, fieldW = Readability.SignFieldWidth * 1220f / 1100f;
            float size = Readability.SignFontSize(fieldW, fieldH, em, 0f, lines.Length);
            Check(size > 0f && size * em <= fieldW + 0.0001f, plot.id + ": one size for every line of the sign: " + size);
        }
        string visuals = read("VillageVisuals");
        Check(visuals.Contains("SpriteRenderer Padlock(Transform sign) => null;") && !visuals.Contains("ShapeFactory.Create(\"Padlock\""), "no padlock on the signs of the map");
        Check(read("VillageVisuals").Contains("Fit(spot.label)") && read("VillageVisuals").Contains("label.fontSize = size") || visuals.Contains("label.fontSize = size"), "a sign has one font size");

        // The window "Locked": the last word of the text never stands alone.
        string locked = SignText.NoWidow(Texts.Get("village.locked", 1));
        Check(locked.Contains("<nobr>level 1 bridge</nobr>") && SignText.NoWidow("Locked") == "Locked" && SignText.NoWidow("Two words") == "Two words", "no lonely last word: " + locked);
        Check(SignText.NoWidow("Locked: needs a level 2 bridge").EndsWith("<nobr>level 2 bridge</nobr>"), "also for another number");
        Check(read("VillageUI").Contains("SignText.NoWidow(Texts.Get(\"village.locked\", 1))") && read("VillageUI").Contains("SignText.NoWidow(Texts.Get(\"village.locked\", def.bridgeLevel))"), "both windows use it");

        // No "coming soon" in the windows (Quests, Great Lodge, a plot); a neutral "Locked" and what opens it.
        string texts = read("Texts"), villageUi = read("VillageUI");
        Check(texts.IndexOf("coming soon", StringComparison.OrdinalIgnoreCase) < 0, "the texts of the game do not say coming soon");
        Check(!villageUi.Contains("comingSoon\")") && !villageUi.Contains("lockedSoon") && !villageUi.Contains("Soon\" + i"), "the windows do not ask for it");
        Check(Texts.Get("common.locked") == "Locked" && Texts.Get("quests.locked") == "Locked" && Texts.Get("lodge.lockedLevel", 3) == "Reach level 3" && Texts.Get("lodge.locked") == "Locked", "the neutral texts");
        Check(!villageUi.Contains("chamberLocks"), "a closed chamber has no padlock");

        // The sorting: a walker above the sign on the map is drawn behind it, one below it in front, whatever the sign.
        int rankSign = 4, rankBeaver = 7;
        foreach (float signFoot in new[] { -17f, -3.2f, 0f, 1.37f, 4.9f })
        {
            Check(DepthOrder.Of(signFoot + 0.05f, rankBeaver) < DepthOrder.Of(signFoot, rankSign), "a beaver just above the sign is behind it: " + signFoot);
            Check(DepthOrder.Of(signFoot - 0.05f, rankBeaver) > DepthOrder.Of(signFoot, rankSign), "a beaver just below the sign is in front of it: " + signFoot);
            Check(DepthOrder.Of(signFoot, rankBeaver) > DepthOrder.Of(signFoot, rankSign), "at the same height the beaver is in front: " + signFoot);
        }
        Check(read("BridgeVisuals").Contains("DepthSorted.Add(sign.gameObject)") && read("VillageVisuals").Contains("DepthSorted.Add(root.gameObject)"), "the signs are sorted by their feet");

        // The scenarios.
        string s09 = File.ReadAllText(Path.Combine(Folder(root), "S09_looks.txt"));
        int tree = s09.IndexOf("tap tree", StringComparison.Ordinal), send = s09.IndexOf("send beavers 2", StringComparison.Ordinal), firstClose = s09.IndexOf("close all windows", StringComparison.Ordinal);
        Check(tree >= 0 && tree < send && send < firstClose, "S09: the trip is sent in the open window, then the window is closed");
        foreach (string line in new[] { "expect map texts under window == 0", "expect hud under window == 0", "expect map padlocks == 0", "expect coming soon texts == 0", "expect market preview overlaps bar == 0" })
            Check(s09.Contains(line), "S09 asks: " + line);
        Check(ScenarioParser.Question("map texts under window".Split(' '), out _) == "map texts under window" && ScenarioParser.Question("hud under window".Split(' '), out _) == "hud under window"
              && ScenarioParser.Question("map padlocks".Split(' '), out _) != null && ScenarioParser.Question("coming soon texts".Split(' '), out _) != null
              && ScenarioParser.Question("market preview overlaps bar".Split(' '), out _) != null, "the new questions are known");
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
                            "S06_regression_market_storage_orders", "S07_regression_save_migration", "S08_quests", "S09_looks", "S10_lodge", "S11_color_space", "S12_lodge_stages", "S13_beaver_paths", "S14_doors", "S15_lodge_scale_speed", "S16_map_paths", "S17_beaver_facing", "S18_mountains_forest", "S19_forester_levels", "S20_discard_and_forest_way" };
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
            string old = SaveCodec.ToJson(v12).Replace("\"version\": 15", "\"version\": 12").Replace("\"nuts\": 30", "\"acorns\": 12.5, \"nuts\": 30");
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

    // The touches after the eighth run: why nothing was hidden, the bridge signs, the texts, the map pictures.
    static void Eighth(string root)
    {
        string scripts = Path.Combine(root, "Assets", "_Game", "Scripts");
        Func<string, string> read = name => File.ReadAllText(Path.Combine(scripts, name + ".cs"));

        // The cause: in the editor GetComponent returns an object that is not null for "??", so the bar threw in every frame and
        // the texts after it were never hidden. The bar must not use it, and it comes after the texts.
        string hud = read("HudUI");
        Check(!hud.Contains("GetComponent<CanvasGroup>() ??") && hud.Contains("TryGetComponent(out CanvasGroup"), "the bar uses TryGetComponent, not GetComponent with ??");
        foreach (string file in Directory.GetFiles(scripts, "*.cs"))
            Check(!System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(file), @"GetComponent[^;\n]*\?\?"), Path.GetFileName(file) + ": no GetComponent with ??");
        int hideAt = hud.IndexOf("WorldText.HideBehind(windowBoxes, frameBoxes", StringComparison.Ordinal), barAt = hud.IndexOf("ShowHudButtons(open);", StringComparison.Ordinal);
        Check(hideAt > 0 && barAt > hideAt && hud.Contains("void LateUpdate() => HideMapTexts()"), "the texts are hidden first, in LateUpdate, after the other scripts moved");
        Check(hud.Contains("FindObjectsByType<Button>())") && hud.Contains("TryGetComponent(out CanvasGroup g) ? g.alpha : 1f"), "the check of the bar looks for the buttons itself, an empty list does not pass");

        // The real path, frame by frame (WindowWatch decides when the windows are measured, TextCover what is hidden): a window opens,
        // and 1, 3 and 15 frames later every text that touches it is hidden and the others are shown; when it closes all come back.
        var window = new ScreenBox(400f, 100f, 1000f, 800f);
        var edged = TextCover.WithEdge(window, window.Height * WindowGaps.Share);
        var names = new[] { new ScreenBox(850f, 905f, 160f, 30f), new ScreenBox(500f, 500f, 100f, 40f), new ScreenBox(100f, 500f, 200f, 40f) };      // over the bar, inside, beside
        var signs = new[] { new ScreenBox(1380f, 600f, 100f, 40f), new ScreenBox(1500f, 600f, 100f, 40f), new ScreenBox(430f, 300f, 100f, 40f) };   // cut by the edge, beside, inside
        foreach (int openAt in new[] { 0, 7, 31, 130 })
            foreach (int after in new[] { 1, 3, 15 })
            {
                var watch = new WindowWatch();
                List<ScreenBox> frames = null, edgedBoxes = null;
                bool[] hiddenNames = new bool[names.Length], hiddenSigns = new bool[signs.Length];
                for (int frame = 0; frame < openAt + after; frame++)
                {
                    bool open = frame >= openAt;
                    if (watch.Scan(open, frame / 60f)) { frames = new List<ScreenBox> { window }; edgedBoxes = new List<ScreenBox> { edged }; }
                    if (!open) { frames = null; edgedBoxes = null; }
                    for (int i = 0; i < names.Length; i++) hiddenNames[i] = TextCover.Hidden(names[i], edgedBoxes);
                    for (int i = 0; i < signs.Length; i++) hiddenSigns[i] = TextCover.Hidden(signs[i], frames, TextCover.SignShare);
                }
                string when = " (opened at frame " + openAt + ", " + after + " frames later)";
                Check(hiddenNames[0] && hiddenNames[1] && !hiddenNames[2], "the names over the window are hidden, the one beside it is not" + when);
                Check(hiddenSigns[0] && !hiddenSigns[1] && hiddenSigns[2], "a sign that the window touches is hidden whole, one beside it stays" + when);
            }
        var closing = new WindowWatch();
        Check(closing.Scan(true, 0f) && !closing.Scan(false, 0.1f) && closing.Scan(true, 0.2f), "a window that is closed and opened again is measured at once");
        int scans = 0;
        var steady = new WindowWatch();
        for (int frame = 0; frame < 75; frame++) if (steady.Scan(true, frame / 60f) && frame >= WindowWatch.QuickFrames) scans++;
        Check(scans >= 2 && scans <= 6, "after the first frames the window is measured about every 0.2 seconds: " + scans);

        // A sign is never cut by a mask: the texts have none, the windows are over them (an overlay canvas over a canvas of the world).
        foreach (string file in new[] { "WorldText", "BridgeVisuals", "VillageVisuals" })
            Check(!read(file).Contains("Mask"), file + ": no mask on the writing of the signs");
        Check(read("UiKit").Contains("RenderMode.ScreenSpaceOverlay") && read("WorldText").Contains("canvas.renderMode = RenderMode.WorldSpace"), "windows are overlay canvases, the texts of the map are world canvases: the window is always over them");

        // The market hint is about a bridge, not a dam; no text calls a bridge a dam.
        Check(Texts.Get("market.none") == "No trades yet. Build a bridge to get new resources.", "the market hint names the bridge");
        var all = (System.Collections.IDictionary)typeof(Texts).GetField("English", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        foreach (System.Collections.DictionaryEntry entry in all)
        {
            string text = ((string)entry.Value).Replace("Great Willow Dam", "").Replace("Willow Dam", "");
            Check(!System.Text.RegularExpressions.Regex.IsMatch(text, @"\b[Dd]ams?\b"), "no text names a bridge a dam: " + entry.Key);
        }

        // The bridge signs: two lines, the letters at least 15 percent of the height of the sign, the cost with a picture of wood.
        float fieldW = 1230f / 1100f * Readability.SignFieldWidth * 1220f / 1230f, fieldH = Readability.SignFieldHeight * 475f / 1100f; // sign height 1
        Func<string, float> em = line => line.Sum(c => c == ' ' || c == ':' || c == '.' ? 0.25f : 0.55f);
        var states = new List<BridgeSignText.Writing>();
        string[] stateNames = { "not built (level 0, the first cost)", "not built, an upgrade", "an upgrade with a big cost", "the highest level" };
        states.Add(BridgeSignText.Of("Bridge 1", 0, 50.0));
        states.Add(BridgeSignText.Of("Bridge 2", 3, 500.0));
        states.Add(BridgeSignText.Of("Bridge 2", 4, 1200.0));
        states.Add(BridgeSignText.Of("Bridge 2", 5, -1.0));
        for (int i = 0; i < states.Count; i++)
        {
            string[] lines = states[i].Text.Split('\n');
            Check(lines.Length == 2, stateNames[i] + ": two lines");
            Check(lines[0].StartsWith("Bridge ") && lines[1].StartsWith("Lv "), stateNames[i] + ": the name, then the level");
            Check(!states[i].Text.Contains("wood") && !states[i].Text.Contains("Level"), stateNames[i] + ": no long words");
            float widest = Math.Max(em(lines[0]), em(lines[1]) + (states[i].CostIcon ? BridgeSignText.IconEm : 0f));
            float size = Readability.SignFontSize(fieldW, fieldH, widest, 0f, 2);
            Check(size >= 0.15f, stateNames[i] + ": the letters are 15 percent of the sign: " + size);
            Check(size * 2f * Readability.SignLine <= fieldH + 0.0001f && widest * size <= fieldW + 0.0001f, stateNames[i] + ": the two lines fit the writing field");
        }
        Check(states[0].CostIcon && states[1].CostIcon && !states[3].CostIcon && states[3].Text.EndsWith("Max"), "the picture of wood follows a cost, not the word Max");
        Check(states[0].Text == "Bridge 1\nLv 0: 50" && states[2].Text == "Bridge 2\nLv 4: 1.2K", "the text of the states");
        Check(read("BridgeVisuals").Contains("BridgeSignText.Of(") && read("BridgeVisuals").Contains("ResourceIcons.Get(ResourceType.Wood)"), "the sign shows the writing and the wood");

        // The pictures of the whole map: no interface of the game and no dev buttons, both back afterwards.
        string driver = read("ScenarioDriver");
        Check(driver.Contains("DevView.UiHidden = true") && driver.Contains("DevView.UiHidden = uiWas") && driver.Contains("DevView.DevButtonsHidden = true"), "a picture of the map hides the interface and the dev buttons, and gives them back");

        // The scenarios ask after every window.
        foreach (string name in new[] { "S05_regression_plots_and_lodge", "S06_regression_market_storage_orders", "S08_quests", "S09_looks" })
        {
            string text = File.ReadAllText(Path.Combine(Folder(root), name + ".txt"));
            Check(text.Contains("expect map texts under window == 0") && text.Contains("expect hud under window == 0"), name + " checks the map texts and the bar near the windows");
        }
        string s09 = File.ReadAllText(Path.Combine(Folder(root), "S09_looks.txt"));
        int advance = s09.IndexOf("advance time 1h\r\nexpect trips running == 0", StringComparison.Ordinal);
        if (advance < 0) advance = s09.IndexOf("advance time 1h\nexpect trips running == 0", StringComparison.Ordinal);
        int build = s09.IndexOf("build bridge 1 2", StringComparison.Ordinal);
        Check(advance > 0 && build > advance, "S09: the trip of the beginning ends before the bridge is built");
    }

    // The ninth run: the directive, the signs with the boards, the paper, the small Orders window, the padlock, the slots, the pictures and the icons.
    static void Ninth(string root)
    {
        string scripts = Path.Combine(root, "Assets", "_Game", "Scripts");
        Func<string, string> read = name => File.ReadAllText(Path.Combine(scripts, name + ".cs"));

        // 1. No deprecated directive in any script of the game (the name is cut in two here, so that this file does not match itself).
        string old = "DEVELOPMENT" + "_BUILD";
        foreach (string file in Directory.GetFiles(Path.Combine(root, "Assets"), "*.cs", SearchOption.AllDirectories))
            Check(!File.ReadAllText(file).Contains(old), Path.GetFileName(file) + ": no deprecated directive");
        Check(read("TimeSync").Contains("UNITY_EDITOR || UNITY_ENABLE_CHECKS") && read("TrustedClock").Contains("UNITY_ENABLE_CHECKS") && read("SaveCodec").Contains("UNITY_ENABLE_CHECKS"),
              "the dev tools use the checks directive (the editor and the development build)");

        // 2. A sign hides, with its board, only when a window covers some of the board; the others keep their writing.
        var picture = new ScreenBox(1000f, 100f, 300f, 400f);
        ScreenBox board = SignLock.Board(picture);
        Check(Math.Abs(board.Height - picture.Height * SignLock.BoardHeight) < 0.01f && board.Y > picture.Y && board.YMax < picture.YMax, "the board is a part of the picture, without the post");
        var window = new List<ScreenBox> { new ScreenBox(0f, 0f, 1100f, 1000f) };            // covers the left part of the board
        var away = new List<ScreenBox> { new ScreenBox(0f, 0f, 900f, 1000f) };              // beside the board
        var postOnly = new List<ScreenBox> { new ScreenBox(0f, 0f, 1500f, picture.Y + picture.Height * 0.2f) }; // covers the post, not the board
        Check(TextCover.Hidden(board, window, TextCover.SignShare), "a sign that a window covers a little is hidden whole");
        Check(!TextCover.Hidden(board, away, TextCover.SignShare), "a sign beside the window keeps its writing");
        Check(!TextCover.Hidden(board, postOnly, TextCover.SignShare), "a window over the post only does not hide the sign");
        string world = read("WorldText");
        Check(world.Contains("forceRenderingOff") && world.Contains("Apply(e, hide)") && world.Contains("BoardBox(e, view)") && world.Contains("public static void MarkSign(TMP_Text text, Transform sign)"),
              "the writing and the board hide together, by the board");
        Check(read("VillageVisuals").Contains("WorldText.MarkSign(label, sign)") && read("BridgeVisuals").Contains("WorldText.MarkSign(signLabel, sign)"), "every sign gives its board to the texts");
        Check(world.Contains("DevEmptySigns") && read("ScenarioHost").Contains("\"empty signs visible\"") && read("ScenarioScript").Contains("\"empty signs visible\""), "the question empty signs visible exists");
        foreach (string name in new[] { "S05_regression_plots_and_lodge", "S06_regression_market_storage_orders", "S08_quests", "S09_looks" })
        {
            string text = File.ReadAllText(Path.Combine(root, "Tools", "Scenarios", name + ".txt"));
            Check(text.Contains("expect empty signs visible == 0"), name + " asks for empty signs");
            Check(ScenarioParser.Question("empty signs visible".Split(' '), out _) != null, "the parser knows empty signs visible");
        }

        // 3. The paper of the windows is opaque.
        Check(WindowPaper.Alpha(253) == 255 && WindowPaper.Alpha(WindowPaper.Paper) == 255 && WindowPaper.Alpha(120) == 120 && WindowPaper.Alpha(0) == 0, "paper becomes opaque, the soft edges stay");
        Check(WindowPaper.Is("ui_window") && WindowPaper.Is("ui_window_plain") && !WindowPaper.Is("ui_slot") && read("UiSkin").Contains("if (WindowPaper.Is(name)) texture = SolidPaper(texture, name)"), "all window pictures are made opaque");

        // 4. Orders without orders: a small window that fits the sentence; with orders the window is as before.
        WindowSpec small = WindowGaps.OrdersEmpty;
        Check(WindowGaps.Find("OrdersPanel", small.Height) == small && WindowGaps.Find("OrdersPanel", WindowGaps.Orders.Height) == WindowGaps.Orders, "both Orders windows are known by their height");
        Check(WindowGaps.Orders.Width == 1240f && WindowGaps.Orders.Height == 1000f && OrderLayout.PanelWidth == 1240f && OrderLayout.PanelHeight == 1000f, "the window with orders is unchanged");
        Check(small.Height < WindowGaps.Orders.Height * 0.6f && small.Width < WindowGaps.Orders.Width * 0.8f, "the empty window is much smaller");
        Check(small.GapToBar >= WindowGaps.Share && small.TitleGap >= WindowGaps.Share && small.GapToContent >= WindowGaps.Share, "the empty window keeps the gaps: Close from the bar, title from the top, text from Close");
        Check(small.ButtonBottom > small.PaperBottom && small.ButtonTop < WindowGaps.EmptyTextY - WindowGaps.EmptyTextHeight * 0.5f, "Close is inside the window, under the text");
        Check(WindowGaps.EmptyTextY + WindowGaps.EmptyTextHeight * 0.5f < WindowGaps.EmptyTitleY - WindowGaps.EmptyTitleHeight * 0.5f, "the text is under the title");
        Check(WindowGaps.EmptyTextWidth <= small.Width - 2f * small.SideInset, "the text is inside the paper");
        string orders = read("ProgressUI");
        Check(orders.Contains("Shape(bridgeLevel < 1)") && orders.Contains("empty ? WindowGaps.OrdersEmpty : WindowGaps.Orders") && orders.Contains("window.sizeDelta.x, window.sizeDelta.y"), "the window takes the small shape only when there are no orders");
        var place = OrderLayout.Place(new ScreenBox(-960f, -540f, 1920f, 1080f), 960f, 0f, out float shrink, small.Width, small.Height);
        Check(shrink == 1f && place.Width == small.Width && place.Height == small.Height, "the small window is placed at its own size");
        OrderLayout.Place(new ScreenBox(-960f, -540f, 1920f, 1080f), 960f, 0f, out float full);
        Check(full == 1f, "the big window is placed as before");

        // 5. The padlock is 50 percent bigger and hangs over the writing field; the two signs are 15 percent bigger round the middle of the board.
        Check(Math.Abs(SignLock.Height - 0.16f * 1.5f) < 1e-6f, "the padlock is one and a half times bigger");
        foreach (float height in new[] { 1.2f, 1.3f, 1.5f })
        {
            float width = height * 1230f / 1100f;
            ScreenBox padlock = SignLock.Box(width, height), field = SignLock.Field(width, height);
            Check(padlock.Y >= field.YMax && !padlock.Overlaps(field), "the padlock does not touch the letters, sign " + height);
            Check(padlock.Width <= width * 0.2f, "the padlock is a padlock, not a lid, sign " + height);
            float middleBefore = height * SignLock.FieldMiddle;
            float grow = SignLock.ComingSoonGrow;
            float middleAfter = -(grow - 1f) * height * SignLock.FieldMiddle + grow * height * SignLock.FieldMiddle;
            Check(Math.Abs(middleBefore - middleAfter) < 1e-5f, "the bigger sign keeps the middle of its board, sign " + height);
        }
        Check(SignLock.ComingSoonGrow == 1.15f, "15 percent bigger");
        string visuals = read("VillageVisuals");
        Check(visuals.Contains("def.comingSoon ? SignLock.ComingSoonGrow : 1f") && visuals.Contains("sign.localScale = new Vector3(grow, grow, 1f)") && visuals.Contains("(48f * grow)"), "only the places that are not open grow, with their field");
        Check(visuals.Contains("label.lineSpacing") && !visuals.Contains("<size="), "the two lines of a sign share one size");

        // 6. The names on the slots are dark, locked or not: full ink on the paper, at least 4.5 : 1.
        float[] ink = { 0.27f, 0.13f, 0.03f };
        Check(Readability.TileNameAlpha == 1f && SliderLook.Contrast(ink, SliderLook.Paper) >= 4.5f, "the names on the slots read at 4.5 : 1 or better: " + SliderLook.Contrast(ink, SliderLook.Paper).ToString("0.0"));
        string market = read("MarketUI"), storage = read("StorageUI");
        Check(market.Contains("ink.a = Readability.TileNameAlpha") && storage.Contains("ink.a = Readability.TileNameAlpha") && !market.Contains("ink.a = active") && !storage.Contains("ink.a = known"), "the names are never made pale");
        Check(market.Contains("new Color(0.3f, 0.3f, 0.3f, 0.35f)") && market.Contains("cell.padlock.enabled = !known"), "a locked slot shows the padlock and the dimmed icon");

        // 7. The picture of the screen is taken with the interface; the double size picture is taken in the next frame, hidden, then the interface returns.
        string driver = read("ScenarioDriver");
        int capture = driver.IndexOf("public string Capture(", StringComparison.Ordinal);
        Check(capture > 0 && !driver.Substring(capture, driver.IndexOf("// ---- the run ----", StringComparison.Ordinal) - capture).Contains("CaptureScreenshotAsTexture(2)"), "the plain picture does not take the double size one in its frame");
        int run = driver.IndexOf("report.Results.Add(runner.Run(steps[i]));", StringComparison.Ordinal);
        int hide = driver.IndexOf("DevView.UiHidden = true;", run, StringComparison.Ordinal), shot = driver.IndexOf("CaptureHi();", run, StringComparison.Ordinal), back = driver.IndexOf("DevView.UiHidden = uiWas;", run, StringComparison.Ordinal);
        Check(run > 0 && hide > run && shot > hide && back > shot && driver.Contains("hiPicture = null;"), "the step first, then hide, the double size picture, then the interface comes back");
        Check(driver.Substring(hide, shot - hide).Contains("yield return new WaitForEndOfFrame()"), "the double size picture waits for the next frame");

        // 8. The icons that are still to be drawn: a coloured square with a letter, no warning in the log.
        string sprites = read("SmoothSprites");
        Check(sprites.Contains("LetterC") && sprites.Contains("LetterF") && !sprites.Contains("Load(\"icon_\"") && sprites.Contains("Resources.Load<Texture2D>(SmoothSprites.Folder + \"icon_\""), "the missing icons are drawn quietly");
    }

    // The tenth run: the counter counts only what draws, the bubble of the trips, the seam of the bars, the static fields.
    static void Tenth(string root)
    {
        string scripts = Path.Combine(root, "Assets", "_Game", "Scripts");
        Func<string, string> read = name => File.ReadAllText(Path.Combine(scripts, name + ".cs"));

        // 1. A hidden text is not counted, a visible one under the window is.
        var window = new List<ScreenBox> { new ScreenBox(0f, 0f, 500f, 500f) };
        var under = new ScreenBox(100f, 100f, 80f, 20f);
        Func<bool, bool, float, bool, bool> counted = (active, on, alpha, forced) => TextCover.Draws(active, on, alpha, forced) && TextCover.Hidden(under, window);
        Check(counted(true, true, 1f, false), "a visible text under the window is counted");
        Check(!counted(true, true, 1f, true), "a text hidden by forceRenderingOff is not counted");
        Check(!counted(true, false, 1f, false), "a text with a disabled component or canvas is not counted");
        Check(!counted(true, true, 0f, false), "a text with no alpha is not counted");
        Check(!counted(false, true, 1f, false), "a text of an inactive object is not counted");
        Check(!(TextCover.Draws(true, true, 1f, false) && TextCover.Hidden(new ScreenBox(900f, 900f, 50f, 20f), window)), "a visible text beside the window is not counted");
        string world = read("WorldText");
        Check(world.Contains("if (all || Draws(e)) list.Add(State(e))") && world.Contains("TextCover.Draws(e.text.gameObject.activeInHierarchy, e.canvas.enabled && e.text.enabled, e.text.color.a, !partOk)"), "the counter asks what really draws");
        Check(world.Contains("piece.enabled && !piece.forceRenderingOff") && world.Contains("e.bubble.enabled && !e.bubble.forceRenderingOff"), "a sign or a bubble that is switched off does not draw its writing");
        string hud = read("HudUI");
        Check(hud.Contains("Debug.Log(\"map texts under window: \"") && world.Contains("\" alpha=\"") && world.Contains("drawn="), "the dev log names the texts that the counter takes and their state");

        // 2. The bubble of the trips hides whole, by the rule of the signs.
        Check(read("TripListText").Contains("WorldText.MarkBubble(background, lines)") && world.Contains("e.bubble.forceRenderingOff != hide") && world.Contains("BubbleBox(e, view)"), "the paper and the lines of the list hide together");
        var paper = new ScreenBox(400f, 480f, 300f, 60f);   // sticks out over the top edge of the window
        Check(TextCover.Hidden(paper, window, TextCover.SignShare) && !TextCover.Hidden(new ScreenBox(600f, 600f, 100f, 40f), window, TextCover.SignShare), "a bubble that touches the window is hidden, one beside it stays");
        Check(world.Contains("DevEmptyBubbles") && read("ScenarioHost").Contains("\"empty bubbles visible\"") && read("ScenarioScript").Contains("\"empty bubbles visible\"") && ScenarioParser.Question("empty bubbles visible".Split(' '), out _) != null, "the question empty bubbles visible exists");
        string s09 = File.ReadAllText(Path.Combine(root, "Tools", "Scenarios", "S09_looks.txt"));
        int windows = System.Text.RegularExpressions.Regex.Matches(s09, "expect hud under window == 0").Count, bubbles = System.Text.RegularExpressions.Regex.Matches(s09, "expect empty bubbles visible == 0").Count;
        Check(windows > 0 && bubbles == windows, "S09 asks for empty bubbles after every window");

        // 3. The seam of the bars: the middle starts as dark as the end, and returns to its own colour.
        Check(Math.Abs(WindowPaper.SeamGain(100f, 125f) - 0.8f) < 1e-5f && WindowPaper.SeamGain(130f, 120f) == 1f && WindowPaper.SeamGain(50f, 0f) == 1f, "the gain only darkens");
        float gain = WindowPaper.SeamGain(100f, 125f);
        Check(Math.Abs(WindowPaper.GainAt(gain, 0) - gain) < 1e-5f && WindowPaper.GainAt(gain, WindowPaper.SeamRamp) == 1f && WindowPaper.GainAt(gain, 5000) == 1f, "the gain runs from the seam to 1");
        bool rising = true;
        for (int d = 1; d <= WindowPaper.SeamRamp; d++) rising &= WindowPaper.GainAt(gain, d) >= WindowPaper.GainAt(gain, d - 1);
        Check(rising && WindowPaper.HasSeam("ui_window_plain") && !WindowPaper.HasSeam("ui_window") && read("UiSkin").Contains("SmoothSeam(pixels, texture.width, texture.height)"), "the plain window is smoothed, the ramp never steps");

        // 5. Every type with static fields that Unity named has the attribute (and the tests have a stand-in for it).
        string attribute = "[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]";
        foreach (string name in new[] { "AdLayout", "BeaverHouse", "BeaverSpriteAnimator", "BridgeAnimals", "BridgeVisuals", "ConnectionGate", "DevView", "KeepScreenSize", "MarketUI", "ProgressUI", "RewardedAds", "RiverBanks",
                                        "SaveSystem", "ScenarioScript", "ShapeFactory", "SmoothSprites", "SmoothWorld", "StorageUI", "TapInput", "TappableTree", "Texts", "TimeSync", "TripListText", "TripVisuals",
                                        "TripWindows", "UiSkin", "VillageUI", "VillageVisuals", "WoodCounterUI", "WorldMapMath", "WorldText" })
            Check(read(name).Contains(attribute), name + ": the attribute for the static fields");
        string stub = File.ReadAllText(Path.Combine(root, "Tools", "Tests", "LifecycleStub.cs")), run = File.ReadAllText(Path.Combine(root, "Tools", "Tests", "run.ps1"));
        Check(stub.Contains("NoAutoStaticsCleanupAttribute") && run.Contains("LifecycleStub.cs") && run.Contains("Unity.Scripting.dll"), "the tests know the attribute");
    }

    // The Great Lodge screen: the buildings and their levels, the houses of the beavers, no overlapping, Back.
    static void Eleventh(string root)
    {
        string scripts = Path.Combine(root, "Assets", "_Game", "Scripts");
        Func<string, string> read = name => File.ReadAllText(Path.Combine(scripts, name + ".cs"));

        // The number of houses: ceil(beavers / perHouse), the first house always, at most 12.
        foreach (int[] row in new[] { new[] { 0, 5, 1 }, new[] { 1, 5, 1 }, new[] { 5, 5, 1 }, new[] { 6, 5, 2 }, new[] { 10, 5, 2 }, new[] { 11, 5, 3 }, new[] { 55, 5, 11 }, new[] { 56, 5, 12 },
                                      new[] { 60, 5, 12 }, new[] { 61, 5, 12 }, new[] { 500, 5, 12 }, new[] { 7, 3, 3 }, new[] { 7, 1, 7 }, new[] { 7, 0, 7 }, new[] { -4, 5, 1 } })
            Check(BaseLayout.Houses(row[0], row[1]) == row[2], "houses for " + row[0] + " beavers, " + row[1] + " per house: " + BaseLayout.Houses(row[0], row[1]));
        Check(read("GameBalanceData").Contains("public int beaversPerHouse = 5;") && read("TripManager").Contains("balance.beaversPerHouse"), "beaversPerHouse = 5 is in GameBalance");

        // The data of the places: in GameBalance (one place), as the owner gave them.
        LodgePlace[] buildings = LodgeLayout.Buildings(), burrows = LodgeLayout.Burrows();
        Check(buildings.Length == 4 && burrows.Length == 5, "four buildings and five burrows");
        string[] bi = { "academy", "workshop", "laboratory", "factory" };
        float[][] bv = { new[] { 0.141f, 0.523f, 0.166f }, new[] { 0.359f, 0.491f, 0.156f }, new[] { 0.610f, 0.519f, 0.167f }, new[] { 0.849f, 0.495f, 0.178f } };
        for (int i = 0; i < 4; i++)
            Check(buildings[i].id == bi[i] && buildings[i].picture == bi[i] && buildings[i].x == bv[i][0] && buildings[i].y == bv[i][1] && buildings[i].width == bv[i][2], "building " + bi[i] + " is where the owner put it");
        string[] pic = { "burrow_1", "burrow_3", "burrow_2", "burrow_1", "burrow_3" };
        float[][] rv = { new[] { 0.335f, 0.797f, 0.143f }, new[] { 0.628f, 0.791f, 0.122f }, new[] { 0.153f, 0.757f, 0.071f }, new[] { 0.819f, 0.834f, 0.143f }, new[] { 0.230f, 0.985f, 0.122f } };
        for (int i = 0; i < 5; i++)
            Check(burrows[i].picture == pic[i] && burrows[i].x == rv[i][0] && burrows[i].y == rv[i][1] && Math.Abs(burrows[i].width - rv[i][2] * 1.15f) < 0.0005f, "burrow place " + (i + 1) + ": " + pic[i]);
        // What the screen shows: the one size factor (8 percent) on top, around the feet.
        LodgePlace[] shownBuildings = LodgeLayout.SizedBuildings(buildings, LodgeLayout.SizeScale), shownBurrows = LodgeLayout.SizedBurrows(LodgeLayout.BaseBurrows(), LodgeLayout.BurrowScale, LodgeLayout.SizeScale);
        Check(Math.Abs(LodgeLayout.SizeScale - 1.08f) < 1e-6f && new LodgePaths().buildingScale == LodgeLayout.SizeScale, "the size factor of the Great Lodge screen is 1.08, in the data");
        for (int i = 0; i < 4; i++) Check(Math.Abs(shownBuildings[i].width - buildings[i].width * 1.08f) < 1e-6f && shownBuildings[i].x == buildings[i].x && shownBuildings[i].y == buildings[i].y, "building " + bi[i] + " is 8 percent bigger, the foot stays");
        for (int i = 0; i < 5; i++) Check(Math.Abs(shownBurrows[i].width - burrows[i].width * 1.08f) < 1e-6f && shownBurrows[i].x == burrows[i].x && shownBurrows[i].y == burrows[i].y, "burrow " + (i + 1) + " is 8 percent bigger, the foot stays");
        {
            var all = new List<LodgePlace>(shownBuildings);
            all.AddRange(shownBurrows);
            var baseAll = new List<LodgePlace>(buildings);
            baseAll.AddRange(burrows);
            var frameBox = new ScreenBox(-LodgeScreen.Width * 0.5f, -LodgeScreen.FrameHeight * 0.5f, LodgeScreen.Width, LodgeScreen.FrameHeight);
            ScreenBox[] fixedBoxes = { LodgeScreen.Title(), LodgeScreen.Back(), LodgeScreen.Numbers() };
            for (int i = 0; i < all.Count; i++)
            {
                ScreenBox a = LodgeScreen.Box(all[i]);
                Check(a.Inside(frameBox), "the bigger " + all[i].id + " is whole on the screen");
                foreach (ScreenBox f in fixedBoxes) Check(!a.Overlaps(f), "the bigger " + all[i].id + " is under no button, title or plate");
                for (int j = i + 1; j < all.Count; j++)
                {
                    ScreenBox b = LodgeScreen.Box(all[j]);
                    // The boxes have empty corners: they may touch, but not cover each other by more than the allowed margin in both directions.
                    float ox = Math.Min(a.XMax, b.XMax) - Math.Max(a.X, b.X), oy = Math.Min(a.YMax, b.YMax) - Math.Max(a.Y, b.Y);
                    // Before the change the same two boxes: covering now only counts when they covered before too (the corners of a picture are empty).
                    ScreenBox a0 = LodgeScreen.Box(baseAll[i]), b0 = LodgeScreen.Box(baseAll[j]);
                    float ox0 = Math.Min(a0.XMax, b0.XMax) - Math.Max(a0.X, b0.X), oy0 = Math.Min(a0.YMax, b0.YMax) - Math.Max(a0.Y, b0.Y);
                    bool coversNow = ox > LodgeScreen.Allowed && oy > LodgeScreen.Allowed, coveredBefore = ox0 > LodgeScreen.Allowed && oy0 > LodgeScreen.Allowed;
                    Check(!coversNow || coveredBefore, "the bigger " + all[i].id + " and " + all[j].id + " do not cover each other when they did not before");
                }
            }
        }
        string balanceCode = read("GameBalanceData");
        Check(balanceCode.Contains("public LodgePlace[] lodgeBuildings2 = LodgeLayout.Buildings();") && balanceCode.Contains("public LodgePlace[] lodgeBurrows2 = LodgeLayout.BaseBurrows();") && balanceCode.Contains("public float lodgeBurrowScale = LodgeLayout.BurrowScale;") && LodgeLayout.BurrowScale == 1.15f && Math.Abs(LodgeLayout.BaseBurrows()[0].width - 0.143f) < 1e-6, "the places are in GameBalance");
        foreach (LodgePlace p in burrows.Concat(buildings))
        {
            Check(p.x > 0f && p.x < 1f && p.y > 0f && p.y <= 1f && p.width > 0f && p.width < 1f, p.id + ": inside the picture");
            Check(File.Exists(Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Lodge", p.picture + ".png")) && File.Exists(Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Lodge", p.picture + ".png.meta")), p.id + ": the picture and its meta are in the project");
        }
        Check(File.Exists(Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Lodge", "great_lodge_bg.png.meta")) && File.Exists(Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Lodge.meta")), "the background and the folder have their meta");
        // The drawing order: lower on the picture is nearer, so drawn later.
        var drawn = LodgeScreen.DrawOrder(burrows.Concat(buildings));
        bool sorted = true;
        for (int i = 1; i < drawn.Count; i++) if (drawn[i].y < drawn[i - 1].y) sorted = false;
        Check(sorted && drawn[drawn.Count - 1].id == "burrow5", "things are drawn from the top of the picture down");
        // Whole pictures: the folder is in Resources, the settings are set in the meta (bilinear, 2048 / 1024, readable for the cut).
        foreach (string name in new[] { "great_lodge_bg", "academy", "workshop", "laboratory", "factory", "burrow_1", "burrow_2", "burrow_3" })
        {
            string meta = File.ReadAllText(Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Lodge", name + ".png.meta"));
            Check(meta.Contains("filterMode: 1") && meta.Contains("maxTextureSize: " + (name == "great_lodge_bg" ? "2048" : "1024")) && meta.Contains("spritePivot: {x: 0.5, y: 0}"), name + ": smooth, size limit, pivot at the bottom centre");
        }

        // The screen: nothing overlaps, for every number of burrows; everything lies inside it; Back is big enough to touch.
        var screen = new ScreenBox(-LodgeScreen.Width * 0.5f, -LodgeScreen.FrameHeight * 0.5f, LodgeScreen.Width, LodgeScreen.FrameHeight);
        for (int shown = 0; shown <= burrows.Length; shown++)
        {
            var boxes = LodgeScreen.Boxes(buildings, burrows, shown);
            Check(LodgeScreen.Overlaps(boxes) == 0, "the Lodge screen with " + shown + " burrows: nothing overlaps");
            foreach (var box in boxes) Check(box.Value.Inside(screen), "the Lodge screen: " + box.Key + " lies inside the screen (" + shown + " burrows)");
        }
        Check(LodgeScreen.Back().Width >= LodgeScreen.MinTouch && LodgeScreen.Back().Height >= LodgeScreen.MinTouch, "Back is at least 48 dp each way");
        Check(LodgeScreen.Back().X >= screen.X + 40f && LodgeScreen.Back().YMax <= screen.YMax - 40f, "Back keeps its distance from the corner");
        Check(LodgeScreen.SignNameFont >= 0.18f * LodgeScreen.SignField().Height * 0.5f && LodgeScreen.SignNeedFont >= 0.18f * LodgeScreen.SignField().Height * 0.5f && LodgeScreen.NumbersFont >= 0.18f * LodgeScreen.NumbersHeight && LodgeScreen.TitleFont >= 0.18f * LodgeScreen.TitleHeight, "the letters are at least 18 percent of the height of their plate");
        Check(Math.Abs(LodgeScreen.FeetY(buildings[0]) - (0.5f - 0.523f) * LodgeScreen.Height) < 0.01f && Math.Abs(LodgeScreen.FeetX(buildings[0]) - (0.141f - 0.5f) * LodgeScreen.Width) < 0.01f, "x from the left and y from the top of the picture become the feet on the screen");
        Check(Math.Abs(LodgeScreen.Box(buildings[3]).Width - 0.178f * 1920f) < 0.01f, "the width is a part of the width of the background");
        Check(LodgeScreen.Overlaps(new List<KeyValuePair<string, ScreenBox>> { new KeyValuePair<string, ScreenBox>("a", new ScreenBox(0, 0, 100, 100)), new KeyValuePair<string, ScreenBox>("b", new ScreenBox(50, 50, 100, 100)) }) == 1, "the overlap test finds covering boxes");

        // The buildings open with the level of the player: 3, 5, 7; the Factory only with the whole land, which no game has.
        List<ChamberDef> chambers = VillageDefaults.Chambers();
        Check(chambers.Count == 4 && chambers[0].id == "academy" && chambers[1].id == "workshop" && chambers[2].id == "laboratory" && chambers[3].id == "factory", "the four buildings in the order of the screen");
        int[] need = { 3, 5, 7 };
        for (int level = 1; level <= 40; level++)
        {
            for (int c = 0; c < 3; c++)
                Check((LodgeScreen.StateOf(chambers[c], level, 0) == LodgeScreen.Lock.Open) == (level >= need[c]), "level " + level + ": " + chambers[c].id + (level >= need[c] ? " is open" : " is closed"));
            Check(LodgeScreen.StateOf(chambers[3], level, 0) == LodgeScreen.Lock.Locked, "level " + level + ": the Factory is locked");
        }
        Check(LodgeScreen.StateOf(chambers[3], 40, 99) == LodgeScreen.Lock.Locked && LodgeScreen.StateOf(chambers[3], 1, 100) == LodgeScreen.Lock.Open, "the Factory needs 100 percent of the land");
        Check(read("VillageManager").Contains("LandPercent => 0"), "no game has restored any land yet");

        // Back puts the camera where it was.
        var mark = new CameraBookmark();
        Check(!mark.Restore(out _, out _, out _), "nothing saved: nothing to restore");
        mark.Save(12.5f, -3f, 7f);
        Check(mark.Restore(out float cx, out float cy, out float cs) && cx == 12.5f && cy == -3f && cs == 7f, "Back restores the camera");
        Check(!mark.Restore(out _, out _, out _), "a bookmark is used once");

        // The code: the houses are only on the screen, the map keeps the house of the beginning, no tap on the houses, the old window is gone.
        string ui = read("VillageUI");
        Check(ui.Contains("bookmark.Save(") && ui.Contains("bookmark.Restore(") && ui.Contains("alphaHitTestMinimumThreshold") && ui.Contains("\"BackButton\"") && ui.Contains("OpenBuilding") && ui.Contains("lodge.underConstruction"), "the Lodge screen: Back, the camera, buildings, houses that cannot be tapped");
        Check(!ui.Contains("WindowGaps.Lodge.") && !ui.Contains("LodgeFirstRow"), "the old window of the Great Lodge is gone");
        Check(!read("SmoothVillage").Contains("BaseLayout") && !read("SmoothVillage").Contains("BeaverHomes"), "the map has no houses of the population");
        Check(!read("SaveData").Contains("houses") && !read("SaveCodec").Contains("houses"), "the saved game has no house count (it follows from the beavers)");
        Check(WindowGaps.Find("LodgeScreen", 1080f) != null && WindowGaps.Find("ConstructionPanel", 440f) != null, "the screen and the small window are known to the window checks");
        Check(WindowGaps.Construction.GapToBar >= WindowGaps.Share && WindowGaps.Construction.ButtonHeight > 0f, "Under construction: the Close button keeps its distance from the bottom bar");
        foreach (string key in new[] { "lodge.title", "lodge.back", "lodge.locked", "lodge.lockedLevel", "lodge.underConstruction", "lodge.beavers", "lodge.houses" })
            Check(!string.IsNullOrEmpty(Texts.Get(key, 3)) && Texts.Get(key, 3) != key, "the text " + key + " exists");
        string s10 = File.ReadAllText(Path.Combine(root, "Tools", "Scenarios", "S10_lodge.txt"));
        foreach (string needed in new[] { "reset save", "tap lodge", "screenshot lodge_inside_level_1_one_burrow_all_locked", "screenshot lodge_all_5_burrows_all_open", "expect beaver houses == 5", "set level 3", "set level 5", "set level 7", "screenshot lodge_inside_level_3", "screenshot lodge_inside_level_5", "screenshot lodge_inside_level_7",
                                          "set beavers 1", "set beavers 6", "set beavers 11", "expect beaver houses == 1", "expect beaver houses == 2", "expect beaver houses == 3", "expect plots overlap == 0",
                                          "expect window buttons inside frame == yes", "expect map texts under window == 0", "expect not window open", "screenshot lodge_houses_3", "screenshot lodge_back_on_map" })
            Check(s10.Contains(needed), "S10: " + needed);
        foreach (string q in new[] { "plots overlap", "beaver houses", "construction window", "beavers total", "great lodge cell", "great lodge clear of water", "great lodge overlaps", "dev panel inside screen" })
            Check(ScenarioParser.Question(q.Split(' '), out _) != null, "the parser knows " + q);
        Check(ScenarioParser.Commands.ContainsKey("set beavers") && ScenarioParser.Commands.ContainsKey("add beavers") && ScenarioParser.Commands.ContainsKey("dump layout"), "the commands set beavers, add beavers and dump layout exist");
        Check(WindowClose.Pick(new[] { "BackButton" }, new[] { "Back" }, "OK") == -1 && WindowClose.Pick(new[] { "BackButton", "CloseButton" }, new[] { "Back", "Close" }, "OK") == 1, "close window never presses Back");
        Check(WindowClose.PickBack(new[] { "CloseButton", "BackButton" }) == 1 && WindowClose.PickBack(new[] { "CloseButton" }) == -1, "close lodge presses only Back");
        // One "close window" closes one window; "close all windows" many; neither leaves the Great Lodge screen.
        string host = read("ScenarioHost");
        Check(host.Contains("CloseWindow(1)") && host.Contains("CloseWindow(6)") && host.Contains("CloseLodge()") && host.Contains("static string CloseWindow(int most)"), "close window closes one, close all windows up to six");
        Check(ScenarioParser.Commands.ContainsKey("close lodge") && ScenarioParser.Commands.ContainsKey("close all") && ScenarioParser.Commands.ContainsKey("focus"), "the commands close lodge, close all windows and focus exist");
        Check(s10.Contains("close lodge") && s10.Contains("screenshot lodge_under_construction_over_screen") && s10.Contains("focus beaverhome") && s10.Contains("focus lodge") && !s10.Contains("zoom in"), "S10 uses the new commands");
        Check(ui.IndexOf("BuildConstructionPanel(canvas);") > ui.IndexOf("BuildLodgePanel(canvas);"), "the Under construction window is built after the Lodge screen, so it is drawn over it");
        Check(ui.Contains("lodgeBox.localScale") && ui.Contains("NumbersPlate") && ui.Contains("ShadowSprite") && ui.Contains("DrawOrder") && ui.Contains("chamberPlates[i].gameObject.SetActive(open && stage >= LodgeBuildStage.Appearing)") && !ui.Contains("beaversText.color"), "the Lodge screen is fitted to the phone, the numbers are dark on a plate");

        // The numbers: one plate in the top right corner, whole lines inside it, away from the edge of the screen and from every other plate.
        ScreenBox numbers = LodgeScreen.Numbers();
        Check(numbers.Inside(screen) && screen.XMax - numbers.XMax >= 40f && screen.YMax - numbers.YMax >= 40f, "the numbers plate keeps its distance from the edges");
        Check(LodgeScreen.BeaversLine().Inside(numbers) && LodgeScreen.HousesLine().Inside(numbers) && !LodgeScreen.BeaversLine().Overlaps(LodgeScreen.HousesLine()), "both lines are inside the plate and do not touch");
        Check(LodgeScreen.NumbersFont <= LodgeScreen.NumbersLine * 0.75f && LodgeScreen.NumbersFont >= 0.18f * LodgeScreen.NumbersHeight, "a line of the numbers is high enough for its letters and big enough to read");
        // The signs: small, all of one size; a closed building has none drawn and its sign stands in the middle of its base, an open one has its sign beside it.
        LodgePlace[] signPlaces = LodgeLayout.Signs();
        ScreenBox[] signs = LodgeScreen.Signs(signPlaces);
        Check(signPlaces.Length == 4 && signs.Length == 4, "four fixed places of the signs, in the data");
        for (int mask = 0; mask < 16; mask++)
        {
            var open = new bool[4];
            for (int i = 0; i < 4; i++) open[i] = (mask & (1 << i)) != 0;
            Check(LodgeScreen.SignProblems(signPlaces, shownBuildings, shownBurrows, open) == 0, "signs " + mask + ": whole, over no drawn building, burrow or plate (board and post), 20 apart");
        }
        for (int i = 0; i < 4; i++)
        {
            ScreenBox board = LodgeScreen.SignBoard(signs[i]);
            ScreenBox own = LodgeScreen.Box(buildings[i]);
            Check(board.Inside(screen), "the sign of " + buildings[i].id + " is whole on the screen");
            Check(board.Y - numbers.YMax >= 10f || numbers.Y - board.YMax >= 10f || board.X - numbers.XMax >= 10f || numbers.X - board.XMax >= 10f, "the sign of " + buildings[i].id + " is at least 10 reference pixels from the numbers");
            Check(Math.Abs(signs[i].X + signs[i].Width * 0.5f - LodgeScreen.FeetX(buildings[i])) < 0.01f && Math.Abs(signs[i].Y - own.Y) < 0.01f, "the sign of " + buildings[i].id + " stands at the middle of the base of its building");
            for (int j = i + 1; j < 4; j++)
                foreach (ScreenBox pa in LodgeScreen.SignParts(signs[i])) foreach (ScreenBox pc in LodgeScreen.SignParts(signs[j]))
                    Check(!new ScreenBox(pa.X - 20f, pa.Y - 20f, pa.Width + 40f, pa.Height + 40f).Overlaps(pc), "signs " + i + " and " + j + " are 20 apart");
        }
        Check(Math.Abs(LodgeLayout.Signs()[2].x - 0.555f) * 1920f >= 70f, "the sign of the Laboratory stands at least 70 reference pixels to the right of where it stood");
        // The sign of the Laboratory and of every closed building keeps 20 from the five places of the burrows (board and post).
        for (int i = 0; i < 4; i++)
            foreach (ScreenBox part in LodgeScreen.SignParts(signs[i]))
                foreach (LodgePlace burrow in shownBurrows)
                {
                    ScreenBox bb = LodgeScreen.Box(burrow);
                    Check(!new ScreenBox(bb.X - 20f, bb.Y - 20f, bb.Width + 40f, bb.Height + 40f).Overlaps(part), "the sign " + i + " is 20 from the burrow place " + burrow.id);
                }
        Check(read("VillageUI").Contains("chamberSigns[i].gameObject.SetActive(!open)") && read("VillageUI").Contains("LayoutSignText(i)") && !read("VillageUI").Contains("NameMiddle"), "an open building has no sign; the writing of a sign is centred as a block");
        Check(!read("VillageUI").Contains("chamberLocks") && read("GameBalanceData").Contains("lodgeSigns2"), "no padlock on the Great Lodge signs; the places of the signs are in GameBalance");
        string s10b = File.ReadAllText(Path.Combine(root, "Tools", "Scenarios", "S10_lodge.txt"));
        Check(LodgeScreen.SignWidth >= 190f && LodgeScreen.SignWidth <= 230.01f && Math.Abs(LodgeScreen.SignHeight / LodgeScreen.SignWidth - 1100f / 1230f) < 0.001f, "the board is about 200 wide with the proportions of the sprite");
        Check(screen.YMax - numbers.YMax >= LodgeScreen.ToolBarHeight / 0.8f, "the numbers stand below the buttons of the dev panel (a phone shows the frame at 0.8 at the least)");
        Check(read("VillageUI").Contains("SignFont(chamberNames[i]") && read("VillageUI").Contains("SignMinPixels") && !read("VillageUI").Contains("UiKit.Shrink(need"), "the letters of a sign are never under 22 pixels of the screen");
        Check(read("VillageUI").Contains("Texts.Get(\"lodge.houses\", shownBurrows)") && s10b.Contains("lodge numbers contains \"Houses: 5\"") && s10b.Contains("tap button:Sign0") && s10b.Contains("tap button:Sign3") && s10b.Contains("tap button:Building0") && s10b.Contains("expect lodge sign at building base <= 12") && s10b.Contains("expect lodge open signs drawn == 0") && s10b.Contains("expect lodge closed signs drawn == 4") && s10b.Contains("expect lodge sign text margins <= 6") && s10b.Contains("expect lodge sign least margin >= 8") && s10b.Contains("expect lodge sign covers building == 0") && s10b.Contains("expect lodge dev buttons over numbers == 0"), "S10 clicks the signs, counts the houses drawn, checks the signs and the dev buttons");
        Check(Texts.Get("lodge.lockedLand") == "Finish Willow Bend" && Texts.Get("lodge.lockedLevel", 7) == "Reach level 7", "the texts of the signs");
        string lodgeUi = read("VillageUI");
        Check(lodgeUi.Contains("chamberPlates[i].gameObject.SetActive(open && stage >= LodgeBuildStage.Appearing)") && !lodgeUi.Contains("0.45f, 0.45f, 0.45f") && lodgeUi.Contains("UiSkin.Sign,") && !lodgeUi.Contains("LodgeScreen.Label(") && !lodgeUi.Contains("\"State\" + i"), "the buildings have the wooden sign of the map, no paper plate over the roof");
        // The colours: the pictures are copied into colour textures, the background is a layer under the screen, measured against the files.
        string sprites = read("SmoothSprites");
        Check(!sprites.Contains("LoadCopy") && !ui.Contains("LoadCopy"), "no colour copies of textures any more (the project draws in Gamma)");
        string settings = File.ReadAllText(Path.Combine(root, "ProjectSettings", "ProjectSettings.asset"));
        Check(settings.Contains("m_ActiveColorSpace: 0"), "the colour space of the project is Gamma (the pictures were drawn twice as light in Linear)");
        foreach (string meta in Directory.GetFiles(Path.Combine(root, "Assets", "_Game", "Resources", "Art"), "*.png.meta", SearchOption.AllDirectories))
            Check(File.ReadAllText(meta).Contains("sRGBTexture: 1") && File.ReadAllText(meta).Contains("textureType: 8"), Path.GetFileName(meta) + ": a colour picture (sRGB on, sprite)");
        Check(File.ReadAllText(Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Lodge", "great_lodge_bg.png.meta")).Contains("isReadable: 0"), "the background is not readable (the blur is made on the graphics card)");
        Check(ui.Contains("BuildBackdrop") && ui.Contains("RawImage") && ui.Contains("Graphics.Blit") && ui.Contains("AspectRatioFitter.AspectMode.EnvelopeParent") && ui.Contains("SetSiblingIndex(0)") && ui.Contains("new Color(0.6f, 0.6f, 0.6f, 1f)"), "a blurred, 40 percent darker copy of the background covers the screen under the picture");
        Check(read("ScenarioHost").Contains("lodge texts outside") && ui.Contains("DevTextsOutside"), "the scenario asks whether a text leaves its plate");
        Check(s10.Contains("expect lodge signs == 4") && s10.Contains("expect lodge padlocks on buildings == 0") && s10.Contains("expect lodge locked buildings drawn == 0") && s10.Contains("expect lodge sign overlaps == 0") && s10.Contains("expect lodge sign padlocks == 0") && s10.Contains("expect lodge sign lines <= 2") && s10.Contains("expect lodge wrong needs == 0") && s10.Contains("expect lodge sign problems == 0") && s10.Contains("\"Finish Willow Bend\""), "S10 checks the signs of the buildings");
        Check(s10.Contains("measure lodge background") && s10.Contains("expect lodge background difference <= 10") && s10.Contains("expect lodge texts outside == 0"), "S10 measures the colours and the texts");
        Check(read("ScenarioDriver").Contains("no violations in checks.log during the run") && read("ScenarioDriver").Contains("ViolationsAllowed") && read("ScenarioRunner").Contains("\"Violations: \""), "a scenario fails on a violation, unless it allows them, and the report lists them");
        string s11 = File.ReadAllText(Path.Combine(root, "Tools", "Scenarios", "S11_color_space.txt"));
        Check(s11.Contains("expect shown window == MarketPanel") && s11.Contains("expect shown window == OrdersPanel") && s11.Contains("expect shown window == QuestPanel") && !s11.Contains("expect window open") && read("ScenarioHost").Contains("ShownWindow()"), "S11 asks for the window that is really on the screen, after a wait");
        Check(read("ScenarioDriver").Contains("no exceptions or errors in the Unity log during the run") && read("ScenarioDriver").Contains("Application.logMessageReceived") && read("ScenarioRunner").Contains("\"Log errors: \""), "a scenario fails on an exception or an error of the Unity log; the report counts them");
        foreach (string q in new[] { "shown window", "lodge signs", "lodge padlocks", "lodge needs", "lodge wrong needs", "lodge sign problems", "lodge locked buildings drawn", "lodge padlocks on buildings", "lodge sign padlocks", "lodge sign overlaps" })
            Check(ScenarioParser.Question(q.Split(' '), out _) != null, "the parser knows " + q);
        Check(!lodgeUi.Contains("RemoveComponent") && !System.Text.RegularExpressions.Regex.IsMatch(lodgeUi, "Destroy\\([^)]*GetComponent<"), "no component is destroyed and another added in the same frame");
        // The change between the map and the Great Lodge: dark brown in and out, a little zoom, touches ignored meanwhile, no time in a scenario run, the time in GameBalance.
        string balanceCode2 = read("GameBalanceData");
        Check(balanceCode2.Contains("public float lodgeFadeSeconds = 0.22f;") && balanceCode2.Contains("public float lodgeDarkSeconds = 0.15f;") && lodgeUi.Contains("Time.unscaledDeltaTime") && lodgeUi.Contains("transitionDim.raycastTarget = true") && lodgeUi.Contains("if (transition != null) return;")
              && lodgeUi.Contains("TransitionZoom = 1.04f") && lodgeUi.Contains("new Color(0.03f, 0.02f, 0.01f, 1f)") && lodgeUi.Contains("Fade(CloseLodgeNow, false)") && lodgeUi.Contains("Fade(() => OpenScreenNow(screen), true)"),
              "the change between the map and the Great Lodge, both ways, ignores touches meanwhile");
        Check(lodgeUi.Contains("if (InstantTransitions ||") && read("ScenarioDriver").Contains("VillageUI.InstantTransitions = true") && read("ScenarioDriver").Contains("VillageUI.InstantTransitions = false"), "a scenario run has no time for the change");
        // The builder beaver of the Great Lodge: time in GameBalance, a picture only, an old save marks its open chambers built, the scenarios can ask for the time.
        string managerCode = read("VillageManager");
        Check(balanceCode2.Contains("public float lodgeBuildSeconds = 10f;"), "GameBalance holds the building time (10 s)");
        Check(managerCode.Contains("data.version < 14") && managerCode.Contains("State.Lodge.MarkBuilt(c.id)") && managerCode.Contains("StartLodgeBuild"), "an old save marks its open chambers built");
        Check(!lodgeUi.Contains("Beavers.Add") && lodgeUi.Contains("if (!BuildingUsable(index)) return;") && lodgeUi.Contains("open && stage >= LodgeBuildStage.Appearing"), "a building under construction cannot be touched; the builder takes no slot");
        Check(lodgeUi.Contains("BuildSecondsOverride") && read("ScenarioDriver").Contains("VillageUI.BuildSecondsOverride = 0f"), "a scenario run builds at once unless the scenario asks");
        string s10c = File.ReadAllText(Path.Combine(root, "Tools", "Scenarios", "S10_lodge.txt"));
        Check(s10c.Contains("expect lodge builder visible") && s10c.Contains("expect not lodge building usable") && s10c.Contains("expect lodge tap building == 0") && s10c.Contains("expect lodge builder work changes == 0") && s10c.Contains("build time 4"), "S10 checks the builder: visible, the building usable only after, no work slots");
        foreach (string n in new[] { "S05_regression_plots_and_lodge", "S09_looks", "S10_lodge", "S11_color_space" })
            foreach (string f in Directory.GetFiles(Path.Combine(root, "Tools", "Scenarios"), n.Substring(0, 3) + "_*.txt"))
                Check(File.ReadAllText(f).Contains("expect instant transitions"), "the changes stay instant after reset save: " + Path.GetFileName(f));
        string cameraCode = read("CameraPanner");
        Check(!cameraCode.Contains("ZoomOutToFit") && read("WorldConfig").Contains("minZoom = 0.4f") && File.ReadAllText(Path.Combine(root, "Assets", "_Game", "Resources", "WorldConfig.asset")).Contains("minZoom: 0.4"), "the far limit of the camera is the same for the player and the dev view (0.4)");
        // The builder walks along the sandy path of the background; the shadow of a building comes with it; what stands is there without dust.
        Check(balanceCode2.Contains("public LodgePaths lodgePaths = new LodgePaths();") && balanceCode2.Contains("public float beaverWalkSpeed = 0.9f;") && !balanceCode2.Contains("lodgeBuilderSpeed") && Math.Abs(0.9f - new AnimalSettings().walkSpeed * 0.6f) < 1e-5f && Math.Abs(WalkSpeeds.LodgeCanvasSpeed(0.9f, 0.57f) - 98.5f) < 0.5f && !balanceCode2.Contains("lodgeBuilderWalkSeconds"), "the paths and the speed are in GameBalance");
        Check(lodgeUi.Contains("chamberShadows[i].gameObject.SetActive(chamberPlates[i].gameObject.activeSelf)") && lodgeUi.Contains("NoticeBurrow(i)") && lodgeUi.Contains("quietRefresh = true;"), "the shadow follows the building; the dust only comes with a real change");
        string s10d = File.ReadAllText(Path.Combine(root, "Tools", "Scenarios", "S10_lodge.txt"));
        Check(s10d.Contains("expect lodge puffs == 0") && s10d.Contains("expect lodge builder path worst <= 40") && s10d.Contains("expect lodge shadow mismatch == 0"), "S10 checks the dust, the path and the shadows");
        // The dust of the building work: the same puffs as over a bridge, in the area of the building, a pool, none at the open.
        string dustCode = read("LodgeDust");
        Check(dustCode.Contains("DustMath.Size(settings") && dustCode.Contains("DustMath.LifeAlpha") && dustCode.Contains("pool = new Puff[") && !dustCode.Contains("Destroy(") && !dustCode.Contains("Instantiate("), "the building dust is a pool of the bridge puffs");
        Check(balanceCode2.Contains("lodgeDustAreaScale = 1.12f") && balanceCode2.Contains("lodgeDustMaxPuffs = 60") && balanceCode2.Contains("lodgeDustSettleSeconds = 1f"), "GameBalance holds the dust numbers");
        Check(lodgeUi.Contains("lodgeDust.Burst(") && lodgeUi.Contains("lodgeDust.Emit(") && !lodgeUi.Contains("nextDust"), "the cloud once a second is replaced");
        string s10e = File.ReadAllText(Path.Combine(root, "Tools", "Scenarios", "S10_lodge.txt"));
        Check(s10e.Contains("expect lodge build dust active >= 1") && s10e.Contains("expect lodge build dust active == 0") && s10e.Contains("expect lodge build dust outside == 0") && s10e.Contains("expect lodge puffs == 0"), "S10 checks the building dust");
        // Every building a beaver builds uses the same dust model: bridges, plots on the map, chambers and burrows of the Great Lodge.
        string bridgeDust = read("BridgeDust"), plotsCode = read("VillageVisuals");
        Check(bridgeDust.Contains("BuildDustMath.Rate(settings, progress)") && bridgeDust.Contains("BuildDustMath.Grow(") && bridgeDust.Contains("Mathf.Clamp(p.X + settings.driftSpeed * dt, min.x, max.x)") && !bridgeDust.Contains("Destroy(") && !bridgeDust.Contains("Instantiate("), "the bridge dust has the common density, area and pool");
        Check(plotsCode.Contains("spot.dust.Build(") && plotsCode.Contains("spot.dust.Finish()") && plotsCode.Contains("go.AddComponent<BridgeDust>()") && read("DustMath").Contains("dustAreaScale = BuildDustMath.AreaScale"), "the plots on the map use the same dust");
        int buildAt = plotsCode.IndexOf("void BuildDust(PlotSpot spot"), gateAt = plotsCode.IndexOf("if (!spot.gate.On) return;"), puffAt = plotsCode.IndexOf("spot.dust.Build(");
        Check(buildAt > 0 && gateAt > buildAt && puffAt > gateAt && plotsCode.IndexOf("spot.dust.Build(", puffAt + 1) < 0 && plotsCode.IndexOf("dust.Build(") == puffAt + 5, "the plots and the nursery have one place that makes dust, and it asks the gate first");
        Check(plotsCode.Contains("if (def.id == \"clay_pit\" && BuildClayPit(spot, world)) { sources.Add(spot); return; }") && plotsCode.Contains("picture = spot.building != null ? spot.building : spot.scenery") && read("TripVisuals").Contains("trip.resource == ResourceType.Clay && VillageVisuals.TryClayWorkPoint"), "the clay pit has no sign, is tapped by its picture, and the clay trips go to it");
        Check(plotsCode.IndexOf("spot.gate.Builders(true)") > plotsCode.IndexOf("BeaverWalk.Run(beaver.transform, smooth, BeaverState.Walk") && plotsCode.Contains("smooth.AxeHit += spot.gate.Hit"), "the gate opens after the walk, with the axe");
        var gate = new DustGate();
        gate.Hit(); Check(!gate.On, "no dust: nobody is there");
        gate.Builders(true); Check(!gate.On, "no dust: he is there but has not hit yet");
        gate.Hit(); Check(gate.On, "dust from the first hit");
        gate.Builders(false); Check(!gate.On, "no dust when he is gone");
        Check(lodgeUi.Contains("UpdateBurrowBuilds()") && lodgeUi.Contains("lodgeDust.Emit(i, DustArea(i)") && lodgeUi.Contains("lodgeDust.Burst(4 + i,") && !lodgeUi.Contains("SpawnDust(LodgeScreen.Box(Places(true)") && balanceCode2.Contains("public float lodgeBurrowBuildSeconds2 = 10f;") && !balanceCode2.Contains("lodgeBurrowBuildSeconds ="), "the new burrows use the same dust");
        string s05d = File.ReadAllText(Directory.GetFiles(Path.Combine(root, "Tools", "Scenarios"), "S05_*.txt")[0]);
        Check(s05d.Contains("expect map build dust active >= 1") && s05d.Contains("expect map build dust outside == 0") && s05d.Contains("expect map build dust active == 0") && s10e.Contains("expect lodge new burrow alpha < 0.7") && s10e.Contains("expect lodge new burrow alpha >= 1"), "S05 and S10 check the dust of the plots and the burrows");
        // The four pictures of the Great Lodge on the map: imported with their meta, one pixel size, the stage follows the built chambers, never saved apart.
        foreach (int n in new[] { 1, 2, 3, 4 })
        {
            string stagePic = Path.Combine(root, "Assets", "_Game", "Resources", "Art", "Smooth", "great_lodge_stage_" + n + ".png");
            string stageMeta = File.ReadAllText(stagePic + ".meta");
            Check(File.Exists(stagePic) && File.Exists(Path.Combine(root, "ArtSource", "Great_Lodge_" + n + ".png")) && stageMeta.Contains("filterMode: 1") && stageMeta.Contains("sRGBTexture: 1") && stageMeta.Contains("isReadable: 1") && stageMeta.Contains("spritePivot: {x: 0.5, y: 0}"), "stage picture " + n + " is imported (the original stays in ArtSource)");
        }
        string visualsCode = read("VillageVisuals");
        Check(visualsCode.Contains("GreatLodgeStage.For(village.LodgeBuiltCount())") && visualsCode.Contains("great_lodge_stage_") && visualsCode.Contains("pixelsPerUnit = boxes[sprites.Length - 1].Height / height") && visualsCode.Contains("lodgeDust.Finish()") && visualsCode.Contains("VillageUI.IsOpen") && !read("SaveData").Contains("lodgeStage"), "the stage is worked out from the built chambers, with one pixel size, dust and a fade, and is not saved");
        string s12 = File.ReadAllText(Path.Combine(root, "Tools", "Scenarios", "S12_lodge_stages.txt"));
        Check(s12.Contains("expect great lodge stage == 4") && s12.Contains("expect great lodge stage sprite loaded") && s12.Contains("expect great lodge stage in frame") && s12.Contains("screenshot great_lodge_stage_3_two_built"), "S12 checks the four stages");
        string worldAsset = File.ReadAllText(Path.Combine(root, "Assets", "_Game", "Resources", "WorldConfig.asset"));
        Check(worldAsset.Contains("worldRows: 2") && worldAsset.Contains("worldColumns: 3\n") && read("WorldConfig").Contains("worldRows = 2") && read("WorldConfig").Contains("worldColumns = 3f"), "the world is back at its first size: 2 map heights, 3 map widths");
        Check(ScenarioParser.Commands.ContainsKey("measure lodge") && ScenarioParser.Commands.ContainsKey("allow violations"), "the commands measure lodge and allow violations exist");
        foreach (string q in new[] { "lodge background difference", "lodge building difference", "lodge burrow difference", "lodge texts outside" })
            Check(ScenarioParser.Question(q.Split(' '), out _) != null, "the parser knows " + q);
        var report = new ScenarioReport { Name = "x" };
        report.Violations.Add("a | b");
        Check(report.ToText().Contains("Violations: 1") && report.ToText().Contains("  a | b") && ScenarioReport.Combine(new[] { report }).Contains("violations 1"), "the report lists the violations");
        Check(read("DevInspector").Contains("Written.Add(") && read("DevInspector").Contains("bool wholeMap"), "violations are collected; a text cut by the edge of a moved view is not one");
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
            Check(read(name).StartsWith("#if UNITY_EDITOR || UNITY_ENABLE_CHECKS"), name + " is for the editor and the development build only");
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

        // The buttons "Paths" and "Path names" of the dev panel: their own switches (not the grid), not saved, the panel still fits the screen with them, every scenario starts with both off.
        string view = read("DevView"), grid = read("DevGrid"), village = read("VillageUI"), host = read("ScenarioHost");
        Check(panel.Contains("\"Paths: \"") && panel.Contains("\"Path names: \"") && panel.Contains("DevView.PathsShown = !DevView.PathsShown") && panel.Contains("DevView.PathNamesShown = !DevView.PathNamesShown"), "the panel has the buttons Paths and Path names");
        Check(!panel.Contains("PlayerPrefs.SetInt(\"Paths") && !save.Contains("PathsShown") && !save.Contains("PathNamesShown") && !panel.Contains("Key = \"paths"), "the state of the path buttons is not saved");
        Check(grid.Contains("if (!DevView.PathsShown ||") && !grid.Contains("if (!Shown || SmoothWorld.Instance == null || !VillageVisuals.HasLodgeDoor)") && village.Contains("bool on = DevView.PathsShown && lodgePanel.activeSelf"), "the lines of the paths follow Paths, on the map and on the Great Lodge screen, not the grid");
        Check(view.Contains("public static bool PathsShown;") && view.Contains("public static bool PathNamesShown;") && driver.Contains("DevView.PathsShown = false; DevView.PathNamesShown = false;"), "every scenario starts with the paths off");
        Check(host.Contains("case \"paths shown\"") && host.Contains("case \"paths on\"") && host.Contains("case \"pathnames on\""), "the scenarios can switch and ask for the paths");
        Check(driver.Contains("no walk of a map beaver used the NavMap reserve during the run") && driver.Contains("BeaverWalk.DevFallbackWays == 0") && read("BeaverWalk").Contains("Way(from, to, fromHouse, true)") && read("BeaverWalk").Contains("if (count)"),
              "a run fails when a map walk used the NavMap reserve; only real walks are counted, not the checks");
        int panelButtons = System.Text.RegularExpressions.Regex.Matches(panel, @"\bAdd\(back, ").Count;
        Check(panelButtons >= 15, "the panel has its buttons: " + panelButtons);
        foreach (var (w, h) in new[] { (1920, 1080), (1280, 720), (2400, 1080), (960, 540), (2778, 1284) })
        {
            float scale = (float)Math.Sqrt(w / 1920.0 * (h / 1080.0)), cw = w / scale, ch = h / scale;
            int columns = DevPanelLayout.Columns(panelButtons, cw, ch);
            Check(DevPanelLayout.Fits(panelButtons, columns, cw, ch), "the dev panel with its " + panelButtons + " buttons fits " + w + "x" + h);
        }
    }
}
