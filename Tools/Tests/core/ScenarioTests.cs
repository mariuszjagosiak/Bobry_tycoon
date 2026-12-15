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

        // The gap between the content and the Close button: at least 3 percent of the window.
        Func<float, float, float, float, float> gap = WindowGaps.Gap;
        Check(gap(WindowGaps.OrdersHeight, WindowGaps.CardY - WindowGaps.CardHeight * 0.5f, WindowGaps.OrdersCloseY, WindowGaps.OrdersCloseHeight) >= 0.03f, "Orders: gap under the cards");
        Check(gap(WindowGaps.MarketHeight, WindowGaps.MarketPreviewBottom, WindowGaps.MarketButtonsY, WindowGaps.MarketButtonsHeight) >= 0.03f, "Market: gap");
        Check(gap(WindowGaps.StorageHeight, WindowGaps.StorageHintBottom, WindowGaps.StorageCloseY, WindowGaps.StorageCloseHeight) >= 0.03f, "Storage: gap");
        Check(gap(WindowGaps.PlotHeight, WindowGaps.PlotStatusBottom, WindowGaps.PlotButtonsY, WindowGaps.PlotButtonsHeight) >= 0.03f, "Plot window: gap");
        Check(gap(WindowGaps.QuestHeight, WindowGaps.QuestListBottom, WindowGaps.QuestCloseY, WindowGaps.QuestCloseHeight) >= 0.03f, "Quests: gap");
        Check(gap(WindowGaps.LodgeHeight, WindowGaps.LodgeListBottom, WindowGaps.LodgeCloseY, WindowGaps.LodgeCloseHeight) >= 0.03f, "Great Lodge: gap");
        Check(WindowGaps.OrdersCloseY - WindowGaps.OrdersCloseHeight * 0.5f > -WindowGaps.OrdersHeight * 0.5f + 20f
              && WindowGaps.QuestCloseY - WindowGaps.QuestCloseHeight * 0.5f > -WindowGaps.QuestHeight * 0.5f + 20f, "the button stays inside the window");
        Check(read2("ProgressUI").Contains("WindowGaps.OrdersCloseY") && read2("MarketUI").Contains("WindowGaps.MarketButtonsY") && read2("VillageUI").Contains("WindowGaps.PlotButtonsY")
              && read2("VillageUI").Contains("WindowGaps.QuestCloseY"), "the windows use the places that are tested");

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
        Check(panel.Contains("new Vector2(0f, -14f), TextAnchor.MiddleCenter, true); // top middle"), "the line of the scenario is at the top middle");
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
        string s04 = File.ReadAllText(Path.Combine(Folder(root), "S04_regression_core.txt"));
        Check(s04.Contains("bridge 1 phase == Building") && !s04.Contains("beavers walking"), "S04: the state of the building, not the walking");
        var steps = ScenarioParser.Parse("grid on\ngrid off\nshow scenarios\nhide scenarios\nmark resources\nexpect gained clay == 4");
        Check(steps.All(s => s.Kind != StepKind.Unknown), "the new commands are understood");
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
                            "S06_regression_market_storage_orders", "S07_regression_save_migration" };
        foreach (string name in wanted)
        {
            string path = Path.Combine(Folder(root), name + ".txt");
            Check(File.Exists(path), "the scenario exists: " + name);
            if (!File.Exists(path)) continue;
            List<ScenarioStep> steps = ScenarioParser.Parse(File.ReadAllText(path));
            Check(steps.Count >= 8, name + " has steps");
            Check(steps.All(s => s.Kind != StepKind.Unknown), name + ": every line can be understood " + string.Join("; ", steps.Where(s => s.Kind == StepKind.Unknown).Select(s => s.Line + " " + s.Error)));
            Check(steps.Any(s => s.Key == "screenshot") && steps.Any(s => s.Kind == StepKind.Expect), name + " takes pictures and expects things");
            foreach (ScenarioStep s in steps.Where(s => s.Kind == StepKind.Expect || s.Kind == StepKind.Remember))
            {
                string query = string.Join(" ", s.Query).ToLowerInvariant();
                Check(ScenarioParser.Questions.Any(q => query == q || query.StartsWith(q + " ")), name + " line " + s.Line + ": a question the game answers: " + query);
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
