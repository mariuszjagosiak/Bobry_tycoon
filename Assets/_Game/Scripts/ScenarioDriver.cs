#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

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

        public string Capture(string name)
        {
            string clean = new string((name ?? "").Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_').ToArray());
            string file = (++pictureNumber).ToString("00") + "_" + clean + ".png";
            bool map = clean.ToLowerInvariant().Contains("map"); // pictures of the whole map also come in double size
            if (map)
            {
                Texture2D big = ScreenCapture.CaptureScreenshotAsTexture(2);
                Directory.CreateDirectory(pictures);
                File.WriteAllBytes(Path.Combine(pictures, file.Replace(".png", "_hi.png")), big.EncodeToPNG());
                Destroy(big);
            }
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
            File.WriteAllBytes(Path.Combine(pictures, file), small.EncodeToPNG());
            Destroy(screen);
            Destroy(small);
            return file;
        }

        // ---- the run ----

        IEnumerator RunThem(List<string> names)
        {
            Running = true;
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
                        report.Results.Add(runner.Run(steps[i]));
                        if (restartWanted) yield return Restart(false); // a command that wants it has saved already
                        else { yield return null; yield return null; } // the game shows what the step did
                    }
                    Write(pictures, report.ToText());
                }
            }
            finally
            {
                Status = "Scenario: giving your game back";
            }

            SaveSystem.DevDirectory = null;
            DevView.HideBanner = false;
            PlayerPrefs.SetInt(TimeSync.AllowOfflineKey, offline);
            yield return Restart(false);
            if (reports.Count > 1) Write(Path.Combine(ReportsFolder, stamp + "_ALL"), ScenarioReport.Combine(reports));
            Status = "Scenario: done, " + reports.Sum(r => r.OkCount) + " OK, " + reports.Sum(r => r.FailCount) + " FAIL. Reports: Tools/ScenarioReports";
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
