#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// Development only: watches the running game for movement and picture mistakes (written to
    /// Captures/checks.log) and shows the small panel of the dev tools. Creates itself at Play.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class DevInspector : MonoBehaviour
    {
        /// <summary>Every violation written to checks.log since the game started (scenario reports list the ones of their run).</summary>
        public static readonly List<string> Written = new List<string>();

        struct Picture
        {
            public BeaverState State;
            public int Direction;
            public float Feet, Height;
        }

        readonly ViolationLog log = new ViolationLog();
        readonly StringBuilder pending = new StringBuilder();
        readonly Dictionary<BeaverSpriteAnimator, Picture> last = new Dictionary<BeaverSpriteAnimator, Picture>();
        readonly Dictionary<int, Picture> walking = new Dictionary<int, Picture>(); // the last walking picture of each direction
        readonly Dictionary<Sprite, Vector2> visible = new Dictionary<Sprite, Vector2>(); // bottom and top, units from the pivot
        readonly Dictionary<Texture2D, Color32[]> pixels = new Dictionary<Texture2D, Color32[]>();

        DevCapture capture;
        DevGrid grid;
        GameObject panel;
        TMP_Text counter, offlineLabel, noInternetLabel, noAdLabel;
        float nextSlow;
        ScenarioDriver driver;
        CameraPanner panner;
        // A view that shows the whole map (a big screen) may cut texts at its edge; only that view has to show every text whole.
        bool wideView;
        TMP_Text scenarioStatus, hideLabel;
        readonly List<CanvasGroup> devButtons = new List<CanvasGroup>(); // hidden for the pictures of the whole map
        GameObject plaque;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var go = new GameObject("DevTools");
            DontDestroyOnLoad(go); // the scenarios load the game again
            go.AddComponent<DevInspector>();
        }

        void Start()
        {
            capture = gameObject.AddComponent<DevCapture>();
            grid = gameObject.AddComponent<DevGrid>();
            driver = gameObject.AddComponent<ScenarioDriver>();
            BuildPanel();
        }

        void BuildPanel()
        {
            UiKit.EnsureEventSystem();
            Transform canvas = UiKit.MakeCanvas("DevCanvas", transform, 3100);
            panel = canvas.gameObject;
            var right = new Vector2(1f, 0.5f);
            RectTransform back = UiKit.MakeImage("DevPanel", canvas, new Color(0f, 0f, 0f, 0.55f), new Vector2(DevPanelLayout.Width(2), 600f), right, new Vector2(-10f, 0f), true);
            var top = new Vector2(0.5f, 1f);
            Add(back, "Record (F9)", () => capture.Record(false));
            Add(back, "Zoom record (F10)", () => capture.Record(true));
            Add(back, "Open captures folder", OpenFolder);
            Add(back, "+500 each resource", GiveResources);
            Add(back, "+1 level up", LevelUp);
            Add(back, "+1 hour", () => GameClock.Clock.DevShift(3600.0));
            Add(back, "Open save folder", OpenSaveFolder);
            offlineLabel = Add(back, "", () => Toggle(TimeSync.AllowOfflineKey));
            noInternetLabel = Add(back, "", () => Toggle(TimeSync.NoInternetKey));
            Add(back, "New day (dev)", () => GameClock.Clock.DevNewDay());
            noAdLabel = Add(back, "", () => Toggle(FakeRewardedAds.SimulateNoAdKey));
            Add(back, "Grid (F8)", () => grid.Toggle());
            pathsLabel = Add(back, "", () => DevView.PathsShown = !DevView.PathsShown);
            pathNamesLabel = Add(back, "", () => DevView.PathNamesShown = !DevView.PathNamesShown);
            Add(back, "+5 beavers", () => { var trips = FindAnyObjectByType<TripManager>(); if (trips != null) trips.DevAddBeavers(5); });
            foresterLabel = Add(back, "", () => { var nursery = FindAnyObjectByType<ForesterManager>(); if (nursery != null) nursery.DevNextForester(); });
            counter = UiKit.MakeText("Violations", back, "", 22, Color.white, new Vector2(300f, DevPanelLayout.CounterHeight), top, Vector2.zero, TextAnchor.MiddleCenter);
            LayoutPanel(back);
            BuildScenarios(back, canvas);
            ShowToggles();

            // The small button in the corner folds the whole panel away.
            var corner = new Vector2(1f, 1f);
            Button fold = UiKit.MakeButton("DevButton", canvas, "Dev", ButtonSkin.Brown, new Vector2(90f, 56f), corner, new Vector2(-10f, -10f), 24, out _);
            fold.onClick.AddListener(() =>
            {
                PlayerPrefs.SetInt(DevFold.Key, DevFold.Toggle(PlayerPrefs.GetInt(DevFold.Key, 0)));
                Fold(back.gameObject);
            });
            Fold(back.gameObject);
            devButtons.Add(Fade(fold.gameObject));
            devButtons.Add(Fade(back.gameObject));

            // Beside "Dev", so it can be reached with the panel folded.
            DevView.UiHidden = false;
            Button hide = UiKit.MakeButton("HideUiButton", canvas, "Hide UI", ButtonSkin.Brown, new Vector2(150f, 56f), corner,
                                           new Vector2(-108f, -10f), 24, out hideLabel);
            hide.onClick.AddListener(() =>
            {
                DevView.UiHidden = !DevView.UiHidden;
                hideLabel.text = DevView.UiHidden ? "Show UI" : "Hide UI";
            });
            devButtons.Add(Fade(hide.gameObject));
        }

        static CanvasGroup Fade(GameObject go) => go.AddComponent<CanvasGroup>();

        // The plaque at the end of a run: green without a FAIL, red with one; it stays until OK is pressed.
        void ShowPlaque(Transform canvas)
        {
            float[] c = ScenarioFinish.Color(driver.DoneFail);
            RectTransform box = UiKit.MakeImage("ScenarioDone", canvas, new Color(c[0], c[1], c[2], 0.97f), new Vector2(900f, 300f), new Vector2(0.5f, 0.5f), Vector2.zero, true);
            plaque = box.gameObject;
            UiKit.MakeText("DoneTitle", box, driver.DoneTitle, 44, Color.white, new Vector2(860f, 70f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), TextAnchor.MiddleCenter, true);
            TMP_Text report = UiKit.MakeText("DoneReport", box, driver.DoneReport, 24, Color.white, new Vector2(860f, 90f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), TextAnchor.UpperCenter);
            UiKit.Shrink(report, 16f);
            Button ok = UiKit.MakeButton("DoneOk", box, "OK", ButtonSkin.Brown, new Vector2(200f, 64f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), 30, out _);
            ok.onClick.AddListener(() => driver.DismissDone());
        }

        // The list of the scenario files: folded, opened with "Scenarios", folded again when a run starts.
        GameObject scenarioList;

        void BuildScenarios(RectTransform back, Transform canvas)
        {
            List<string> names = ScenarioDriver.Names();
            var corner = new Vector2(1f, 1f);
            float height = 14f + (names.Count + 1) * 50f;
            RectTransform list = UiKit.MakeImage("ScenarioPanel", canvas, new Color(0f, 0f, 0f, 0.7f), new Vector2(210f, Mathf.Max(80f, height)), corner,
                                                 new Vector2(-322f - (panelWidth - 300f), -76f), true);
            scenarioList = list.gameObject;
            if (names.Count == 0)
                UiKit.MakeText("NoScenarios", list, "No files in Tools/Scenarios", 18, Color.white, new Vector2(200f, 60f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), TextAnchor.MiddleCenter);
            else
            {
                AddRun(list, "Run all", -8f, names);
                for (int i = 0; i < names.Count; i++) AddRun(list, ShortName(names[i]), -58f - i * 50f, new List<string> { names[i] });
            }
            scenarioList.SetActive(false);
            Button open = UiKit.MakeButton("ScenariosButton", canvas, "Scenarios", ButtonSkin.Brown, new Vector2(140f, 56f), corner,
                                           new Vector2(-266f, -10f), 22, out TMP_Text openLabel);
            openLabel.textWrappingMode = TextWrappingModes.NoWrap;
            open.onClick.AddListener(() => scenarioList.SetActive(!scenarioList.activeSelf && !driver.Running));
            devButtons.Add(Fade(open.gameObject));
            devButtons.Add(Fade(scenarioList));
            scenarioStatus = UiKit.MakeText("ScenarioStatus", canvas, "", 24, new Color(1f, 0.93f, 0.4f), new Vector2(700f, 34f), new Vector2(0f, 0f),
                                            new Vector2(10f, 4f), TextAnchor.MiddleLeft, true); // bottom left, under every window and its ribbon
            scenarioStatus.textWrappingMode = TextWrappingModes.NoWrap;
            scenarioStatus.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.Shrink(scenarioStatus, 16f);
        }

        // One line, never wrapped: the long name of the scenario is cut to its short name ("S05 plots").
        static string ShortStatus(string status) =>
            System.Text.RegularExpressions.Regex.Replace(status ?? "", "^Scenario: ([^,]+),", m => "Scenario: " + ShortName(m.Groups[1].Value) + ",");

        /// <summary>The scenario list opened or folded (by a scenario that shows it).</summary>
        public void ShowScenarioList(bool open)
        {
            if (scenarioList != null) scenarioList.SetActive(open);
        }

        // "S05_regression_plots_and_lodge" -> "S05 plots"
        static string ShortName(string name)
        {
            string[] parts = name.Split('_');
            string word = parts.Length > 2 && parts[1] == "regression" ? parts[2] : parts.Length > 1 ? parts[1] : "";
            return (parts[0] + " " + word).Trim();
        }

        void AddRun(Transform list, string label, float y, List<string> names)
        {
            Button button = UiKit.MakeButton(label, list, label, ButtonSkin.Green, new Vector2(194f, 44f), new Vector2(0.5f, 1f), new Vector2(0f, y), 20, out TMP_Text text);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            button.onClick.AddListener(() =>
            {
                if (driver.Running) return;
                scenarioList.SetActive(false);
                driver.Run(names);
            });
        }

        void Fold(GameObject back)
        {
            int stored = PlayerPrefs.GetInt(DevFold.Key, 0);
            back.SetActive(DevFold.IsOpen(stored));
            OrderLayout.RightTaken = DevFold.Taken(stored, panelWidth + DevFold.Room);
        }

        static void GiveResources()
        {
            var wallet = FindAnyObjectByType<WoodWallet>();
            if (wallet == null) return;
            wallet.Store.AddToAll(500.0);
            var save = FindAnyObjectByType<SaveSystem>();
            if (save != null) save.SaveNow();
        }

        // The normal path: levels by the xp table, the level up message, saving.
        static void LevelUp()
        {
            var progress = FindAnyObjectByType<ProgressManager>();
            if (progress != null && progress.HasBoard) progress.LevelUpDebug();
        }

        readonly List<Canvas> hiddenCanvases = new List<Canvas>();

        // Every frame: windows and banners that are built later are hidden too.
        void ApplyHideUi()
        {
            if (DevView.UiHidden)
            {
                foreach (Canvas canvas in FindObjectsByType<Canvas>())
                {
                    if (!canvas.enabled || !canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay
                        || !DevView.Hides(canvas.name)) continue;
                    canvas.enabled = false;
                    hiddenCanvases.Add(canvas);
                }
                return;
            }
            foreach (Canvas canvas in hiddenCanvases)
                if (canvas != null) canvas.enabled = true;
            hiddenCanvases.Clear();
        }

        void Toggle(string key)
        {
            PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) == 1 ? 0 : 1);
            ConnectionGate gate = Connection.Gate;
            if (gate != null)
            {
                gate.AllowOffline = PlayerPrefs.GetInt(TimeSync.AllowOfflineKey, 0) == 1;
                gate.SimulateNoInternet = PlayerPrefs.GetInt(TimeSync.NoInternetKey, 0) == 1;
                var sync = FindAnyObjectByType<TimeSync>();
                if (sync != null) sync.AskNow(); // the change shows at once
            }
            ShowToggles();
        }

        TMP_Text pathsLabel, pathNamesLabel, foresterLabel;

        void ShowToggles()
        {
            ShowPathToggles();
            noAdLabel.text = "Simulate no ad (dev): " + (PlayerPrefs.GetInt(FakeRewardedAds.SimulateNoAdKey, 0) == 1 ? "ON" : "OFF");
            offlineLabel.text = "Allow offline (dev): " + (PlayerPrefs.GetInt(TimeSync.AllowOfflineKey, 0) == 1 ? "ON" : "OFF");
            noInternetLabel.text = "Simulate no internet (dev): " + (PlayerPrefs.GetInt(TimeSync.NoInternetKey, 0) == 1 ? "ON" : "OFF");
        }

        static void OpenSaveFolder()
        {
            Directory.CreateDirectory(Application.persistentDataPath);
            Application.OpenURL(new Uri(Application.persistentDataPath).AbsoluteUri);
        }

        // The buttons of the panel in the order they are added; LayoutPanel puts them in the columns.
        readonly List<RectTransform> panelButtons = new List<RectTransform>();
        float panelWidth = DevPanelLayout.Width(DevPanelLayout.MinColumns);

        TMP_Text Add(Transform back, string label, UnityEngine.Events.UnityAction action)
        {
            var top = new Vector2(0.5f, 1f);
            Button button = UiKit.MakeButton(label, back, label, ButtonSkin.Brown, new Vector2(DevPanelLayout.ButtonWidth, DevPanelLayout.ButtonHeight), top, Vector2.zero, 22, out TMP_Text text);
            button.onClick.AddListener(action);
            UiKit.Shrink(text, 14f);
            panelButtons.Add(button.GetComponent<RectTransform>());
            return text;
        }

        // Equal columns, read down from the left; more buttons mean more rows, and more columns when the rows would not fit the screen.
        void LayoutPanel(RectTransform back)
        {
            float scale = CanvasScale;
            float canvasW = Screen.width / scale, canvasH = Screen.height / scale;
            int count = panelButtons.Count;
            int columns = DevPanelLayout.Columns(count, canvasW, canvasH);
            panelWidth = DevPanelLayout.Width(columns);
            back.sizeDelta = new Vector2(panelWidth, DevPanelLayout.Height(count, columns));
            for (int i = 0; i < count; i++)
            {
                DevPanelLayout.Place(i, count, columns, out float x, out float y);
                panelButtons[i].anchoredPosition = new Vector2(x, y);
            }
            RectTransform counterRect = counter.rectTransform;
            counterRect.sizeDelta = new Vector2(panelWidth - 2f * DevPanelLayout.Pad, DevPanelLayout.CounterHeight);
            counterRect.anchoredPosition = new Vector2(0f, DevPanelLayout.CounterY(count, columns));
            panelRect = back;
        }

        RectTransform panelRect;

        /// <summary>The whole Dev panel with all its buttons is on the screen, under the buttons Dev, Hide UI and Scenarios (true while it is folded away).</summary>
        public bool DevPanelInsideScreen
        {
            get
            {
                if (panelRect == null || !panelRect.gameObject.activeInHierarchy) return true;
                var c = new Vector3[4];
                panelRect.GetWorldCorners(c);
                float reserve = DevPanelLayout.EdgeReserve * CanvasScale - 1f;
                if (c[0].x < -1f || c[0].y < reserve || c[2].x > Screen.width + 1f || c[2].y > Screen.height - reserve) return false;
                foreach (RectTransform button in panelButtons)
                {
                    var b = new Vector3[4];
                    button.GetWorldCorners(b);
                    if (b[0].x < c[0].x - 1f || b[0].y < c[0].y - 1f || b[2].x > c[2].x + 1f || b[2].y > c[2].y + 1f) return false;
                }
                return true;
            }
        }

        static void OpenFolder()
        {
            Directory.CreateDirectory(DevCapture.Folder);
            Application.OpenURL(new Uri(DevCapture.Folder).AbsoluteUri);
        }

        // The buttons Paths and Path names show their state (they are changed by the buttons and by the scenarios).
        void ShowPathToggles()
        {
            if (pathsLabel != null) pathsLabel.text = "Paths: " + (DevView.PathsShown ? "ON" : "OFF");
            if (pathNamesLabel != null) pathNamesLabel.text = "Path names: " + (DevView.PathNamesShown ? "ON" : "OFF");
        }

        // The level the nursery has; a press sets the next one: 1, 2, 3, 4, 5, then 1 again.
        void ShowForesterLevel()
        {
            if (foresterNow == null) foresterNow = FindAnyObjectByType<ForesterManager>();
            if (foresterLabel != null) foresterLabel.text = "Nursery level: " + (foresterNow != null ? foresterNow.Level : 0);
        }

        ForesterManager foresterNow;

        void LateUpdate()
        {
            if (capture == null || panel == null) return;
            ShowPathToggles();
            ShowForesterLevel();
            ApplyHideUi();
            foreach (CanvasGroup g in devButtons)
                if (g != null) { g.alpha = DevView.DevButtonsHidden ? 0f : 1f; g.blocksRaycasts = !DevView.DevButtonsHidden; }
            if (driver != null && driver.DoneTitle != null && plaque == null) ShowPlaque(panel.transform);
            if ((driver == null || driver.DoneTitle == null) && plaque != null) { Destroy(plaque); plaque = null; }
            if (scenarioStatus != null) scenarioStatus.text = driver != null ? ShortStatus(driver.Status) : "";

            if (hideLabel != null) hideLabel.text = DevView.UiHidden ? "Show UI" : "Hide UI";
            // The pictures show the game as the player sees it.
            panel.SetActive(!(capture.Busy && capture.Status == "REC"));
            counter.text = "Violations (60 s): " + log.Recent(Time.unscaledTime) + "\n" + capture.Status;

            SmoothWorld world = SmoothWorld.Instance;
            Camera cam = Camera.main;
            if (world == null || cam == null) return;
            VisualCheckSettings settings = world.Config.checks;
            if (panner == null) panner = FindAnyObjectByType<CameraPanner>();
            wideView = panner != null && panner.Zoom < world.Config.minZoom - 0.001f;

            CheckAnimals(world, cam, settings);
            CheckBeavers(world, cam, settings);
            if (Time.unscaledTime < nextSlow) return;
            nextSlow = Time.unscaledTime + 1f;
            CheckBridges(world, cam, settings);
            CheckTrees(world, cam, settings);
            if (!wideView) CheckTexts(world, cam); // far out (the whole-map view) the scenario asks "far small texts" instead
            Flush();
        }

        void Report(Camera cam, string check, string who, Vector3 at, string problem, double interval, string key = null)
        {
            if (problem == null) return;
            if (!log.Add(check + " " + (key ?? who), Time.unscaledTime, interval)) return;
            Vector3 s = cam.WorldToScreenPoint(at);
            int from = pending.Length;
            pending.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append(" | ").Append(check).Append(" | ").Append(who)
                   .Append(" | ").Append(problem)
                   .AppendFormat(CultureInfo.InvariantCulture, " | world ({0:0.00}, {1:0.00}) screen ({2:0}, {3:0})\n", at.x, at.y, s.x, s.y);
            Written.Add(pending.ToString(from, pending.Length - from).TrimEnd('\n'));
        }

        void Flush()
        {
            if (pending.Length == 0) return;
            try
            {
                Directory.CreateDirectory(DevCapture.Folder);
                File.AppendAllText(Path.Combine(DevCapture.Folder, "checks.log"), pending.ToString());
            }
            catch (Exception e)
            {
                Debug.LogWarning("Checks: could not write checks.log: " + e.Message);
            }
            pending.Clear();
        }

        void OnDestroy() => Flush();

        readonly List<SpriteRenderer> fading = new List<SpriteRenderer>();

        void OnEnable() => BridgeAnimals.DevEdge += OnAnimalEdge;
        void OnDisable() => BridgeAnimals.DevEdge -= OnAnimalEdge;

        void OnAnimalEdge(SpriteRenderer animal, string what) => CheckUnseen(Camera.main, animal, what);

        void CheckUnseen(Camera cam, SpriteRenderer animal, string what)
        {
            if (wideView || cam == null || animal == null || animal.sprite == null) return;
            Report(cam, "a animal edge", animal.transform.parent.name, animal.transform.position,
                   DevChecks.AnimalInView(OnScreen(cam, animal.bounds), new ScreenBox(0f, 0f, Screen.width, Screen.height), what), 0.0);
        }

        // a) every frame, every animal
        void CheckAnimals(SmoothWorld world, Camera cam, VisualCheckSettings settings)
        {
            fading.Clear();
            foreach (BridgeAnimals walkers in FindObjectsByType<BridgeAnimals>()) walkers.DevFading(fading);
            foreach (SpriteRenderer animal in fading) CheckUnseen(cam, animal, "fades");

            WorldConfig config = world.Config;
            foreach (BridgeVisuals bridge in BridgeVisuals.DevAll)
            {
                BridgeSpot spot = bridge.DevSpot;
                foreach (Transform animal in bridge.DevAnimals())
                {
                    Vector3 feet = animal.position;
                    float x = feet.x - spot.CenterX;
                    float surface = spot.CenterY + bridge.DeckAbove(0.5f + x / spot.Width)
                                    + x * Mathf.Tan(spot.Tilt * Mathf.Deg2Rad) - config.animals.feetDrop;
                    Report(cam, "a animal", "bridge " + (bridge.DevBridge.Index + 1), feet,
                           DevChecks.AnimalFeet(feet.x, feet.y, spot.Left, spot.Right, surface,
                                                PictureUnder(bridge.DevPicture, feet, settings.animalFeetTolerance, config.animals.feetDrop),
                                                world.BankX(false, feet.y), world.BankX(true, feet.y), settings.animalFeetTolerance), 0.0);
                }
            }
        }

        // Is there a solid part of the bridge picture at the feet (from a little under them to a little over)?
        bool PictureUnder(SpriteRenderer picture, Vector3 feet, float tolerance, float drop)
        {
            if (picture == null || !picture.enabled || picture.sprite == null) return false;
            Sprite sprite = picture.sprite;
            Color32[] all = Pixels(sprite.texture);
            if (all == null) return true; // cannot be looked at
            for (float dy = -tolerance; dy <= tolerance + drop; dy += 0.01f)
            {
                Vector3 local = picture.transform.InverseTransformPoint(feet + new Vector3(0f, dy, 0f));
                int x = (int)(sprite.rect.x + sprite.pivot.x + local.x * sprite.pixelsPerUnit);
                int y = (int)(sprite.rect.y + sprite.pivot.y + local.y * sprite.pixelsPerUnit);
                if (x < sprite.rect.x || x >= sprite.rect.xMax || y < sprite.rect.y || y >= sprite.rect.yMax) continue;
                if (all[y * sprite.texture.width + x].a >= 128) return true;
            }
            return false;
        }

        Color32[] Pixels(Texture2D texture)
        {
            if (!pixels.TryGetValue(texture, out Color32[] all))
                pixels[texture] = all = texture.isReadable ? texture.GetPixels32() : null;
            return all;
        }

        // b) and c) every frame, every beaver that can be seen
        void CheckBeavers(SmoothWorld world, Camera cam, VisualCheckSettings settings)
        {
            foreach (BeaverSpriteAnimator beaver in FindObjectsByType<BeaverSpriteAnimator>())
            {
                if (!beaver.DevVisible)
                {
                    last.Remove(beaver);
                    continue;
                }
                Vector3 feet = beaver.transform.position;
                string who = beaver.transform.parent != null ? beaver.transform.parent.name : beaver.name;
                if (world.Nav == null)
                    Report(cam, "b beaver", who, feet,
                           DevChecks.BeaverFeet(feet.x, world.BankX(false, feet.y), world.BankX(true, feet.y), settings.beaverWaterTolerance), 1.0);
                else
                {
                    NavPoint p = world.ToMap(feet);
                    Report(cam, "b beaver", who, feet, VillageVisuals.DevOnLodgeDoorWay(feet) ? null : world.Nav.Trouble(p.X, p.Y), 0.0);
                }

                Vector2 seen = Visible(beaver.DevSprite);
                if (seen.y <= seen.x) continue;
                var now = new Picture
                {
                    State = beaver.DevState,
                    Direction = beaver.DevDirection,
                    Feet = beaver.DevLift + seen.x,
                    Height = seen.y - seen.x
                };
                if (last.TryGetValue(beaver, out Picture before) && before.Direction == now.Direction)
                {
                    bool chop = before.State == BeaverState.Chop || now.State == BeaverState.Chop; // the axe goes up
                    Report(cam, "c animation", who + " " + now.State, feet,
                           DevChecks.FrameJump(before.Feet, now.Feet, before.Height, now.Height,
                                               settings.footJumpThreshold, chop ? 0f : settings.heightJumpThreshold), 1.0);
                }
                last[beaver] = now;

                if (now.State != BeaverState.Walk && now.State != BeaverState.Carry) continue;
                // Walking and carrying are two sets of pictures: compared also from one beaver to the next.
                if (walking.TryGetValue(now.Direction, out Picture other) && other.State != now.State)
                    Report(cam, "c animation", "walk and carry", feet,
                           DevChecks.FrameJump(other.Feet, now.Feet, other.Height, now.Height,
                                               settings.footJumpThreshold, settings.heightJumpThreshold), 10.0);
                walking[now.Direction] = now;
            }
        }

        // The lowest and highest solid row of a picture, in units from its pivot.
        Vector2 Visible(Sprite sprite)
        {
            if (sprite == null) return Vector2.zero;
            if (visible.TryGetValue(sprite, out Vector2 found)) return found;
            Color32[] all = Pixels(sprite.texture);
            Rect r = sprite.rect;
            int bottom = -1, top = -1;
            for (int y = (int)r.y; all != null && y < (int)r.yMax; y++)
            {
                for (int x = (int)r.x; x < (int)r.xMax; x++)
                {
                    if (all[y * sprite.texture.width + x].a < 128) continue;
                    if (bottom < 0) bottom = y;
                    top = y + 1;
                    break;
                }
            }
            found = bottom < 0 ? Vector2.zero
                : new Vector2((bottom - r.y - sprite.pivot.y) / sprite.pixelsPerUnit, (top - r.y - sprite.pivot.y) / sprite.pixelsPerUnit);
            visible[sprite] = found;
            return found;
        }

        // d) the bridges
        void CheckBridges(SmoothWorld world, Camera cam, VisualCheckSettings settings)
        {
            ScreenBox counterBox = CounterBox(), panelBox = PanelBox();
            foreach (BridgeVisuals bridge in BridgeVisuals.DevAll)
            {
                SpriteRenderer picture = bridge.DevPicture;
                if (picture == null || !picture.enabled) continue;
                string who = "bridge " + (bridge.DevBridge.Index + 1);
                Bounds b = picture.bounds;
                BridgeSpot spot = bridge.DevSpot;
                Report(cam, "d bridge", who, b.center,
                       DevChecks.Bridge(b.min.x, b.max.x, world.BankX(false, spot.CenterY), world.BankX(true, spot.CenterY),
                                        picture.transform.eulerAngles.z, settings.bridgeUnevenThreshold, settings.bridgeTiltThreshold), 30.0);
                if (!wideView) Report(cam, "d bridge on screen", who, b.center, DevChecks.Covers(OnScreen(cam, b), counterBox, panelBox), 30.0);
            }
        }

        static ScreenBox OnScreen(Camera cam, Bounds b)
        {
            Vector3 min = cam.WorldToScreenPoint(b.min), max = cam.WorldToScreenPoint(b.max);
            return new ScreenBox(min.x, min.y, max.x - min.x, max.y - min.y);
        }

        static float CanvasScale => Mathf.Sqrt(Screen.width / 1920f * (Screen.height / 1080f));

        static ScreenBox PanelBox()
        {
            return ProgressUI.CornerBox(CanvasScale, false);
        }

        // Around the icons and numbers that are shown.
        static ScreenBox CounterBox()
        {
            var area = GameObject.Find("ResourceCounter");
            var box = new ScreenBox(-1f, -1f, 0f, 0f);
            if (area == null) return box;
            var corners = new Vector3[4];
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (RectTransform item in area.transform)
            {
                if (!item.gameObject.activeInHierarchy) continue;
                item.GetWorldCorners(corners);
                x0 = Mathf.Min(x0, corners[0].x);
                y0 = Mathf.Min(y0, corners[0].y);
                x1 = Mathf.Max(x1, corners[2].x);
                y1 = Mathf.Max(y1, corners[2].y);
            }
            return x1 > x0 ? new ScreenBox(x0, y0, x1 - x0, y1 - y0) : box;
        }

        // e) the trees of the forest
        void CheckTrees(SmoothWorld world, Camera cam, VisualCheckSettings settings)
        {
            float margin = world.Config.treeWaterMargin / world.Config.mapPixelsPerUnit;
            ScreenBox house = BeaverHouse.Instance != null ? Around(BeaverHouse.Instance.gameObject) : new ScreenBox();
            ForestTapArea work = FindAnyObjectByType<ForestTapArea>();
            var trees = new List<GameObject>();
            if (work != null) trees.Add(work.gameObject);
            for (int i = 0; i < world.Forest.Count; i++)
            {
                GameObject tree = GameObject.Find("ForestTree" + i);
                if (tree != null) trees.Add(tree);
            }
            foreach (GameObject tree in trees)
            {
                Vector3 trunk = tree.transform.position;
                Report(cam, "e tree", tree.name, trunk, DevChecks.Trunk(trunk.x, world.BankX(false, trunk.y), margin), 30.0);
                if (house.Width > 0f)
                    Report(cam, "e tree and house", tree.name, trunk, DevChecks.TreeOnHouse(Around(tree), house, settings.treeHouseOverlap), 30.0);
            }
        }

        // The box around the visible pictures of an object (world units).
        static ScreenBox Around(GameObject go)
        {
            bool any = false;
            var bounds = new Bounds();
            foreach (SpriteRenderer r in go.GetComponentsInChildren<SpriteRenderer>())
            {
                // smoke puffs and leaves are not the tree or the house
                if (!r.enabled || r.sprite == null || r.bounds.size.y < 0.8f) continue;
                if (!any) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
                any = true;
            }
            return any ? new ScreenBox(bounds.min.x, bounds.min.y, bounds.size.x, bounds.size.y) : new ScreenBox();
        }

        // f) the texts
        /// <summary>Scenarios: how many texts that are drawn and on the screen are smaller than the smallest size now (a text that shrinks with the map is allowed to be as much smaller as the map is, far out). It must be 0.</summary>
        public int DevSmallTexts()
        {
            SmoothWorld world = SmoothWorld.Instance;
            Camera cam = Camera.main;
            if (world == null || cam == null) return 0;
            CameraPanner zoomer = FindAnyObjectByType<CameraPanner>();
            float min = DevChecks.MinPixels(UiSkin.MinTextPixels, Screen.width, Screen.height);
            float minInWorld = DevChecks.MinWorldPixels(UiSkin.MinTextPixels, Screen.width, Screen.height);
            var screen = new ScreenBox(0f, 0f, Screen.width, Screen.height);
            int count = 0;
            foreach (TMP_Text text in FindObjectsByType<TMP_Text>())
            {
                if (!text.isActiveAndEnabled || string.IsNullOrEmpty(text.text) || text.color.a < 0.05f) continue;
                Canvas canvas = text.canvas;
                if (canvas == null || !canvas.enabled || canvas.transform.IsChildOf(transform)) continue;
                bool inWorld = canvas.renderMode == RenderMode.WorldSpace;
                Transform t = text.transform;
                Bounds b = text.textBounds;
                if (b.size.x <= 0f || b.size.y <= 0f) continue;
                Vector3 foot = t.TransformPoint(Vector3.zero), head = t.TransformPoint(new Vector3(0f, text.fontSize, 0f));
                Vector3 low = t.TransformPoint(b.min), high = t.TransformPoint(b.max);
                if (inWorld)
                {
                    foot = cam.WorldToScreenPoint(foot);
                    head = cam.WorldToScreenPoint(head);
                    low = cam.WorldToScreenPoint(low);
                    high = cam.WorldToScreenPoint(high);
                }
                if (!new ScreenBox(low.x, low.y, high.x - low.x, high.y - low.y).Overlaps(screen)) continue;
                float need = t.name.StartsWith("BridgeStatus") ? world.Config.minWorldLabelPixels - 0.5f : inWorld ? minInWorld : min;
                if (inWorld && zoomer != null && zoomer.Zoom < world.Config.minZoom - 0.001f && text.GetComponentInParent<KeepScreenSize>() == null && !t.name.StartsWith("BridgeStatus"))
                    need = Mathf.Max(world.Config.minWorldLabelPixels - 0.5f, need * Mathf.Min(1f, zoomer.Zoom / world.Config.minZoom));
                if (Mathf.Abs(head.y - foot.y) < need - 0.5f) count++;
            }
            return count;
        }

        void CheckTexts(SmoothWorld world, Camera cam)
        {
            var screen = new ScreenBox(0f, 0f, Screen.width, Screen.height);
            ScreenBox panelBox = PanelBox();
            float min = DevChecks.MinPixels(UiSkin.MinTextPixels, Screen.width, Screen.height);
            float minInWorld = DevChecks.MinWorldPixels(UiSkin.MinTextPixels, Screen.width, Screen.height);
            // A text at the edge of a view that is moved over the map is cut by the edge; that is the view, not the text. Only a view of the whole map has to show every text whole.
            CameraPanner panner = FindAnyObjectByType<CameraPanner>();
            bool wholeMap = panner == null || panner.DevWholeWorldVisible;
            foreach (TMP_Text text in FindObjectsByType<TMP_Text>())
            {
                if (!text.isActiveAndEnabled || string.IsNullOrEmpty(text.text) || text.color.a < 0.05f) continue;
                Canvas canvas = text.canvas;
                if (canvas == null || !canvas.enabled || canvas.transform.IsChildOf(transform)) continue; // also the dev grid

                bool inWorld = canvas.renderMode == RenderMode.WorldSpace;
                Transform t = text.transform;
                Bounds b = text.textBounds;
                if (b.size.x <= 0f || b.size.y <= 0f) continue;
                Vector3 low = t.TransformPoint(b.min), high = t.TransformPoint(b.max);
                Vector3 foot = t.TransformPoint(Vector3.zero), head = t.TransformPoint(new Vector3(0f, text.fontSize, 0f));
                if (inWorld)
                {
                    low = cam.WorldToScreenPoint(low);
                    high = cam.WorldToScreenPoint(high);
                    foot = cam.WorldToScreenPoint(foot);
                    head = cam.WorldToScreenPoint(head);
                }
                var box = new ScreenBox(low.x, low.y, high.x - low.x, high.y - low.y);
                // The level panel is on the canvas with order 900: everything under that order can be hidden by it.
                bool belowPanel = inWorld || canvas.rootCanvas.sortingOrder < 900;
                // The labels of the bridges get smaller with the map, down to their own smallest size.
                float need = t.name.StartsWith("BridgeStatus") ? world.Config.minWorldLabelPixels - 0.5f : inWorld ? minInWorld : min;
                string problem = DevChecks.Text(Mathf.Abs(head.y - foot.y), need, box, screen, panelBox, belowPanel);
                if (problem == null || (inWorld && !wholeMap && problem == "goes out of the screen")) continue;
                Vector3 at = inWorld ? t.position : cam.ScreenToWorldPoint(new Vector3(low.x, low.y, 10f));
                string words = text.text.Replace('\n', ' ');
                Report(cam, "f text", t.name + " \"" + (words.Length > 30 ? words.Substring(0, 30) : words) + "\"", at, problem, 30.0, text.GetEntityId().ToString());
            }
        }
    }
}
#endif
