#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// Runs scenario files (Tools/Scenarios/*.txt) one step at a time without stopping the game. A run uses its own
    /// save folder; the player's save is not touched, and the game goes back to it at the end. Development tools only.
    /// </summary>
    public class ScenarioDriver : MonoBehaviour
    {
        /// <summary>The short text of the run: "Scenario: name, step 3/12". Empty when nothing runs.</summary>
        public string Status { get; private set; } = "";
        public bool Running { get; private set; }
        /// <summary>The plaque after a run: its words, until the person presses OK (null = none).</summary>
        public string DoneTitle { get; private set; }
        public string DoneReport { get; private set; }
        public int DoneFail { get; private set; }
        public void DismissDone() { DoneTitle = null; DoneReport = null; }

        bool restartWanted;
        string pictures;
        int pictureNumber;
        ScenarioHost host;

        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools"));
        public static string Folder => Path.Combine(Root, "Scenarios");
        public static string ReportsFolder => Path.Combine(Root, "ScenarioReports");
        static string SaveFolder => Path.Combine(Application.persistentDataPath, "scenario_save");

        /// <summary>The names of the scenario files, in order.</summary>
        public static List<string> Names()
        {
            if (!Directory.Exists(Folder)) return new List<string>();
            return Directory.GetFiles(Folder, "*.txt").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.Ordinal).ToList();
        }

        public void Run(IList<string> names)
        {
            if (Running || names.Count == 0) return;
            StartCoroutine(RunThem(names.ToList()));
        }

        // ---- what the host asks for ----

        public void ResetSave()
        {
            SaveFile.DeleteAll(SaveFolder);
            restartWanted = true;
        }

        public void RestartSession(bool save)
        {
            if (save) FindAnyObjectByType<SaveSystem>()?.SaveNow();
            restartWanted = true;
        }

        /// <summary>Puts a saved game of Tools/Scenarios/saves into the save folder of the run (read the way the game reads it).</summary>
        public string InstallSave(string name)
        {
            string path = Path.Combine(Folder, "saves", name + ".json");
            if (!File.Exists(path)) return "no file " + path;
            if (!SaveCodec.TryParse(File.ReadAllText(path), out SaveData data, out string error)) return "the game cannot read it: " + error;
            SaveFile.DeleteAll(SaveFolder);
            SaveFile.Write(SaveFolder, data);
            restartWanted = true;
            return null;
        }

        string hiPicture; // the double size picture that waits for the next frame

        /// <summary>"measure lodge ...": what to measure in the next frame (null = nothing).</summary>
        public string MeasureWanted;
        /// <summary>"allow violations": this scenario makes mistakes on purpose, so its violations are not a failure.</summary>
        public bool ViolationsAllowed;
        readonly Dictionary<string, double> measures = new Dictionary<string, double>();

        /// <summary>A measured difference to the source file, in percent (absolute value), as text; or a note that it was not measured.</summary>
        public string Measured(string key) => measures.TryGetValue(key, out double v) ? Math.Abs(v).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "not measured";

        static double Light(Color32 c) => (0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b) / 255.0;

        // The mean brightness of a picture on the screen and of its file (the same pixels: the visible part, the opaque ones only if asked), as 0..1.
        bool Compare(Texture2D screen, Image image, string file, bool opaqueOnly, out double onScreen, out double inFile)
        {
            onScreen = inFile = 0.0;
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", file));
            if (!File.Exists(path)) return false;
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                source.LoadImage(File.ReadAllBytes(path));
                Color32[] pixels = source.GetPixels32(), shown = screen.GetPixels32();
                int sw = source.width, sh = source.height, cx = 0, cy = 0, cw = sw, ch = sh;
                if (opaqueOnly)
                {
                    var alpha = new byte[pixels.Length];
                    for (int i = 0; i < pixels.Length; i++) alpha[i] = pixels[i].a;
                    if (!SpriteCuts.TryBox(alpha, sw, sh, 0, sw, 40, out PixelBox box)) return false;
                    cx = box.X; cy = box.Y; cw = box.Width; ch = box.Height;
                }
                var corners = new Vector3[4];
                image.rectTransform.GetWorldCorners(corners);
                float x0 = corners[0].x, y0 = corners[0].y, x1 = corners[2].x, y1 = corners[2].y;
                double sumScreen = 0.0, sumFile = 0.0;
                int n = 0;
                for (float y = y0 + 2f; y < y1 - 2f; y += 4f)
                    for (float x = x0 + 2f; x < x1 - 2f; x += 4f)
                    {
                        int px = Mathf.RoundToInt(x), py = Mathf.RoundToInt(y);
                        if (px < 0 || py < 0 || px >= screen.width || py >= screen.height) continue;
                        int fx = Mathf.Clamp(cx + Mathf.FloorToInt((x - x0) / (x1 - x0) * cw), 0, sw - 1), fy = Mathf.Clamp(cy + Mathf.FloorToInt((y - y0) / (y1 - y0) * ch), 0, sh - 1);
                        Color32 f = pixels[fy * sw + fx];
                        if (opaqueOnly && f.a < 240) continue;
                        sumScreen += Light(shown[py * screen.width + px]);
                        sumFile += Light(f);
                        n++;
                    }
                if (n == 0) return false;
                onScreen = sumScreen / n;
                inFile = sumFile / n;
                return true;
            }
            finally { Destroy(source); }
        }

        // "measure lodge background | locked | open | burrow": a frame with only that picture on the Great Lodge screen, its brightness against its file.
        IEnumerator Measure(string what)
        {
            var screenUi = FindAnyObjectByType<VillageUI>();
            if (screenUi == null || !screenUi.DevLodgeOpen) yield break;
            Image image;
            string file;
            switch (what)
            {
                case "background": image = screenUi.DevBackground; file = "great_lodge_bg.png"; break;
                case "burrow": image = screenUi.DevBurrow(0); file = "burrow_1.png"; break;
                default: image = screenUi.DevBuilding(0); file = "academy.png"; break;
            }
            if (image == null) yield break;
            DevView.DevButtonsHidden = true; // the Great Lodge screen stays: DevIsolate switches off its signs, texts and buttons, but not the picture measured
            screenUi.DevIsolate(true, image);
            yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D screen = ScreenCapture.CaptureScreenshotAsTexture();
            if (Compare(screen, image, file, what != "background", out double onScreen, out double inFile))
            {
                if (what == "open") measures["building"] = (onScreen - inFile) / Math.Max(0.001, inFile) * 100.0;
                else if (what == "background" || what == "burrow") measures[what] = (onScreen - inFile) / Math.Max(0.001, inFile) * 100.0;
                lastMeasure += what + ": on screen " + onScreen.ToString("0.000") + ", file " + inFile.ToString("0.000") + "; ";
            }
            Destroy(screen);
            screenUi.DevIsolate(false, null);
            DevView.DevButtonsHidden = false;
            yield return null;
        }

        string lastMeasure = "";

        void CaptureHi()
        {
            Texture2D big = ScreenCapture.CaptureScreenshotAsTexture(2);
            Directory.CreateDirectory(pictures);
            File.WriteAllBytes(Path.Combine(pictures, hiPicture), big.EncodeToPNG());
            Destroy(big);
            hiPicture = null;
        }

        public string Capture(string name)
        {
            string clean = new string((name ?? "").Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_').ToArray());
            string file = (++pictureNumber).ToString("00") + "_" + clean + ".png";
            // The picture of the screen is taken as it is (the interface is seen). A picture of the whole map also comes in double size,
            // but that one is taken in the next frame with the interface hidden (RunThem), never from the same frame.
            if (clean.ToLowerInvariant().Contains("map")) hiPicture = file.Replace(".png", "_hi.png");
            Texture2D screen = ScreenCapture.CaptureScreenshotAsTexture();
            int width = Mathf.Min(1280, screen.width), height = Mathf.Max(1, Mathf.RoundToInt(screen.height * (width / (float)screen.width)));
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0);
            Graphics.Blit(screen, target);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = target;
            var small = new Texture2D(width, height, TextureFormat.RGB24, false);
            small.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            small.Apply();
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            Directory.CreateDirectory(pictures);
            byte[] png = small.EncodeToPNG();
            File.WriteAllBytes(Path.Combine(pictures, file), png);
            // A picture named cs_... is also kept in Captures/ColorSpaceCheck, "before_linear_" in the old colour space and "after_gamma_" in the new one.
            if (clean.StartsWith("cs_", StringComparison.OrdinalIgnoreCase))
            {
                string folder = Path.Combine(DevCapture.Folder, "ColorSpaceCheck");
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, (QualitySettings.activeColorSpace == ColorSpace.Linear ? "before_linear_" : "after_gamma_") + clean.Substring(3) + ".png"), png);
            }
            Destroy(screen);
            Destroy(small);
            return file;
        }

        // ---- the run ----

        IEnumerator RunThem(List<string> names)
        {
            Running = true;
            DismissDone();
            bool inBackground = Application.runInBackground;
            Application.runInBackground = true; // the run goes on when the window of Unity loses the focus
            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
            int offline = PlayerPrefs.GetInt(TimeSync.AllowOfflineKey, 0);
            var reports = new List<ScenarioReport>();
            try
            {
                FindAnyObjectByType<SaveSystem>()?.SaveNow(); // the player's save is up to date; it is not written again during the run
                PlayerPrefs.SetInt(TimeSync.AllowOfflineKey, 1);
                DevView.HideBanner = true; // a floating message never covers a sign in the pictures
                SaveFile.DeleteAll(SaveFolder);
                Directory.CreateDirectory(SaveFolder);
                SaveSystem.DevDirectory = SaveFolder;
                foreach (string name in names)
                {
                    // Every scenario starts on a new game: no save, the scene loaded again.
                    Status = "Scenario: " + name + ", new game";
                    SaveFile.DeleteAll(SaveFolder);
                    yield return Restart(false);
                    FindAnyObjectByType<DevGrid>()?.Set(false); // every scenario starts without the grid
                    DevView.PathsShown = false; DevView.PathNamesShown = false; // and without the lines of the paths
                    FindAnyObjectByType<DevInspector>()?.ShowScenarioList(false);
                    pictures = Path.Combine(ReportsFolder, stamp + "_" + name);
                    pictureNumber = 0;
                    DevView.Messages.Clear();
                    host = new ScenarioHost(this);
                    var report = new ScenarioReport { Name = name };
                    reports.Add(report);
                    List<ScenarioStep> steps;
                    try { steps = ScenarioParser.Parse(File.ReadAllText(Path.Combine(Folder, name + ".txt"))); }
                    catch (Exception e) { steps = ScenarioParser.Parse("expect \"cannot read the file\" == \"" + e.Message.Replace('"', '\'') + "\""); }
                    ScenarioParser.MarkUnknownQuestions(steps);
                    var runner = new ScenarioRunner(host);
                    VillageUI.BuildSecondsOverride = 0f; // a chamber is built at once, unless a scenario asks for the time
                    VillageUI.InstantTransitions = true; // the change to the Great Lodge takes no time in a run
                    int violationsFrom = DevInspector.Written.Count;
                    var logErrors = new List<string>();
                    Application.LogCallback listener = (text, stack, type) =>
                    {
                        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                            logErrors.Add(type + ": " + (text.IndexOf('\n') >= 0 ? text.Substring(0, text.IndexOf('\n')) : text));
                    };
                    Application.logMessageReceived += listener;
                    ViolationsAllowed = false;
                    measures.Clear();
                    for (int i = 0; i < steps.Count; i++)
                    {
                        Status = "Scenario: " + name + ", step " + (i + 1) + "/" + steps.Count;
                        yield return null;
                        yield return new WaitForEndOfFrame(); // a picture of the screen can be taken now
                        restartWanted = false;
                        if (steps[i].Kind == StepKind.Command && steps[i].Key == "wait")
                        {
                            ScenarioParser.TryParseSeconds(steps[i].Args[0], out double pause);
                            yield return new WaitForSecondsRealtime((float)Math.Min(pause, 60.0));
                            report.Results.Add(new StepResult { Step = steps[i], Ok = true });
                            continue;
                        }
                        hiPicture = null;
                        report.Results.Add(runner.Run(steps[i]));
                        if (hiPicture != null)
                        {
                            // The double size picture of the map: the next frame, without the buttons of the dev panel and the interface of the game (as after "hide ui"); both come back after it.
                            bool uiWas = DevView.UiHidden;
                            DevView.DevButtonsHidden = true;
                            DevView.UiHidden = true;
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            CaptureHi();
                            DevView.DevButtonsHidden = false;
                            DevView.UiHidden = uiWas;
                            yield return null;
                        }
                        if (MeasureWanted != null)
                        {
                            lastMeasure = "";
                            string what = MeasureWanted;
                            MeasureWanted = null;
                            yield return Measure(what);
                            report.Results[report.Results.Count - 1].Detail = lastMeasure.Length > 0 ? lastMeasure : "nothing measured";
                            if (lastMeasure.Length == 0) report.Results[report.Results.Count - 1].Ok = false;
                        }
                        if (restartWanted) yield return Restart(false); // a command that wants it has saved already
                        else { yield return null; yield return null; } // the game shows what the step did
                    }
                    VillageUI.InstantTransitions = false;
                    VillageUI.BuildSecondsOverride = -1f;
                    Application.logMessageReceived -= listener;
                    report.LogErrors.AddRange(logErrors);
                    report.Results.Add(new StepResult
                    {
                        Step = new ScenarioStep { Line = 0, Text = "no exceptions or errors in the Unity log during the run" },
                        Ok = logErrors.Count == 0,
                        Detail = logErrors.Count + (logErrors.Count > 0 ? ", the first: " + logErrors[0] : "")
                    });
                    // The reserve of the map walk (the NavMap) must never be needed: the graph of GameBalance.mapPaths has a way to every goal.
                    report.Results.Add(new StepResult
                    {
                        Step = new ScenarioStep { Line = 0, Text = "no walk of a map beaver used the NavMap reserve during the run" },
                        Ok = BeaverWalk.DevFallbackWays == 0,
                        Detail = BeaverWalk.DevFallbackWays + (BeaverWalk.DevFallbackWays > 0 ? ", the first: " + BeaverWalk.DevFallbackLog[0] : "")
                    });
                    // The violations of checks.log written during the run: any is a failure, unless the scenario said "allow violations".
                    for (int v = violationsFrom; v < DevInspector.Written.Count; v++) report.Violations.Add(DevInspector.Written[v]);
                    report.Results.Add(new StepResult
                    {
                        Step = new ScenarioStep { Line = 0, Text = "no violations in checks.log during the run" },
                        Ok = report.Violations.Count == 0 || ViolationsAllowed,
                        Detail = report.Violations.Count + (ViolationsAllowed ? " (allowed)" : "")
                    });
                    Write(pictures, report.ToText());
                }
            }
            finally
            {
                Status = "Scenario: giving your game back";
            }

            Application.runInBackground = inBackground;
            DevView.DevButtonsHidden = false;
            SaveSystem.DevDirectory = null;
            DevView.HideBanner = false;
            PlayerPrefs.SetInt(TimeSync.AllowOfflineKey, offline);
            yield return Restart(false);
            int okTotal = reports.Sum(r => r.OkCount), failTotal = reports.Sum(r => r.FailCount);
            string finished = ScenarioFinish.FinishedLine(DateTime.Now);
            string reportFolder = reports.Count > 1 ? Path.Combine(ReportsFolder, stamp + "_ALL") : pictures;
            if (reports.Count > 1) Write(reportFolder, ScenarioReport.Combine(reports) + finished + "\n");
            else if (reports.Count == 1) Write(pictures, reports[0].ToText() + finished + "\n");
            Status = "Scenario: done, " + okTotal + " OK, " + failTotal + " FAIL. Reports: Tools/ScenarioReports";
            DoneTitle = ScenarioFinish.Title(okTotal, failTotal);
            DoneReport = ScenarioFinish.ReportLine(Path.GetFullPath(reportFolder ?? ReportsFolder));
            DoneFail = failTotal;
            Running = false;
            yield return new WaitForSeconds(8f);
            if (!Running && Status.StartsWith("Scenario: done")) Status = "";
        }

        static void Write(string folder, string text)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "report.txt"), text);
        }

        // The game is loaded again from its save, as if it had been started anew.
        IEnumerator Restart(bool saveFirst)
        {
            // Never a save here: it would write the old game over "reset save" and "install save".
            SaveSystem.DevFrozen = true; // nothing writes the save while the old game is going away
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            yield return null;
            float waited = 0f;
            while (waited < 90f && (Connection.Stopped || FindAnyObjectByType<VillageUI>() == null || FindAnyObjectByType<VillageVisuals>() == null))
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            SaveSystem.DevFrozen = false;
            for (int i = 0; i < 30; i++) yield return null; // the signs and the windows settle
        }
    }
}
#endif
