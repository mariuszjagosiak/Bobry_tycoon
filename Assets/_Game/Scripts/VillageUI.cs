using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>The chambers the links of a requirement lead to; all are on the Great Lodge screen.</summary>
    public enum VillageScreen { Workshop, Academy }

    /// <summary>
    /// The window of a plot (what will stand there and what it needs), the Great Lodge screen with its
    /// chambers, and the Quests window with its button.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class VillageUI : MonoBehaviour
    {
        class Line
        {
            public GameObject root;
            public TMP_Text text;
            public Button link;
            public TMP_Text linkLabel;
            public VillageScreen screen;
        }

        const int Lines = (int)WindowGaps.PlotRows;
        const string Green = "#1F7A1F";

        public static bool IsOpen { get; private set; }

        VillageManager village;
        ForesterManager forester;

        GameObject plotPanel, questPanel, lodgePanel, sourcePanel, constructionPanel, foresterPanel;
        TripManager trips;
        readonly List<Image> houseImages = new List<Image>();
        readonly List<Puff> puffs = new List<Puff>();
        TMP_Text beaversText, housesText;
        RectTransform lodgeBox;
        Image lodgeBackground;
        int housesShown;
        bool quietRefresh; // the first look at the screen: what already stands appears without dust
        readonly CameraBookmark bookmark = new CameraBookmark();
        static Sprite puffSprite, shadowSprite;

        class Puff
        {
            public Image image;
            public float age;
        }
        TMP_Text sourceText;
        TMP_Text plotTitle, plotAbout, plotStatus;
        readonly List<TMP_Text> chamberNeeds = new List<TMP_Text>(); // the line of a sign that says what opens the building (empty when it is open)
        readonly List<Image> chamberSigns = new List<Image>();
        readonly List<TMP_Text> chamberNames = new List<TMP_Text>();
        readonly List<Image> chamberPlates = new List<Image>();
        readonly List<Image> chamberShadows = new List<Image>(); // the shadow of a building comes and goes with it
        Button buildButton;
        readonly List<Line> lines = new List<Line>();
        readonly List<TMP_Text> questTitles = new List<TMP_Text>();
        readonly List<TMP_Text> questTexts = new List<TMP_Text>();
        readonly List<Image> questBacks = new List<Image>();
        readonly List<Image> questLocks = new List<Image>();
        PlotDef shown;

        void Awake()
        {
            IsOpen = false; // static values can survive between Play sessions
        }

        void OnDestroy()
        {
            IsOpen = false;
        }

        public void Init(VillageManager manager, ForesterManager foresterManager)
        {
            village = manager;
            forester = foresterManager;
            UiKit.EnsureEventSystem();

            // Like the storage button: under the order panel, the window above it.
            Transform buttonCanvas = UiKit.MakeCanvas("QuestsButtonCanvas", transform, 890);
            Button button = ProgressUI.MakeHudButton("QuestsButton", buttonCanvas, Texts.Get("quests.button"), ButtonSkin.Brown);
            button.onClick.AddListener(ShowQuests);

            Transform canvas = UiKit.MakeCanvas("VillagePanelCanvas", transform, 960);
            BuildPlotPanel(canvas);
            BuildQuestPanel(canvas);
            BuildSourcePanel(canvas);
            BuildForesterPanel(canvas);
            BuildLodgePanel(canvas); // over the plot window: its links open it
            BuildConstructionPanel(canvas); // the last child of the canvas is drawn on top: over the Lodge screen, which it opens from
        }

        static GameObject Dim(string name, Transform canvas)
        {
            var center = new Vector2(0.5f, 0.5f);
            RectTransform dim = UiKit.MakeImage(name, canvas, new Color(0f, 0f, 0f, 0.65f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(dim);
            dim.gameObject.SetActive(false);
            return dim.gameObject;
        }

        static TMP_Text Text(Transform parent, string name, int size, Vector2 box, Vector2 position, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            TMP_Text text = UiKit.MakeText(name, parent, "", size, UiKit.Ink, box, new Vector2(0.5f, 0.5f), position, anchor);
            UiKit.Shrink(text, 18f);
            return text;
        }

        static Button Btn(Transform parent, string name, string label, ButtonSkin skin, Vector2 size, Vector2 position, int font, out TMP_Text text)
        {
            return UiKit.MakeButton(name, parent, label, skin, size, new Vector2(0.5f, 0.5f), position, font, out text);
        }

        // ---- the window of a plot ----

        void BuildPlotPanel(Transform canvas)
        {
            plotPanel = Dim("PlotDim", canvas);
            Transform box = UiKit.MakePicture("PlotPanel", plotPanel.transform, UiSkin.PlainWindow, new Vector2(1100f, 880f), Vector2.zero, 80f, true).transform;
            plotTitle = Text(box, "Title", 56, new Vector2(900f, WindowGaps.PlotTitleHeight), new Vector2(0f, WindowGaps.PlotTitleY));
            plotAbout = Text(box, "About", 34, new Vector2(900f, 80f), new Vector2(0f, 236f));
            for (int i = 0; i < Lines; i++)
            {
                var line = new Line();
                RectTransform row = UiKit.MakeImage("Requirement" + i, box, Color.clear, new Vector2(900f, WindowGaps.PlotRowHeight),
                                                    new Vector2(0.5f, 0.5f), new Vector2(0f, WindowGaps.PlotRowFirst - i * WindowGaps.PlotRowPitch), false);
                line.root = row.gameObject;
                line.text = Text(row, "Text", 36, new Vector2(620f, WindowGaps.PlotRowHeight), new Vector2(-130f, 0f), TextAnchor.MiddleLeft);
                line.link = Btn(row, "Link", "", ButtonSkin.Green, new Vector2(240f, WindowGaps.PlotRowHeight), new Vector2(320f, 0f), 30, out line.linkLabel);
                Line captured = line;
                line.link.onClick.AddListener(() => OpenScreen(captured.screen));
                lines.Add(line);
            }
            plotStatus = Text(box, "Status", 34, new Vector2(900f, WindowGaps.PlotStatusHeight), new Vector2(0f, WindowGaps.PlotStatusY));
            buildButton = Btn(box, "BuildButton", Texts.Get("village.build"), ButtonSkin.Green, new Vector2(340f, WindowGaps.Plot.ButtonHeight), new Vector2(-190f, WindowGaps.Plot.ButtonY), 44, out _);
            buildButton.onClick.AddListener(() =>
            {
                if (shown != null && village.TryBuild(shown.id)) Close();
            });
            Btn(box, "CloseButton", Texts.Get("common.close"), ButtonSkin.Brown, new Vector2(340f, WindowGaps.Plot.ButtonHeight), new Vector2(190f, WindowGaps.Plot.ButtonY), 44, out _)
                .onClick.AddListener(Close);
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        public Image DevBackground => lodgeBackground;
        public Image DevBuilding(int i) => i >= 0 && i < chamberPlates.Count ? chamberPlates[i] : null;
        public Image DevBurrow(int i) => i >= 0 && i < houseImages.Count ? houseImages[i] : null;

        readonly List<GameObject> isolated = new List<GameObject>();

        /// <summary>Scenarios: everything on the Great Lodge screen but one picture is switched off (on) or back on (off), to measure its colours.</summary>
        public void DevIsolate(bool on, Image keep)
        {
            if (lodgeBox == null) return;
            if (!on)
            {
                foreach (GameObject g in isolated) if (g != null) g.SetActive(true);
                isolated.Clear();
                return;
            }
            foreach (Transform child in lodgeBox)
                if (child.gameObject.activeSelf && child.gameObject != keep.gameObject) { child.gameObject.SetActive(false); isolated.Add(child.gameObject); }
        }

        /// <summary>
        /// Scenarios: how many things on the Great Lodge screen are wrong: a text that does not lie wholly on its own plate (the plate of its building, the title, the numbers,
        /// the button) or wholly on the screen, and plates that cover each other. It must be 0.
        /// </summary>
        // The board of a sign inside the box of its whole picture (on the screen).
        static ScreenBox BoardOf(ScreenBox picture) => LodgeScreen.SignBoard(picture);

        public int DevTextsOutside()
        {
            if (lodgeBox == null || !lodgePanel.activeInHierarchy) return 0;
            int count = 0;
            var screen = new ScreenBox(0f, 0f, Screen.width, Screen.height);
            var corners = new Vector3[4];
            foreach (TMP_Text t in lodgeBox.GetComponentsInChildren<TMP_Text>(false))
            {
                if (string.IsNullOrEmpty(t.text)) continue;
                t.ForceMeshUpdate();
                Bounds b = t.textBounds;
                Vector3 low = t.transform.TransformPoint(b.min), high = t.transform.TransformPoint(b.max);
                var box = new ScreenBox(low.x, low.y, high.x - low.x, high.y - low.y);
                var holder = (RectTransform)t.transform.parent;
                holder.GetWorldCorners(corners);
                var own = new ScreenBox(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
                if (holder.name.StartsWith("Sign")) own = BoardOf(own); // the writing of a sign lies on its board, not on the post
                if (!box.Inside(own) || !box.Inside(screen))
                {
                    count++;
                    Debug.Log("Great Lodge screen: the text \"" + t.text + "\" leaves its plate or the screen");
                }
            }
            var plates = new List<ScreenBox>();
            foreach (Transform child in lodgeBox)
            {
                if (!child.gameObject.activeSelf || !(child.name.StartsWith("Sign") || child.name == "TitlePlate" || child.name == "NumbersPlate" || child.name == "BackButton")) continue;
                ((RectTransform)child).GetWorldCorners(corners);
                var plate = new ScreenBox(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
                plates.Add(child.name.StartsWith("Sign") ? BoardOf(plate) : plate);
            }
            for (int i = 0; i < plates.Count; i++)
                for (int j = i + 1; j < plates.Count; j++)
                    if (plates[i].Overlaps(plates[j])) count++;
            return count;
        }

        /// <summary>The farthest the builder has been from its way, in canvas units (since the last reset).</summary>
        public float DevBuilderPathWorst => pathWorst;

        // The checks of the paths (BeaverPaths): from every door and from the gate to every work point there is a way, no piece of the paths and no way walked goes into an obstacle.
        public bool DevPathsCross
        {
            get
            {
                PathGraph graph = Graph();
                var obstacles = PathGraph.LodgeObstacles(Places(false), Places(true), LodgeLayout.Signs(), null);
                for (int e = 0; e < graph.Edges.Count; e++) if (!graph.Free(e, obstacles)) return true;
                var starts = new List<string> { PathData.gate };
                foreach (LodgePlace b in Places(true)) starts.Add("door:" + b.id);
                var way = new List<LodgePoint>();
                var places = new List<LodgePlace>(Places(false));
                places.AddRange(Places(true));
                foreach (string start in starts)
                    foreach (LodgePlace p in places)
                    {
                        if (!graph.Route(start, "work:" + p.id, obstacles, way)) return true;
                        if (graph.WayCrosses(way, start, obstacles)) return true;
                    }
                return pathsBlocked > 0;
            }
        }

        /// <summary>
        /// The zigzag test of the ways of the builders on this screen, in words (null = fine): from the work point of burrow 1 (every builder comes out of its door) and from the gate to every work point,
        /// no corner turns by more than PathQuality.MaxTurnDegrees and no way is longer than PathQuality.MaxDetour times the shortest free way. Names what is wrong.
        /// </summary>
        /// <summary>The pieces of the graph that an obstacle blocks (drawn pale by the Paths button), and the nodes without a piece; null = none.</summary>
        public string DevBlockedEdges
        {
            get
            {
                List<string> list = Graph().BlockedOrOrphan(PathObstacles());
                return list.Count == 0 ? null : string.Join(", ", list);
            }
        }

        public string DevZigzagWays
        {
            get
            {
                PathGraph graph = Graph();
                var obstacles = PathGraph.LodgeObstacles(Places(false), Places(true), LodgeLayout.Signs(), null);
                var places = new List<LodgePlace>(Places(false));
                places.AddRange(Places(true));
                float floor = -LodgeScreen.Height * 0.5f + PathData.bottomMargin * LodgeScreen.Height;
                var problems = new List<string>();
                var way = new List<LodgePoint>();
                foreach (string start in new[] { "door:" + DoorBurrow, PathData.gate })
                    foreach (LodgePlace p in places)
                    {
                        if (!graph.Has(start) || (start == PathData.gate && p.id != DoorBurrow) || !graph.Route(start, "work:" + p.id, obstacles, way)) continue;
                        string why = PathQuality.Zigzag(way, obstacles, PathData.obstacleSlack, floor, start.StartsWith("door:"), PathData.maxTurnDegrees, PathData.maxDetour);
                        if (why != null) problems.Add(start + " to " + p.id + " " + why);
                    }
                return problems.Count == 0 ? null : string.Join("; ", problems);
            }
        }

        /// <summary>The work point of every building is centred under it (5 percent), except those that have a hand correction in the data.</summary>
        public bool DevWorkPointsCentred => WorkPointsAre(true);
        /// <summary>The work point of every building is outside its box.</summary>
        public bool DevWorkPointsOutside => WorkPointsAre(false);
        bool WorkPointsAre(bool centred)
        {
            PathGraph graph = Graph();
            var places = new List<LodgePlace>(Places(false));
            places.AddRange(Places(true));
            foreach (LodgePlace p in places)
            {
                ScreenBox box = LodgeScreen.Box(p);
                LodgePoint w = graph.Point("work:" + p.id);
                bool corrected = false;
                if (PathData.workPoints != null) foreach (PathSpot s in PathData.workPoints) if (s != null && s.id == p.id) corrected = true;
                if (centred ? !corrected && !WorkPoints.Centred(box, w, 0.05f) : !WorkPoints.Outside(box, w, PathData.obstacleSlack)) return false;
            }
            return true;
        }

        /// <summary>Every builder that came out so far started at the door of its burrow (and at least one did).</summary>
        public bool DevStartsAtDoor => startsChecked > 0 && startsFar == 0;
        /// <summary>A builder was seen in the lowest part of the screen off the paths.</summary>
        public bool DevBuilderAtBottom => bottomHits > 0;
        /// <summary>The door of burrow 1 on the Great Lodge screen: open or closed.</summary>
        public string DevDoorState { get { DoorGate g = burrowGates[0]; return g != null && g.Open ? "open" : "closed"; } }
        /// <summary>A beaver was never at the threshold (half the closing distance) with the door shut.</summary>
        public bool DevDoorOpenAtBeaver => doorShutAtBeaver == 0;
        /// <summary>A door was never open for longer than the delay with nobody using it.</summary>
        public bool DevDoorClosedWhenAlone => doorStayedOpen == 0 && (burrowGates[0] == null || burrowGates[0].Open || burrowGates[0].Users == 0);
        /// <summary>The least alpha any builder had (1 = never faded).</summary>
        public float DevBuilderMinAlpha => minBuilderAlpha;
        /// <summary>The door the last builder came out of, as burrow_N.</summary>
        public string DevDoorUsed => lastDoorUsed.Replace("burrow", "burrow_");
        public int DevPuffs => puffs.Count + (lodgeDust != null ? lodgeDust.Active : 0);
        public int DevBuildDustActive => lodgeDust != null ? lodgeDust.Active : 0;
        /// <summary>Puffs of the building dust seen outside their area or the screen (it must be 0).</summary>
        public int DevBuildDustOutside => lodgeDust != null ? lodgeDust.DevOutside : 0;
        public int DevShadowsDrawn { get { int n = 0; foreach (Image s in chamberShadows) if (s != null && s.gameObject.activeSelf) n++; return n; } }
        public int DevBuildingsDrawn { get { int n = 0; foreach (Image p in chamberPlates) if (p.gameObject.activeSelf) n++; return n; } }
        /// <summary>The solidity of the second burrow (1 = whole): it is below 1 while the builder works on it.</summary>
        public float DevNewBurrowAlpha { get { if (houseImages.Count < 2) return 1f; CanvasGroup g = houseImages[1].GetComponent<CanvasGroup>(); return g != null ? g.alpha : 1f; } }
        /// <summary>The size factor of the buildings and burrows in use.</summary>
        public float DevBuildingScale => LodgeLayout.Size(PathData.buildingScale);
        /// <summary>How many pairs of buildings and burrows cover each other (by more than the allowed margin in both directions) where they did not at base size.</summary>
        public int DevCoveringPairs
        {
            get
            {
                var all = new List<LodgePlace>(Places(false));
                all.AddRange(Places(true));
                float k = DevBuildingScale;
                int count = 0;
                for (int i = 0; i < all.Count; i++)
                    for (int j = i + 1; j < all.Count; j++)
                    {
                        if (Covers(all[i], all[j], 1f) && !Covers(all[i], all[j], 1f / k)) count++;
                    }
                return count;
            }
        }
        // The two boxes cover each other by more than the margin both ways. The second argument is the factor of their size around the foot.
        static bool Covers(LodgePlace a, LodgePlace b, float factor)
        {
            ScreenBox p = LodgeScreen.Box(Smaller(a, factor)), q = LodgeScreen.Box(Smaller(b, factor));
            return Mathf.Min(p.XMax, q.XMax) - Mathf.Max(p.X, q.X) > LodgeScreen.Allowed && Mathf.Min(p.YMax, q.YMax) - Mathf.Max(p.Y, q.Y) > LodgeScreen.Allowed;
        }
        static LodgePlace Smaller(LodgePlace p, float factor) => new LodgePlace(p.id, p.picture, p.x, p.y, p.width * factor, p.aspect);
        /// <summary>How many buildings and burrows are not whole on the screen, or under the title, the Back button or the numbers.</summary>
        public int DevOffScreenOrCovered
        {
            get
            {
                var all = new List<LodgePlace>(Places(false));
                all.AddRange(Places(true));
                var frame = new ScreenBox(-LodgeScreen.Width * 0.5f, -LodgeScreen.FrameHeight * 0.5f, LodgeScreen.Width, LodgeScreen.FrameHeight);
                int count = 0;
                foreach (LodgePlace p in all)
                {
                    ScreenBox b = LodgeScreen.Box(p);
                    if (!b.Inside(frame) || b.Overlaps(LodgeScreen.Title()) || b.Overlaps(LodgeScreen.Back()) || b.Overlaps(LodgeScreen.Numbers())) count++;
                }
                return count;
            }
        }
        /// <summary>The speed of the last builder walk in canvas units a second (the length of its way over the seconds of its walk).</summary>
        public float DevBuilderSpeed => lastBuilderSpeed;
        float lastBuilderSpeed;
        public bool DevBuilderVisible { get { foreach (Image b in builders) if (b != null && b.gameObject.activeInHierarchy) return true; return false; } }
        /// <summary>The Academy can be used (it is open, built, and shown).</summary>
        public bool DevAcademyUsable => BuildingUsable(0) && chamberPlates.Count > 0 && chamberPlates[0].gameObject.activeInHierarchy;
        /// <summary>A touch on the Academy: 1 if it opened its window, else 0.</summary>
        public int DevTapAcademy()
        {
            bool before = constructionPanel.activeSelf;
            OpenBuilding(0);
            return constructionPanel.activeSelf && !before ? 1 : 0;
        }
        /// <summary>How many of the beavers and the free work slots differ from when the building started (the builder takes none: 0).</summary>
        public int DevWorkChanges => workBeavers < 0 || trips == null || trips.Logic == null ? 0 : (trips.Logic.Beavers.Count != workBeavers ? 1 : 0) + (trips.FreeSlots != workFree ? 1 : 0);
        public bool DevLodgeOpen => lodgePanel != null && lodgePanel.activeInHierarchy;
        public int DevChambers => chamberNeeds.Count;
        public int DevSignProblems => LodgeScreen.SignProblems(SignPlaces(), Places(false), Places(true), OpenFlags());
        /// <summary>Buildings that are drawn although they are closed (it must be 0).</summary>
        public int DevLockedDrawn
        {
            get
            {
                int count = 0;
                bool[] open = OpenFlags();
                for (int i = 0; i < chamberPlates.Count && i < open.Length; i++) if (!open[i] && chamberPlates[i].gameObject.activeSelf) count++;
                return count;
            }
        }
        /// <summary>The padlocks on the signs (the Great Lodge has none: it must be 0).</summary>
        public int DevSignPadlocks
        {
            get
            {
                int count = 0;
                if (lodgeBox != null) foreach (Image im in lodgeBox.GetComponentsInChildren<Image>(true)) if (im.name.StartsWith("ChamberLock") || im.sprite == UiSkin.Padlock) count++;
                return count;
            }
        }
        /// <summary>The most lines the requirement or the name of a sign takes (it must be 2 at the most for the requirement, 1 for the name).</summary>
        public int DevSignLines
        {
            get
            {
                int most = 0;
                foreach (TMP_Text t in chamberNeeds) { t.ForceMeshUpdate(); if (t.text.Length > 0) most = Mathf.Max(most, t.textInfo.lineCount); }
                return most;
            }
        }
        public int DevNameLines
        {
            get
            {
                int most = 0;
                foreach (TMP_Text t in chamberNames) { t.ForceMeshUpdate(); most = Mathf.Max(most, t.textInfo.lineCount); }
                return most;
            }
        }
        public int DevOpenBuildings { get { int n = 0; foreach (bool o in OpenFlags()) if (o) n++; return n; } }

        public string DevSignNeed(int i) => i >= 0 && i < chamberNeeds.Count ? chamberNeeds[i].text : null;
        public int DevPadlocksOnBuildings
        {
            get
            {
                int count = 0;
                if (lodgeBox != null) foreach (Transform child in lodgeBox) if (child.name.StartsWith("ChamberLock")) count++; // the padlocks are on the signs, not on the screen
                return count;
            }
        }
        public int DevSigns => chamberSigns.Count;
        /// <summary>The two lines of the numbers plate, "|" between.</summary>
        public string DevNumbers => beaversText == null ? "" : beaversText.text + "|" + housesText.text;
        /// <summary>
        /// How far (reference units) the foot of each shown sign is from the middle of the bottom edge of its building (the building picture is there even when it is
        /// not drawn): measured on the screen, the worst of them. It must be 12 at the most.
        /// </summary>
        public float DevSignBaseDistance
        {
            get
            {
                float worst = 0f;
                var a = new Vector3[4];
                var b = new Vector3[4];
                float unit = lodgeBox == null ? 1f : Mathf.Max(0.001f, lodgeBox.lossyScale.x);
                for (int i = 0; i < chamberSigns.Count && i < chamberPlates.Count; i++)
                {
                    if (!chamberSigns[i].gameObject.activeInHierarchy) continue;
                    chamberSigns[i].rectTransform.GetWorldCorners(a);
                    chamberPlates[i].rectTransform.GetWorldCorners(b);
                    Vector3 foot = (a[0] + a[3]) * 0.5f, baseMiddle = (b[0] + b[3]) * 0.5f;
                    worst = Mathf.Max(worst, Vector2.Distance(foot, baseMiddle) / unit);
                }
                return worst;
            }
        }
        /// <summary>Signs that stand on the screen although their building is open (it must be 0), or signs that are shown for a closed one.</summary>
        public int DevSignsDrawn(bool openBuildings)
        {
            int count = 0;
            bool[] open = OpenFlags();
            for (int i = 0; i < chamberSigns.Count && i < open.Length; i++) if (open[i] == openBuildings && chamberSigns[i].gameObject.activeSelf) count++;
            return count;
        }
        /// <summary>Signs (board and post, 4 clear) that cover a building that is drawn or a place of the burrows (it must be 0).</summary>
        public int DevSignsCoverBuildings
        {
            get
            {
                int count = 0;
                bool[] open = OpenFlags();
                ScreenBox[] signs = LodgeScreen.Signs(SignPlaces());
                LodgePlace[] places = Places(false);
                var covered = new List<ScreenBox>();
                for (int i = 0; i < open.Length && i < places.Length; i++) if (open[i]) covered.Add(LodgeScreen.Box(places[i]));
                foreach (LodgePlace burrow in Places(true)) covered.Add(LodgeScreen.Box(burrow));
                for (int j = 0; j < signs.Length; j++)
                {
                    if (j < open.Length && open[j]) continue; // not shown
                    foreach (ScreenBox part in LodgeScreen.SignParts(signs[j]))
                        foreach (ScreenBox c in covered)
                            if (new ScreenBox(c.X - 4f, c.Y - 4f, c.Width + 8f, c.Height + 8f).Overlaps(part)) count++;
                }
                return count;
            }
        }
        /// <summary>
        /// The room over the name and under the requirement on the shown signs, in reference units: the worst difference between the two (it must be 6 at the most)
        /// and the least room (8 at the least).
        /// </summary>
        public void DevSignMargins(out float difference, out float least)
        {
            difference = 0f;
            least = float.MaxValue;
            var corners = new Vector3[4];
            float unit = lodgeBox == null ? 1f : Mathf.Max(0.001f, lodgeBox.lossyScale.x);
            for (int i = 0; i < chamberSigns.Count; i++)
            {
                if (!chamberSigns[i].gameObject.activeInHierarchy) continue;
                chamberSigns[i].rectTransform.GetWorldCorners(corners);
                ScreenBox board = BoardOf(new ScreenBox(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y));
                chamberNames[i].ForceMeshUpdate();
                chamberNeeds[i].ForceMeshUpdate();
                float top = board.YMax - chamberNames[i].transform.TransformPoint(chamberNames[i].textBounds.max).y;
                float bottom = chamberNeeds[i].text.Length > 0 ? chamberNeeds[i].transform.TransformPoint(chamberNeeds[i].textBounds.min).y - board.Y
                                                               : chamberNames[i].transform.TransformPoint(chamberNames[i].textBounds.min).y - board.Y;
                top /= unit;
                bottom /= unit;
                difference = Mathf.Max(difference, Mathf.Abs(top - bottom));
                least = Mathf.Min(least, Mathf.Min(top, bottom));
            }
            if (least == float.MaxValue) least = 0f;
        }
        /// <summary>Buttons of the dev panel that touch the plate of the numbers (it must be 0).</summary>
        public int DevToolsOverNumbers
        {
            get
            {
                if (lodgeBox == null || !lodgePanel.activeInHierarchy) return 0;
                Transform plate = lodgeBox.Find("NumbersPlate");
                if (plate == null) return 0;
                var corners = new Vector3[4];
                ((RectTransform)plate).GetWorldCorners(corners);
                var numbers = new Rect(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
                int count = 0;
                foreach (Button b in FindObjectsByType<Button>())
                {
                    if (b.name != "DevButton" && b.name != "HideUiButton" && b.name != "ScenariosButton") continue;
                    ((RectTransform)b.transform).GetWorldCorners(corners);
                    if (numbers.Overlaps(new Rect(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y))) count++;
                }
                return count;
            }
        }
        /// <summary>What the signs say that opens the buildings, one after the other, "|" between; empty for an open building.</summary>
        public string DevNeeds
        {
            get
            {
                var parts = new List<string>();
                foreach (TMP_Text n in chamberNeeds) parts.Add(n.text);
                return string.Join("|", parts);
            }
        }
        /// <summary>The signs of open buildings that say what opens them plus the signs of closed ones that do not (it must be 0).</summary>
        public int DevWrongNeeds
        {
            get
            {
                int wrong = 0;
                List<ChamberDef> chambers = VillageDefaults.Chambers();
                for (int i = 0; i < chamberNeeds.Count && i < chambers.Count; i++)
                    if ((LodgeScreen.StateOf(chambers[i], village.PlayerLevel, village.LandPercent) == LodgeScreen.Lock.Open) != (chamberNeeds[i].text.Length == 0)) wrong++;
                return wrong;
            }
        }
        public int DevHouses => lodgePanel != null && lodgePanel.activeInHierarchy ? houseImages.FindAll(h => h.gameObject.activeSelf).Count : 0;
        public bool DevConstruction => constructionPanel != null && constructionPanel.activeInHierarchy;
        public List<KeyValuePair<string, ScreenBox>> DevScreenBoxes => LodgeScreen.Boxes(Places(false), Places(true), DevHouses);
        public bool DevForesterWindow => foresterPanel != null && foresterPanel.activeInHierarchy;
        public string DevForesterRows => DevForesterWindow ? foresterTitle.text + "|" + string.Join("|", foresterRows.ConvertAll(r => r.text)) + "|" + foresterStatus.text : "";
        public string DevPlotPanel => plotStatus != null && plotStatus.gameObject.activeInHierarchy ? plotTitle.text + "|" + plotStatus.text : "";
        public string DevSourcePanel => sourcePanel != null && sourcePanel.activeInHierarchy && sourceText != null ? sourceText.text : "";
#endif

        public void ShowPlot(PlotDef def)
        {
            if (def == null || AnotherOpen()) return;
            shown = def;
            IsOpen = true;
            plotPanel.SetActive(true);
            RefreshPlot();
        }

        string RequirementText(Requirement r)
        {
            switch (r.kind)
            {
                case RequirementKind.BridgeLevel: return Texts.Get("need.bridge", r.level);
                case RequirementKind.Building: return Texts.Get("need.building", Texts.Get("building." + r.name), r.level);
                case RequirementKind.Profession: return Texts.Get("need.profession", Texts.Get("profession." + r.name));
                case RequirementKind.Invention: return Texts.Get("need.invention", Texts.Get("invention." + r.name));
                default: return Texts.Get("event." + r.name);
            }
        }

        static string Paint(bool met, string text) => "<color=" + (met ? Green : CostText.Red) + ">" + text + "</color>";

        void RefreshPlot()
        {
            PlotDef def = shown;
            PlotData plot = village.State.Plot(def.id);
            int bridge = village.BridgeLevel;
            plotTitle.text = Texts.Get("building." + def.id);
            plotAbout.text = Texts.Get("building." + def.id + ".about");

            int used = 0;
            if (def.bridgeLevel > 0) Set(used++, Paint(bridge >= def.bridgeLevel, Texts.Get("need.bridge", def.bridgeLevel)), null);
            foreach (OrderRequirement c in def.cost)
            {
                double have = village.Store.Get(c.resource);
                Set(used++, Paint(plot.Building || plot.level > 0 || have >= c.amount,
                    c.resource + ": " + NumberFormatter.Format(have) + " / " + NumberFormatter.Format(c.amount)), null);
            }
            foreach (Requirement r in def.requirements)
            {
                VillageScreen? link = r.kind == RequirementKind.Invention ? VillageScreen.Workshop
                                    : r.kind == RequirementKind.Profession ? VillageScreen.Academy : (VillageScreen?)null;
                Set(used++, Paint(village.State.Met(r, bridge), RequirementText(r)), link);
            }
            for (int i = used; i < lines.Count; i++) lines[i].root.SetActive(false);

            string why = village.State.WhyNotBuild(def, village.Store, bridge);
            plotStatus.text = plot.Building ? Texts.Get("village.building", TimeFormatter.Format(village.Remaining(plot)))
                : plot.level > 0 ? Texts.Get("village.built")
                : !plot.unlocked ? SignText.NoWidow(Texts.Get("village.locked", def.bridgeLevel))
                : def.comingSoon ? Texts.Get("common.locked") : "";
            bool nothingToBuild = def.comingSoon && def.cost.Count == 0;
            buildButton.gameObject.SetActive(plot.level == 0 && !plot.Building && !nothingToBuild);
            buildButton.interactable = why == null;
        }

        void Set(int i, string text, VillageScreen? link)
        {
            if (i >= lines.Count) return;
            Line line = lines[i];
            line.root.SetActive(true);
            line.text.text = text;
            line.link.gameObject.SetActive(link != null);
            if (link == null) return;
            line.screen = link.Value;
            line.linkLabel.text = Texts.Get("screen." + link.Value);
        }

        // ---- the Great Lodge: a screen of its own ----

        /// <summary>A tap on the Great Lodge on the map.</summary>
        public void ShowLodge()
        {
            if (IsOpen || AnotherOpen()) return;
            OpenScreen(VillageScreen.Academy);
        }

        /// <summary>
        /// The ONE place the "Workshop" and "Academy" links (and the lodge itself) lead through. All buildings
        /// are on one screen for now. Change the target here.
        /// </summary>
        public void OpenScreen(VillageScreen screen)
        {
            if (transition != null) return; // a change is going on: a touch now is ignored
            Fade(() => OpenScreenNow(screen), true);
        }

        void OpenScreenNow(VillageScreen screen)
        {
            Camera view = Camera.main;
            if (view != null && !lodgePanel.activeSelf) bookmark.Save(view.transform.position.x, view.transform.position.y, view.orthographicSize);
            IsOpen = true;
            if (trips == null) trips = FindAnyObjectByType<TripManager>();
            EnsureLodgeBuilt();
            lodgePanel.SetActive(true);
            foreach (Image h in houseImages) h.gameObject.SetActive(false); // every house of the entry comes with dust
            housesShown = -1;
            quietRefresh = true;
            for (int i = 0; i < burrowStages.Length; i++) { burrowWaiting[i] = false; burrowStages[i] = LodgeBuildStage.Unknown; if (i < houseImages.Count) BurrowAlpha(i, 1f); }
            if (lodgeDust != null) lodgeDust.Clear();
            ResetDoors();
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            pathWorst = 0f; pathsBlocked = 0; startsChecked = 0; startsFar = 0; bottomHits = 0; lodgeGraph = null; doorSamples = 0; doorShutAtBeaver = 0; doorStayedOpen = 0; minBuilderAlpha = 1f; lastDoorUsed = "";
#endif
            for (int i = 0; i < stages.Length; i++) stages[i] = LodgeBuildStage.Unknown; // what finished out of sight stands without a cloud
            RefreshLodge();
        }

        // Back: to the plot window if the screen was opened over it, else to the map, the camera where it was.
        void CloseLodge()
        {
            if (transition != null) return;
            Fade(CloseLodgeNow, false);
        }

        // ---- the change between the map and the Great Lodge: dark brown in and out with a little zoom ----

        /// <summary>Scenarios and tests: the change takes no time (the driver sets it for a run).</summary>
        public static bool InstantTransitions;
        const float TransitionZoom = 1.04f;
        static readonly Color TransitionColour = new Color(0.03f, 0.02f, 0.01f, 1f); // nearly black
        Coroutine transition;
        Image transitionDim;
        float lodgeZoom = 1f;

        void Fade(System.Action change, bool entering)
        {
            GameBalanceData balance = trips != null ? trips.Balance : null;
            float fade = balance != null ? balance.lodgeFadeSeconds : 0.22f, dark = balance != null ? balance.lodgeDarkSeconds : 0.15f;
            if (InstantTransitions || fade + dark <= 0.001f) { change(); return; }
            transition = StartCoroutine(FadeRoutine(change, entering, fade, dark));
        }

        System.Collections.IEnumerator FadeRoutine(System.Action change, bool entering, float fade, float dark)
        {
            if (transitionDim == null)
            {
                Transform overlay = UiKit.MakeCanvas("LodgeTransitionCanvas", transform, 2400);
                var rect = (RectTransform)UiKit.MakeImage("TransitionDim", overlay, TransitionColour, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, true);
                UiKit.Stretch(rect);
                transitionDim = rect.GetComponent<Image>();
            }
            transitionDim.gameObject.SetActive(true);
            transitionDim.raycastTarget = true; // a touch during the change is ignored
            for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / fade);
                transitionDim.color = new Color(TransitionColour.r, TransitionColour.g, TransitionColour.b, k);
                if (!entering) lodgeZoom = Mathf.Lerp(1f, TransitionZoom, k); // leaving: the Lodge comes a little nearer as it goes dark
                if (lodgePanel.activeSelf) RefreshLodgeScale();
                yield return null;
            }
            transitionDim.color = TransitionColour; // full dark, not see-through at all
            for (float t = 0f; t < dark * 0.5f; t += Time.unscaledDeltaTime) yield return null;
            change(); // in the middle of the dark
            lodgeZoom = entering ? TransitionZoom : 1f;
            if (lodgePanel.activeSelf) RefreshLodgeScale();
            for (float t = 0f; t < dark * 0.5f; t += Time.unscaledDeltaTime) yield return null;
            for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / fade);
                transitionDim.color = new Color(TransitionColour.r, TransitionColour.g, TransitionColour.b, 1f - k);
                if (entering) lodgeZoom = Mathf.Lerp(TransitionZoom, 1f, k); // entering: the Lodge settles back to its size
                if (lodgePanel.activeSelf) RefreshLodgeScale();
                yield return null;
            }
            lodgeZoom = 1f;
            if (lodgePanel.activeSelf) RefreshLodgeScale();
            transitionDim.gameObject.SetActive(false);
            transition = null;
        }

        // The size of the screen: fits the phone, times the zoom of the change.
        void RefreshLodgeScale()
        {
            var area = ((RectTransform)lodgePanel.transform).rect;
            float fit = Mathf.Min(area.width / LodgeScreen.Width, area.height / LodgeScreen.FrameHeight);
            if (fit > 0f) lodgeBox.localScale = new Vector3(fit * lodgeZoom, fit * lodgeZoom, 1f);
        }

        void CloseLodgeNow()
        {
            constructionPanel.SetActive(false);
            lodgePanel.SetActive(false);
            foreach (Puff p in puffs) if (p.image != null) Destroy(p.image.gameObject);
            puffs.Clear();
            if (lodgeDust != null) lodgeDust.Clear();
            Camera view = Camera.main;
            if (bookmark.Restore(out float x, out float y, out float size) && view != null)
            {
                view.transform.position = new Vector3(x, y, view.transform.position.z);
                view.orthographicSize = size;
            }
            if (!plotPanel.activeSelf) Close();
        }

        static Vector2 Centre(ScreenBox box) => new Vector2(box.X + box.Width * 0.5f, box.Y + box.Height * 0.5f);

        void BuildLodgePanel(Transform canvas)
        {
            var middle = new Vector2(0.5f, 0.5f);
            // The bars at the sides of a screen of another shape: the dark of the wall.
            RectTransform back = UiKit.MakeImage("LodgeDim", canvas, new Color(0.1f, 0.06f, 0.04f, 1f), Vector2.zero, middle, Vector2.zero, true);
            UiKit.Stretch(back);
            back.gameObject.SetActive(false);
            lodgePanel = back.gameObject;
            // The screen keeps the size of the reference canvas whatever the shape of the phone (made smaller to fit); its name is the one the window checks look for.
            lodgeBox = UiKit.MakeImage("LodgeScreen", lodgePanel.transform, Color.clear, new Vector2(LodgeScreen.Width, LodgeScreen.FrameHeight), middle, Vector2.zero, false);
        }

        LodgePlace[] SignPlaces()
        {
            GameBalanceData balance = trips != null ? trips.Balance : null;
            return balance != null && balance.lodgeSigns2 != null && balance.lodgeSigns2.Length >= 4 ? balance.lodgeSigns2 : LodgeLayout.Signs();
        }

        LodgePlace[] Places(bool burrows)
        {
            GameBalanceData balance = trips != null ? trips.Balance : null;
            float size = balance != null && balance.lodgePaths != null ? balance.lodgePaths.buildingScale : LodgeLayout.SizeScale;
            if (burrows)
            {
                LodgePlace[] first = balance == null ? null : balance.lodgeBurrows2;
                bool own2 = first != null && first.Length > 0;
                return LodgeLayout.SizedBurrows(own2 ? first : LodgeLayout.BaseBurrows(), own2 ? balance.lodgeBurrowScale : LodgeLayout.BurrowScale, size);
            }
            LodgePlace[] own = balance == null ? null : balance.lodgeBuildings2;
            return LodgeLayout.SizedBuildings(own != null && own.Length > 0 ? own : LodgeLayout.Buildings(), size);
        }

        // The picture of a thing without its empty margin, bottom centre as the pivot. Cached.
        readonly Dictionary<string, Sprite> cropped = new Dictionary<string, Sprite>();

        Sprite Crop(string name, out float aspect)
        {
            aspect = 1f;
            if (!cropped.TryGetValue(name, out Sprite sprite))
            {
                Texture2D texture = SmoothSprites.Load(SmoothSprites.LodgeFolder, name);
                if (texture != null)
                {
                    byte[] alpha = SmoothSprites.Alpha(texture);
                    var rect = new Rect(0f, 0f, texture.width, texture.height);
                    if (alpha != null && SpriteCuts.TryBox(alpha, texture.width, texture.height, 0, texture.width, 40, out PixelBox box)) rect = new Rect(box.X, box.Y, box.Width, box.Height);
                    sprite = Sprite.Create(texture, rect, new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
                }
                cropped[name] = sprite;
            }
            if (sprite != null) aspect = sprite.rect.height / sprite.rect.width;
            return sprite;
        }

        // A soft black ellipse: the shadow under a building or a burrow (its colour is set where it is used).
        static Sprite ShadowSprite()
        {
            if (shadowSprite != null) return shadowSprite;
            const int w = 64, h = 16;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - w * 0.5f) / (w * 0.5f), dy = (y + 0.5f - h * 0.5f) / (h * 0.5f);
                    float soft = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    texture.SetPixel(x, y, new Color(0f, 0f, 0f, soft * soft * (3f - 2f * soft)));
                }
            texture.Apply();
            shadowSprite = Sprite.Create(texture, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
            return shadowSprite;
        }

        // A picture standing on its feet (the bottom centre) at the place, with its shadow behind it.
        Image Stand(Transform parent, string name, LodgePlace place, bool tappable, out ScreenBox where)
        {
            Sprite sprite = Crop(place.picture, out float aspect);
            where = LodgeScreen.Box(place, sprite != null ? aspect : place.aspect);
            float feetX = LodgeScreen.FeetX(place), feetY = LodgeScreen.FeetY(place), width = place.width * LodgeScreen.Width;
            Image shadow = UiKit.MakePicture(name + "Shadow", parent, ShadowSprite(), new Vector2(width * LodgeScreen.ShadowWidth, width * LodgeScreen.ShadowHeight), new Vector2(feetX, feetY));
            shadow.raycastTarget = false;
            shadow.color = new Color(0f, 0f, 0f, LodgeScreen.ShadowAlpha);
            Image picture = UiKit.MakePicture(name, parent, sprite, new Vector2(where.Width, where.Height), Vector2.zero, 0f, tappable);
            if (sprite == null) picture.color = new Color(0.5f, 0.35f, 0.2f, 1f); // the picture is missing: a plain block
            RectTransform rect = picture.rectTransform;
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(feetX, feetY);
            if (tappable && sprite != null && sprite.texture.isReadable) picture.alphaHitTestMinimumThreshold = 0.1f; // only the building, not its empty corners
            return picture;
        }

        // Under the screen: the same picture covering the whole screen (the proportions kept, the edges cut), blurred a lot and 40 percent darker.
        // The sharp 16:9 picture with everything on it stands over it in the middle. The blur is made on the graphics card: the picture is
        // shrunk in steps of one half (each step averages 2 x 2 pixels), so nothing has to be readable.
        void BuildBackdrop(Texture2D source)
        {
            // The object is made with its RawImage at once: a component cannot be removed and another added in the same frame.
            var go = new GameObject("LodgeBackdrop", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(lodgePanel.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
            rect.SetSiblingIndex(0); // the bottom layer
            var fitter = go.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; // as big as it takes to cover the whole screen
            fitter.aspectRatio = LodgeLayout.BackgroundAspect;
            var image = go.GetComponent<RawImage>();
            image.raycastTarget = false;
            if (source == null) { image.color = new Color(0.1f, 0.06f, 0.04f, 1f); return; }
            int w = source.width, h = source.height;
            Texture current = source;
            RenderTexture last = null;
            while (w > 56)
            {
                w = Mathf.Max(1, w / 2);
                h = Mathf.Max(1, h / 2);
                var next = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                Graphics.Blit(current, next);
                if (last != null) { last.Release(); Destroy(last); }
                last = next;
                current = next;
            }
            image.texture = last;
            image.color = new Color(0.6f, 0.6f, 0.6f, 1f); // 40 percent darker
        }

        // A sign's text is as big as its design says (more on a small screen), shrinks to fit the board, but never under the least size.
        static void SignFont(TMP_Text text, float design, float least)
        {
            float size = Mathf.Max(design, least);
            text.enableAutoSizing = true;
            text.fontSizeMax = size;
            text.fontSizeMin = least;
            if (text.fontSize < least) text.fontSize = size;
        }

        // Which buildings are open at the level of the player.
        bool[] OpenFlags()
        {
            List<ChamberDef> chambers = VillageDefaults.Chambers();
            var open = new bool[chambers.Count];
            for (int i = 0; i < open.Length; i++) open[i] = village != null && LodgeScreen.StateOf(chambers[i], village.PlayerLevel, village.LandPercent) == LodgeScreen.Lock.Open;
            return open;
        }

        // The writing of a sign is one block (the name, and under it what opens the building) in the middle of the board: the same room over and under it.
        void LayoutSignText(int i)
        {
            ScreenBox field = LodgeScreen.SignField();
            float middle = field.Y + field.Height * 0.5f - LodgeScreen.SignHeight * 0.5f;
            TMP_Text name = chamberNames[i], need = chamberNeeds[i];
            foreach (TMP_Text t in new[] { name, need }) // room enough to measure the text at its own size
            {
                ((RectTransform)t.transform).sizeDelta = new Vector2(field.Width, field.Height);
                ((RectTransform)t.transform).anchoredPosition = new Vector2(0f, middle);
                t.ForceMeshUpdate();
            }
            const float Pad = 4f, Gap = 2f;
            float hn = name.textBounds.size.y + Pad, hh = need.text.Length > 0 ? need.textBounds.size.y + Pad : 0f;
            float total = hn + (hh > 0f ? Gap + hh : 0f);
            ((RectTransform)name.transform).sizeDelta = new Vector2(field.Width, hn);
            ((RectTransform)name.transform).anchoredPosition = new Vector2(0f, middle + total * 0.5f - hn * 0.5f);
            ((RectTransform)need.transform).sizeDelta = new Vector2(field.Width, Mathf.Max(1f, hh));
            ((RectTransform)need.transform).anchoredPosition = new Vector2(0f, middle - total * 0.5f + hh * 0.5f);
        }

        void EnsureLodgeBuilt()
        {
            if (houseImages.Count > 0) return;
            Transform box = lodgeBox;
            // The background: the whole picture with its proportions, at the width of the screen.
            Texture2D bgTexture = SmoothSprites.Load(SmoothSprites.LodgeFolder, LodgeLayout.Background);
            Image bg = UiKit.MakePicture("LodgeBackground", box, bgTexture == null ? null : Sprite.Create(bgTexture, new Rect(0f, 0f, bgTexture.width, bgTexture.height), new Vector2(0.5f, 0.5f), 100f),
                                         new Vector2(LodgeScreen.Width, LodgeScreen.Height), Vector2.zero);
            bg.raycastTarget = false;
            if (bgTexture == null) bg.color = new Color(0.25f, 0.17f, 0.1f, 1f);
            lodgeBackground = bg;
            BuildBackdrop(bgTexture);

            List<ChamberDef> chambers = VillageDefaults.Chambers();
            LodgePlace[] buildings = Places(false), burrows = Places(true);
            // From the top of the picture down: a thing lower on the screen is nearer and is drawn later.
            var order = new List<LodgePlace>(buildings);
            order.AddRange(burrows);
            order = LodgeScreen.DrawOrder(order);
            var burrowImages = new Image[burrows.Length];
            var buildingImages = new Image[buildings.Length];
            foreach (LodgePlace place in order)
            {
                int b = System.Array.IndexOf(buildings, place);
                if (b >= 0 && b < chambers.Count)
                {
                    int index = b;
                    buildingImages[b] = Stand(box, "Building" + b, place, true, out ScreenBox _);
                    var button = buildingImages[b].gameObject.AddComponent<Button>();
                    button.targetGraphic = buildingImages[b];
                    button.transition = Selectable.Transition.None;
                    button.onClick.AddListener(() => OpenBuilding(index));
                    continue;
                }
                int r = System.Array.IndexOf(burrows, place);
                if (r < 0) continue;
                burrowImages[r] = Stand(box, "Burrow" + r, place, false, out ScreenBox _);
                burrowImages[r].gameObject.SetActive(false);
            }
            houseImages.AddRange(burrowImages); // in the order of the places, not of the drawing
            var dustObject = new GameObject("LodgeDustLayer", typeof(RectTransform));
            dustRoot = (RectTransform)dustObject.transform;
            dustRoot.SetParent(box, false);
            dustRoot.anchorMin = dustRoot.anchorMax = new Vector2(0.5f, 0.5f);
            dustRoot.sizeDelta = Vector2.zero;
            // The signs of the buildings: wooden signs on a post, as on the map, standing on the ground in front of each building, beside its door.
            // An open building says its name; a closed one also what opens it, with a small padlock on the board.
            ScreenBox[] signs = LodgeScreen.Signs(SignPlaces());
            for (int i = 0; i < buildings.Length && i < chambers.Count; i++)
            {
                ScreenBox pic = signs[i];
                Image sign = UiKit.MakePicture("Sign" + i, box, UiSkin.Sign, new Vector2(pic.Width, pic.Height), Centre(pic), 0f);
                sign.raycastTarget = true;
                int index = i;
                var tap = sign.gameObject.AddComponent<Button>();
                tap.targetGraphic = sign;
                tap.transition = Selectable.Transition.None;
                tap.onClick.AddListener(() => OpenBuilding(index));
                ScreenBox field = LodgeScreen.SignField();
                float middle = field.Y + field.Height * 0.5f - pic.Height * 0.5f; // the middle of the writing, from the middle of the picture
                var name = UiKit.MakeText("Name" + i, sign.transform, Texts.Get("chamber." + chambers[i].id), LodgeScreen.SignNameFont, UiKit.Ink, new Vector2(field.Width, 28f),
                    new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, true);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                var need = UiKit.MakeText("Need" + i, sign.transform, "", LodgeScreen.SignNeedFont, UiKit.Ink, new Vector2(field.Width, 46f),
                    new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, true);
                need.textWrappingMode = TextWrappingModes.NoWrap; // one line; "Finish Willow Bend" gets a smaller font to fit, never under 22 px
                chamberNeeds.Add(need);
                chamberNames.Add(name);
                chamberSigns.Add(sign);
                chamberPlates.Add(buildingImages[i]);
                Transform shadow = box.Find("Building" + i + "Shadow");
                chamberShadows.Add(shadow != null ? shadow.GetComponent<Image>() : null);
            }
            // Dark letters on paper plates, as on the windows: no outline, a strong contrast.
            Image titlePlate = UiKit.MakePicture("TitlePlate", box, UiSkin.PlainWindow, new Vector2(LodgeScreen.TitleWidth, LodgeScreen.TitleHeight), Centre(LodgeScreen.Title()), 24f);
            titlePlate.raycastTarget = false;
            Text(titlePlate.transform, "Title", (int)LodgeScreen.TitleFont, new Vector2(LodgeScreen.TitleWidth - 40f, LodgeScreen.TitleHeight - 24f), Vector2.zero).text = Texts.Get("lodge.title");
            Btn(box, "BackButton", Texts.Get("lodge.back"), ButtonSkin.Brown, new Vector2(LodgeScreen.BackWidth, LodgeScreen.BackHeight), Centre(LodgeScreen.Back()), 54, out _)
                .onClick.AddListener(CloseLodge);
            Image numbersPlate = UiKit.MakePicture("NumbersPlate", box, UiSkin.PlainWindow, new Vector2(LodgeScreen.NumbersWidth, LodgeScreen.NumbersHeight), Centre(LodgeScreen.Numbers()), 24f);
            numbersPlate.raycastTarget = false;
            ScreenBox numbers = LodgeScreen.Numbers();
            ScreenBox l1 = LodgeScreen.BeaversLine(), l2 = LodgeScreen.HousesLine();
            beaversText = Text(numbersPlate.transform, "Beavers", (int)LodgeScreen.NumbersFont, new Vector2(l1.Width, l1.Height), Centre(l1) - Centre(numbers));
            housesText = Text(numbersPlate.transform, "Houses", (int)LodgeScreen.NumbersFont, new Vector2(l2.Width, l2.Height), Centre(l2) - Centre(numbers));
        }

        void OpenBuilding(int index)
        {
            ChamberDef chamber = VillageDefaults.Chambers()[index];
            if (LodgeScreen.StateOf(chamber, village.PlayerLevel, village.LandPercent) != LodgeScreen.Lock.Open) return;
            if (!BuildingUsable(index)) return; // it is still being built
            constructionPanel.SetActive(true);
        }

        void BuildConstructionPanel(Transform canvas)
        {
            constructionPanel = Dim("ConstructionDim", canvas);
            Transform box = UiKit.MakePicture("ConstructionPanel", constructionPanel.transform, UiSkin.PlainWindow, new Vector2(WindowGaps.Construction.Width, WindowGaps.Construction.Height), Vector2.zero, 80f, true).transform;
            Text(box, "Text", 52, new Vector2(620f, 180f), new Vector2(0f, 50f)).text = Texts.Get("lodge.underConstruction");
            Btn(box, "CloseButton", Texts.Get("common.close"), ButtonSkin.Brown, new Vector2(300f, WindowGaps.Construction.ButtonHeight), new Vector2(0f, WindowGaps.Construction.ButtonY), 42, out _)
                .onClick.AddListener(() => constructionPanel.SetActive(false));
        }

        void RefreshLodge()
        {
            List<ChamberDef> chambers = VillageDefaults.Chambers();
            int level = village.PlayerLevel, land = village.LandPercent;
            for (int i = 0; i < chambers.Count; i++)
            {
                LodgeScreen.Lock state = LodgeScreen.StateOf(chambers[i], level, land);
                bool open = state == LodgeScreen.Lock.Open;
                LodgeBuildStage stage = open ? UpdateBuild(i, chambers[i]) : LodgeBuildStage.Unknown;
                chamberPlates[i].gameObject.SetActive(open && stage >= LodgeBuildStage.Appearing); // a closed building is not drawn at all: only its sign stands there; one that is being built is not there yet
                if (chamberShadows[i] != null)
                {
                    chamberShadows[i].gameObject.SetActive(chamberPlates[i].gameObject.activeSelf);
                    CanvasGroup g = chamberPlates[i].GetComponent<CanvasGroup>();
                    chamberShadows[i].color = new Color(0f, 0f, 0f, LodgeScreen.ShadowAlpha * (g != null ? g.alpha : 1f));
                }
                chamberSigns[i].gameObject.SetActive(!open); // an open building has no sign: it is seen and can be touched itself
                chamberSigns[i].color = new Color(Readability.SignLockedTint, Readability.SignLockedTint, Readability.SignLockedTint, 1f);
                chamberNeeds[i].text = open ? "" : state == LodgeScreen.Lock.Level ? Texts.Get("lodge.lockedLevel", chambers[i].playerLevel) : Texts.Get("lodge.lockedLand");
            }
            // The screen is laid out for 1920 x 1080 and made smaller when the phone shows less (a long, low screen): all of it is always seen.
            var area = ((RectTransform)lodgePanel.transform).rect;
            float fit = Mathf.Min(area.width / LodgeScreen.Width, area.height / LodgeScreen.FrameHeight);
            if (fit > 0f)
            {
                lodgeBox.localScale = new Vector3(fit * lodgeZoom, fit * lodgeZoom, 1f);
                // The letters of the signs never get smaller than 22 pixels of the screen (a canvas unit is fit x the scale of the canvas pixels); the sign is big enough for that.
                float pixelsPerUnit = fit * Screen.width / Mathf.Max(1f, area.width);
                float least = Mathf.Ceil(LodgeScreen.SignMinPixels / Mathf.Max(0.01f, pixelsPerUnit) * 10f) / 10f + 0.2f;
                for (int i = 0; i < chamberNames.Count; i++)
                {
                    SignFont(chamberNames[i], LodgeScreen.SignNameFont, least);
                    SignFont(chamberNeeds[i], LodgeScreen.SignNeedFont, least);
                    if (chamberSigns[i].gameObject.activeSelf) LayoutSignText(i);
                }
            }
            if (trips == null) trips = FindAnyObjectByType<TripManager>();
            int beavers = trips != null && trips.Logic != null ? trips.Logic.Beavers.Count : 0;
            int houses = BaseLayout.Houses(beavers, trips != null ? trips.BeaversPerHouse : 5);
            int shownBurrows = Mathf.Min(houses, houseImages.Count); // the places there are
            beaversText.text = Texts.Get("lodge.beavers", beavers);
            housesText.text = Texts.Get("lodge.houses", shownBurrows); // the burrows that are drawn (at most the places there are), not the houses the beavers would need
            if (shownBurrows != housesShown)
            {
                for (int i = 0; i < houseImages.Count; i++)
                {
                    bool shows = i < shownBurrows;
                    bool isNew = shows && !houseImages[i].gameObject.activeSelf;
                    houseImages[i].gameObject.SetActive(shows);
                    if (!shows) burrowWaiting[i] = false;
                    else if (isNew) NoticeBurrow(i);
                }
                housesShown = shownBurrows;
            }
            quietRefresh = false;
            UpdateBurrowBuilds();
        }

        // ---- the builder beaver: a chamber that has just opened is built by a beaver in front of the player (only a picture: no work slot, no population, not saved) ----

        /// <summary>Scenarios: the seconds of the building of a chamber (the walk is a quarter of it); -1 = GameBalance. The driver sets 0 for a run.</summary>
        public static float BuildSecondsOverride = -1f;
        const float BuilderHeight = 190f, BuilderBox = 1.5f;
        readonly Image[] builders = new Image[9]; // 0-3 the chambers, 4-8 the burrows (one builder at a time)
        RectTransform dustRoot; // over the buildings, under the signs and the windows
        LodgeDust lodgeDust;
        readonly bool[] burrowWaiting = new bool[5]; // a burrow that came in sight and waits for the builder
        readonly LodgeBuildStage[] burrowStages = new LodgeBuildStage[5];
        readonly LodgeBuildStage[] stages = new LodgeBuildStage[4];
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        float pathWorst; // the farthest the builder was from its path
        int pathsBlocked, startsChecked, startsFar, bottomHits; // the checks of the paths (since the last reset)
        int doorSamples, doorShutAtBeaver, doorStayedOpen; float minBuilderAlpha = 1f; string lastDoorUsed = "";
        int workBeavers = -1, workFree = -1; // what the work of the beavers was when the building started (the checks)
#endif

        // ---- the paths of the builders (BeaverPaths.cs): a beaver comes out of a door of a burrow, walks the graph of the sandy path round every obstacle to the work point
        // beside the building (centred under it), works, and goes back to the same door. Everything is in GameBalance.lodgePaths. ----
        PathGraph lodgeGraph;
        readonly List<LodgePoint>[] builderWays = new List<LodgePoint>[9];
        readonly string[] builderDoors = new string[9];
        readonly string[] builderTargets = new string[9];

        LodgePaths PathData => trips != null && trips.Balance != null && trips.Balance.lodgePaths != null ? trips.Balance.lodgePaths : fallbackPaths ?? (fallbackPaths = new LodgePaths());
        LodgePaths fallbackPaths;

        PathGraph Graph()
        {
            if (lodgeGraph == null)
            {
                var all = new List<LodgePlace>(Places(false));
                all.AddRange(Places(true));
                lodgeGraph = PathGraph.Build(PathData, all);
            }
            return lodgeGraph;
        }

        // k: 0-3 the chambers, 4-8 the burrows.
        string PlaceId(int k)
        {
            LodgePlace[] places = Places(k >= 4);
            int i = k < 4 ? k : k - 4;
            return i < places.Length ? places[i].id : "";
        }

        // Everything the beaver may not walk through now: the buildings and the burrows (also those that are not there yet), the signs of the closed chambers, the title, Back and the numbers.
        List<ScreenBox> PathObstacles()
        {
            var open = new List<bool>();
            for (int c = 0; c < stages.Length; c++) open.Add(stages[c] != LodgeBuildStage.Unknown);
            return PathGraph.LodgeObstacles(Places(false), Places(true), LodgeLayout.Signs(), open);
        }

        // The way of builder k, worked out when it starts: out of the door of burrow 1 (the first burrow; the player always has one, BaseLayout.Houses is at least 1) to the work point.
        // Every beaver of the Great Lodge uses this one door; it is open while a beaver is on the threshold.
        const string DoorBurrow = LodgeWalk.DoorBurrow;

        List<LodgePoint> PlanBuilder(int k, out string doorId)
        {
            PathGraph graph = Graph();
            string target = PlaceId(k);
            doorId = graph.Has("door:" + DoorBurrow) && k - 4 != 0 ? DoorBurrow : null;
            string start = doorId != null ? "door:" + doorId : PathData.gate;
            var way = new List<LodgePoint>();
            if (!graph.Route(start, "work:" + target, PathObstacles(), way))
            {
                // No free way: the beaver is not walked through anything, it is only there at the work point.
                way.Clear();
                if (graph.Has("work:" + target)) { way.Add(graph.Point("work:" + target)); way.Add(graph.Point("work:" + target)); }
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                pathsBlocked++;
#endif
            }
            return PathQuality.Round(way, PathData.cornerRadius);
        }

        // Which way a walking builder is drawn: the same rule as the beavers of the map (WalkFacing: side, back or front, with a hysteresis and a hold, so no flicker at a corner).
        readonly WalkFacing[] builderFacing = new WalkFacing[9];

        Vector2 WalkingFacing(int i, float dx, float dy)
        {
            float hysteresis = SmoothWorld.Instance != null ? SmoothWorld.Instance.Config.turnHysteresis : 1.3f;
            builderFacing[i].Turn(dx, dy, Time.unscaledTime, hysteresis);
            return builderFacing[i].X == 0f && builderFacing[i].Y == 0f ? new Vector2(dx, dy) : new Vector2(builderFacing[i].X, builderFacing[i].Y);
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        string lastFacing = "none";
        /// <summary>How the walking builder was drawn last: "back", "front", "side left" or "side right" ("none" before one walked).</summary>
        public string DevFacing => lastFacing;
#endif

        // ---- the door of burrow 1: the picture NAME_open (the same frame) while a beaver uses it; no fading ----
        readonly DoorGate[] burrowGates = new DoorGate[5];
        readonly Sprite[] burrowClosedPictures = new Sprite[5], burrowOpenPictures = new Sprite[5];
        readonly bool[] exitHeld = new bool[9], returnHeld = new bool[9];
        readonly float[] exitStart = new float[9];

        // The open picture of a burrow that has a door: cut like the closed one (same rectangle, same pivot).
        Sprite OpenPicture(string name, Sprite closedSprite)
        {
            if (closedSprite == null) return null;
            Texture2D texture = SmoothSprites.Load(SmoothSprites.LodgeFolder, name + "_open");
            if (texture == null || texture.width != closedSprite.texture.width || texture.height != closedSprite.texture.height) return null;
            return Sprite.Create(texture, closedSprite.rect, new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
        }

        bool HasDoor(LodgePlace place)
        {
            if (PathData.doorSpots != null) foreach (PathSpot s in PathData.doorSpots) if (s != null && s.id == place.id) return true;
            return false;
        }

        DoorGate GateOf(int burrow)
        {
            if (burrow < 0 || burrow >= burrowGates.Length) return null;
            LodgePlace[] places = Places(true);
            if (burrow >= places.Length || !HasDoor(places[burrow])) return null;
            if (burrowGates[burrow] == null)
            {
                burrowGates[burrow] = new DoorGate();
                if (burrow < houseImages.Count)
                {
                    burrowClosedPictures[burrow] = houseImages[burrow].sprite;
                    burrowOpenPictures[burrow] = OpenPicture(places[burrow].picture, burrowClosedPictures[burrow]);
                }
            }
            return burrowGates[burrow];
        }

        // Every frame: the doors close when it is time, and the picture follows the gate.
        void UpdateDoors()
        {
            double now = Time.unscaledTimeAsDouble;
            for (int r = 0; r < burrowGates.Length; r++)
            {
                DoorGate gate = burrowGates[r];
                if (gate == null) continue;
                gate.Tick(now);
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                if (gate.Open && gate.Users == 0 && gate.CloseAt >= 0.0 && now > gate.CloseAt + 0.25) doorStayedOpen++;
#endif
                Sprite wanted = gate.Open && burrowOpenPictures[r] != null ? burrowOpenPictures[r] : burrowClosedPictures[r];
                if (wanted != null && r < houseImages.Count && houseImages[r].sprite != wanted) houseImages[r].sprite = wanted;
            }
        }

        void ResetDoors()
        {
            for (int r = 0; r < burrowGates.Length; r++)
            {
                if (burrowGates[r] == null) continue;
                burrowGates[r].Reset();
                if (burrowClosedPictures[r] != null && r < houseImages.Count) houseImages[r].sprite = burrowClosedPictures[r];
            }
            for (int i = 0; i < exitHeld.Length; i++)
            {
                exitHeld[i] = false; returnHeld[i] = false;
                if (builders[i] != null) builders[i].gameObject.SetActive(false);
                builderWays[i] = null; builderDoors[i] = null;
            }
        }

        DoorGate GateOfBuilder(int i)
        {
            if (builderLastDoor[i] == null) return null;
            LodgePlace[] places = Places(true);
            for (int p = 0; p < places.Length; p++) if (places[p].id == builderLastDoor[i]) return GateOf(p);
            return null;
        }

        // The beaver comes out of the door: it opens, and is held open until the beaver is far away (or the delay has passed).
        void BuilderDoorStart(int i)
        {
            builderLastDoor[i] = builderDoors[i];
            exitHeld[i] = false; returnHeld[i] = false;
            DoorGate gate = GateOfBuilder(i);
            if (gate == null) return;
            gate.Acquire();
            exitHeld[i] = true;
            exitStart[i] = Time.unscaledTime;
        }

        // Every frame: out = on the way there or working; else on the way back (it opens the door when it is near the threshold).
        void BuilderDoor(int i, bool outbound, Vector2 where)
        {
            DoorGate gate = GateOfBuilder(i);
            PathGraph graph = Graph();
            if (gate == null || !graph.Has("door:" + builderLastDoor[i])) return;
            LodgePoint threshold = graph.Point("door:" + builderLastDoor[i]);
            float distance = PathGraph.Distance(new LodgePoint(where.x, where.y), threshold);
            float closeDistance = PathData.doorCloseDistance * LodgeScreen.FrameHeight;
            double now = Time.unscaledTimeAsDouble;
            if (outbound)
            {
                if (exitHeld[i] && DoorRules.ExitDone(distance, closeDistance, Time.unscaledTime - exitStart[i], PathData.doorCloseDelay)) { gate.Release(now, 0f); exitHeld[i] = false; }
            }
            else if (!returnHeld[i] && DoorRules.ReturnOpens(distance, closeDistance))
            {
                if (exitHeld[i]) { gate.Release(now, 0f); exitHeld[i] = false; }
                gate.Acquire();
                returnHeld[i] = true;
            }
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            doorSamples++;
            if (distance <= closeDistance * 0.5f && !gate.Open) doorShutAtBeaver++;
#endif
        }

        // The beaver is gone (inside, or the screen was closed): what it holds is let go; the door closes after the delay.
        void BuilderDoorLeft(int i)
        {
            DoorGate gate = GateOfBuilder(i);
            if (gate != null)
            {
                double now = Time.unscaledTimeAsDouble;
                if (exitHeld[i]) gate.Release(now, 0f);
                if (returnHeld[i]) gate.Release(now, PathData.doorCloseDelay);
            }
            exitHeld[i] = false; returnHeld[i] = false;
        }
        readonly string[] builderLastDoor = new string[9];

        void BurrowAlpha(int i, float alpha)
        {
            CanvasGroup g = houseImages[i].GetComponent<CanvasGroup>();
            if (g == null) g = houseImages[i].gameObject.AddComponent<CanvasGroup>();
            g.alpha = alpha;
        }

        ScreenBox BurrowArea(int i)
        {
            Image img = houseImages[i];
            ScreenBox box = LodgeScreen.Box(Places(true)[i], img.rectTransform.rect.height / Mathf.Max(1f, img.rectTransform.rect.width));
            float scale = trips != null && trips.Balance != null ? trips.Balance.lodgeDustAreaScale : BuildDustMath.AreaScale;
            return BuildDustMath.Area(box, scale, new ScreenBox(-LodgeScreen.Width * 0.5f, -LodgeScreen.FrameHeight * 0.5f, LodgeScreen.Width, LodgeScreen.FrameHeight));
        }

        // A burrow comes in sight. What the log knows stands as it is. At the first look at the screen everything else stands too (it came while the player was away);
        // one that comes while the player watches waits for the builder beaver.
        void NoticeBurrow(int i)
        {
            if (village == null || village.State == null) return;
            string id = "burrow" + (i + 1);
            if (village.State.Lodge.Known(id)) return;
            if (quietRefresh) village.State.Lodge.MarkBuilt(id);
            else { burrowWaiting[i] = true; BurrowAlpha(i, 0f); }
        }

        // The burrows: one builder beaver at a time (a chamber being built goes first). The burrow is invisible while the beaver walks, then more solid as the work goes on,
        // and stands with a thick cloud of dust when the work is done. Real time, kept in the save like the chambers.
        void UpdateBurrowBuilds()
        {
            if (village == null || village.State == null) return;
            bool busy = false;
            for (int c = 0; c < 4; c++) if (stages[c] == LodgeBuildStage.Building || (builders[c] != null && builders[c].gameObject.activeSelf)) busy = true;
            long now = (long)System.Math.Floor(TripManager.NowSeconds() * 1000.0);
            for (int i = 0; i < burrowStages.Length && i < houseImages.Count; i++)
            {
                if (!houseImages[i].gameObject.activeSelf) continue;
                string id = "burrow" + (i + 1);
                BuildTimes(4 + i, out float walk, out float build);
                float total = LodgeBuildLog.Total(walk, build);
                if (burrowWaiting[i])
                {
                    if (busy) { BurrowAlpha(i, 0f); continue; }
                    burrowWaiting[i] = false;
                    village.StartLodgeBuild(id);
                }
                LodgeBuildStage stage = village.State.Lodge.Stage(id, now, walk, build, out float elapsed);
                if (stage == LodgeBuildStage.Unknown) stage = LodgeBuildStage.Built;
                float alpha = 1f;
                if (stage == LodgeBuildStage.Building) alpha = elapsed < walk ? 0f : Mathf.Lerp(0.05f, 0.6f, Mathf.Clamp01((elapsed - walk) / Mathf.Max(0.01f, total - walk)));
                else if (stage == LodgeBuildStage.Appearing) alpha = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01((elapsed - total) / LodgeBuildLog.AppearSeconds));
                BurrowAlpha(i, alpha);
                if (burrowStages[i] == LodgeBuildStage.Building && stage != LodgeBuildStage.Building && EnsureDust() != null)
                    lodgeDust.Burst(4 + i, BurrowArea(i), trips != null && trips.Balance != null ? trips.Balance.lodgeDustBurst : 20);
                burrowStages[i] = stage;
                if (stage == LodgeBuildStage.Building) busy = true;
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                if (stage == LodgeBuildStage.Building && workBeavers < 0 && trips != null && trips.Logic != null) { workBeavers = trips.Logic.Beavers.Count; workFree = trips.FreeSlots; }
#endif
                MoveBuilder(4 + i, elapsed, walk, total, stage);
            }
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            if (!busy) { workBeavers = -1; workFree = -1; } // the next building counts its work from its own start
#endif
        }

        // The seconds of the walk follow from the length of the way (constant speed, at most 6 s), the same whichever burrow it starts from.
        void BuildTimes(int k, out float walk, out float build) => village.LodgeTimes(k, out walk, out build);

        bool BuildingUsable(int index)
        {
            if (index < 0 || index >= stages.Length || village == null || village.State == null) return false;
            return stages[index] >= LodgeBuildStage.Appearing;
        }

        // Starts the building when the player first sees the chamber open, and moves the builder, the dust and the appearing of the building.
        LodgeBuildStage UpdateBuild(int i, ChamberDef chamber)
        {
            if (village.State == null || i >= stages.Length) return LodgeBuildStage.Built;
            long now = (long)System.Math.Floor(TripManager.NowSeconds() * 1000.0);
            if (!village.State.Lodge.Known(chamber.id)) village.StartLodgeBuild(chamber.id);
            BuildTimes(i, out float walk, out float build);
            LodgeBuildStage stage = village.State.Lodge.Stage(chamber.id, now, walk, build, out float elapsed);
            float total = LodgeBuildLog.Total(walk, build);
            Image plate = chamberPlates[i];
            CanvasGroup group = plate.GetComponent<CanvasGroup>();
            if (group == null) group = plate.gameObject.AddComponent<CanvasGroup>();
            group.alpha = stage == LodgeBuildStage.Appearing ? Mathf.Clamp01((elapsed - total) / LodgeBuildLog.AppearSeconds) : 1f;
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            if (stage == LodgeBuildStage.Building && workBeavers < 0 && trips != null && trips.Logic != null) { workBeavers = trips.Logic.Beavers.Count; workFree = trips.FreeSlots; }
#endif
            // The building appears with a cloud of dust, when it is seen being finished.
            if (stages[i] == LodgeBuildStage.Building && stage != LodgeBuildStage.Building && houseImages.Count > 0 && EnsureDust() != null)
                lodgeDust.Burst(i, DustArea(i), trips != null && trips.Balance != null ? trips.Balance.lodgeDustBurst : 20);
            stages[i] = stage;
            MoveBuilder(i, elapsed, walk, total, stage);
            return stage;
        }

        // The box of the building made bigger around its middle (GameBalance.lodgeDustAreaScale), kept in the screen.
        ScreenBox DustArea(int i)
        {
            if (i >= 4) return BurrowArea(i - 4);
            Image plate = chamberPlates[i];
            ScreenBox box = LodgeScreen.Box(Places(false)[i], plate.rectTransform.rect.height / Mathf.Max(1f, plate.rectTransform.rect.width));
            float scale = trips != null && trips.Balance != null ? trips.Balance.lodgeDustAreaScale : 1.12f;
            return BuildDustMath.Area(box, scale, new ScreenBox(-LodgeScreen.Width * 0.5f, -LodgeScreen.FrameHeight * 0.5f, LodgeScreen.Width, LodgeScreen.FrameHeight));
        }

        LodgeDust EnsureDust()
        {
            if (lodgeDust != null) return lodgeDust;
            SmoothWorld world = SmoothWorld.Instance;
            if (world == null || world.DustSprites == null || world.DustSprites.Length == 0 || dustRoot == null) return null;
            GameBalanceData b = trips != null ? trips.Balance : null;
            lodgeDust = new LodgeDust(dustRoot, world.Config.dust, world.DustSprites, b != null ? b.lodgeDustMaxPuffs : 60, b != null ? b.lodgeDustUnit : 120f, b != null ? b.lodgeDustSettleSeconds : 1f);
            return lodgeDust;
        }

        void MoveBuilder(int i, float elapsed, float walk, float total, LodgeBuildStage stage)
        {
            // The beaver is there from the start of the walk until it is back in its burrow (the walk again), while the player watches. It is whole (no fading):
            // it appears on the threshold of the door, which is open, and it vanishes at once on the threshold when it comes back.
            bool shown = total > 0f && elapsed < total + walk && stage != LodgeBuildStage.Unknown && elapsed != float.MaxValue;
            if (builders[i] == null)
            {
                if (!shown) return;
                builders[i] = UiKit.MakePicture("Builder" + i, lodgeBox, null, new Vector2(BuilderHeight * BuilderBox, BuilderHeight), Vector2.zero, 0f);
                builders[i].raycastTarget = false;
                builders[i].preserveAspect = true;
                builders[i].rectTransform.pivot = new Vector2(0.5f, 0f);
                SmoothBeaverArt.TryLoad();
                builders[i].gameObject.SetActive(false);
            }
            bool wasShown = builders[i].gameObject.activeSelf;
            if (!shown)
            {
                builders[i].gameObject.SetActive(false);
                if (wasShown) BuilderDoorLeft(i);
                builderWays[i] = null;
                builderDoors[i] = null;
                return;
            }
            bool starting = !wasShown || builderWays[i] == null;
            if (starting) { builderWays[i] = PlanBuilder(i, out builderDoors[i]); BuilderDoorStart(i); builderFacing[i] = default; }
            builders[i].gameObject.SetActive(true);
            List<LodgePoint> path = builderWays[i];
            float length = LodgeScreen.PathLength(path);
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            if (starting && walk > 0f) lastBuilderSpeed = length / walk;
#endif
            BeaverState state;
            Vector2 where, facing;
            float time;
            bool outbound = elapsed < total;
            if (outbound) // there (the walk) and the work
            {
                float k = walk > 0f ? Mathf.Clamp01(elapsed / walk) : 1f;
                LodgePoint p = LodgeScreen.PointAt(path, length * k, out float dx, out float dy);
                where = new Vector2(p.X, p.Y);
                bool working = elapsed >= walk;
                // At the work it stands facing the building: up the screen, or sideways when it came along the path from the side.
                LodgeScreen.PointAt(path, length, out float ex, out float ey);
                Vector2 approach = new Vector2(ex, ey);
                facing = working ? (Mathf.Abs(approach.x) > Mathf.Abs(approach.y) ? new Vector2(Mathf.Sign(approach.x), 0f) : Vector2.up) : WalkingFacing(i, dx, dy);
                state = working ? BeaverState.Chop : BeaverState.Walk;
                time = working ? elapsed - walk : elapsed;
            }
            else // back along the same way
            {
                float k = walk > 0f ? Mathf.Clamp01((elapsed - total) / walk) : 1f;
                LodgePoint p = LodgeScreen.PointAt(path, length * (1f - k), out float dx, out float dy);
                where = new Vector2(p.X, p.Y);
                facing = WalkingFacing(i, -dx, -dy);
                state = BeaverState.Walk;
                time = elapsed - total;
            }
            BuilderDoor(i, outbound, where);
            if (!outbound && walk > 0f && elapsed - total >= walk * 0.999f) { builders[i].gameObject.SetActive(false); BuilderDoorLeft(i); builderWays[i] = null; return; } // in at the door
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            pathWorst = Mathf.Max(pathWorst, LodgeScreen.DistanceToPath(path, where.x, where.y));
            PathGraph graph = Graph();
            if (starting)
            {
                float far = builderDoors[i] != null && graph.Has("door:" + builderDoors[i]) ? PathGraph.Distance(new LodgePoint(where.x, where.y), graph.Point("door:" + builderDoors[i])) : -1f;
                startsChecked++;
                if (far < 0f || far > 0.02f * LodgeScreen.Width) startsFar++;
                if (builderDoors[i] != null) lastDoorUsed = builderDoors[i];
            }
            float bottom = -LodgeScreen.FrameHeight * 0.5f + PathData.bottomMargin * LodgeScreen.FrameHeight;
            if (where.y < bottom && graph.DistanceToPaths(where.x, where.y) > 6f) bottomHits++;
#endif
            // Dust over the work: the same as over a bridge, thickest in the middle of the work.
            if (state == BeaverState.Chop && stage == LodgeBuildStage.Building && EnsureDust() != null)
                lodgeDust.Emit(i, DustArea(i), Mathf.Clamp01((elapsed - walk) / Mathf.Max(0.01f, total - walk)), Time.unscaledDeltaTime);
            builders[i].rectTransform.anchoredPosition = where;
            BeaverFrame frame = BeaverFrames.Choose(state, facing.x, facing.y, time);
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            if (state == BeaverState.Walk) lastFacing = BeaverFrames.Name(frame);
#endif
            Sprite sprite = SmoothBeaverArt.TryLoad() ? SmoothBeaverArt.Get(frame.Sheet, frame.Cell) : null;
            builders[i].sprite = sprite;
            builders[i].color = sprite == null ? new Color(0.5f, 0.32f, 0.16f, 1f) : Color.white;
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            minBuilderAlpha = Mathf.Min(minBuilderAlpha, builders[i].color.a);
#endif
            builders[i].rectTransform.localScale = new Vector3(frame.FlipX ? -1f : 1f, 1f, 1f);
        }

        // A short cloud of dust where a house appears: small round puffs that grow and fade (a few tenths of a second).
        void SpawnDust(ScreenBox at, RectTransform parent)
        {
            if (puffSprite == null)
            {
                var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16f, 16f)) / 16f;
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1.4f - d * 1.4f)));
                    }
                texture.Apply();
                puffSprite = Sprite.Create(texture, new Rect(0f, 0f, 32f, 32f), new Vector2(0.5f, 0.5f), 100f);
            }
            for (int i = 0; i < 5; i++)
            {
                Image image = UiKit.MakePicture("Dust" + i, parent, puffSprite, new Vector2(40f, 40f), new Vector2(at.X + at.Width * (0.1f + 0.2f * i), at.Y + 12f));
                image.raycastTarget = false;
                image.color = new Color(0.82f, 0.74f, 0.6f, 0.85f);
                puffs.Add(new Puff { image = image });
            }
        }

        void AnimateDust()
        {
            if (lodgeDust != null) lodgeDust.Tick(Time.unscaledDeltaTime);
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                Puff p = puffs[i];
                p.age += Time.unscaledDeltaTime;
                float t = p.age / 0.7f;
                if (p.image == null || t >= 1f)
                {
                    if (p.image != null) Destroy(p.image.gameObject);
                    puffs.RemoveAt(i);
                    continue;
                }
                p.image.rectTransform.sizeDelta = Vector2.one * (40f + 90f * t);
                p.image.rectTransform.anchoredPosition += new Vector2(0f, 60f * Time.unscaledDeltaTime);
                p.image.color = new Color(0.82f, 0.74f, 0.6f, 0.85f * (1f - t));
            }
        }

        // ---- a source that is not open yet ----

        void BuildSourcePanel(Transform canvas)
        {
            sourcePanel = Dim("SourceDim", canvas);
            Transform box = UiKit.MakePicture("SourcePanel", sourcePanel.transform, UiSkin.PlainWindow, new Vector2(760f, 440f), Vector2.zero, 80f, true).transform;
            sourceText = Text(box, "Text", 52, new Vector2(620f, 180f), new Vector2(0f, 50f));
            Btn(box, "CloseButton", Texts.Get("common.close"), ButtonSkin.Brown, new Vector2(300f, WindowGaps.Source.ButtonHeight), new Vector2(0f, WindowGaps.Source.ButtonY), 42, out _)
                .onClick.AddListener(Close);
        }

        /// <summary>A tap on a source that trips cannot fetch from yet: the bridge it needs.</summary>
        public void ShowSource(SourceDef def)
        {
            if (def == null || IsOpen || AnotherOpen()) return;
            IsOpen = true;
            sourceText.text = Texts.Get("source." + def.id) + "\n" + SignText.NoWidow(Texts.Get("village.locked", 1)); // "bridge" never stands alone
            sourcePanel.SetActive(true);
        }

        // ---- the Forester's Nursery ----

        TMP_Text foresterTitle, foresterAbout, foresterStatus, foresterBuildLabel;
        readonly List<TMP_Text> foresterRows = new List<TMP_Text>();
        Button foresterBuild;

        void BuildForesterPanel(Transform canvas)
        {
            foresterPanel = Dim("ForesterDim", canvas);
            WindowSpec spec = WindowGaps.Forester;
            Transform box = UiKit.MakePicture(spec.Name, foresterPanel.transform, UiSkin.PlainWindow, new Vector2(spec.Width, spec.Height), Vector2.zero, 80f, true).transform;
            foresterTitle = Text(box, "Title", 56, new Vector2(900f, spec.TitleHeight), new Vector2(0f, spec.TitleY));
            foresterAbout = Text(box, "About", 34, new Vector2(900f, 80f), new Vector2(0f, 236f));
            for (int i = 0; i < Lines; i++)
                foresterRows.Add(Text(box, "Row" + i, 36, new Vector2(900f, WindowGaps.PlotRowHeight), new Vector2(0f, WindowGaps.PlotRowFirst - i * WindowGaps.PlotRowPitch), TextAnchor.MiddleLeft));
            foresterStatus = Text(box, "Status", 34, new Vector2(900f, WindowGaps.PlotStatusHeight), new Vector2(0f, WindowGaps.PlotStatusY));
            foresterBuild = ForesterButton(box, "BuildButton", ButtonSkin.Green, 0, out foresterBuildLabel);
            foresterBuild.onClick.AddListener(() => { if (forester.TryBuild()) Close(); });
            Button send = ForesterButton(box, "SendBeaversButton", ButtonSkin.Green, 1, out TMP_Text sendLabel);
            sendLabel.text = Texts.Get("forester.send");
            send.onClick.AddListener(() =>
            {
                Close();
                if (TripWindows.Instance != null) TripWindows.Instance.ShowSend(ResourceType.Wood);
            });
            Button close = ForesterButton(box, "CloseButton", ButtonSkin.Brown, 2, out TMP_Text closeLabel);
            closeLabel.text = Texts.Get("common.close");
            close.onClick.AddListener(Close);
        }

        static Button ForesterButton(Transform box, string name, ButtonSkin skin, int place, out TMP_Text label)
        {
            WindowSpec spec = WindowGaps.Forester;
            return Btn(box, name, "", skin, new Vector2(spec.Buttons[place][1], spec.ButtonHeight), new Vector2(spec.Buttons[place][0], spec.ButtonY), 38, out label);
        }

        /// <summary>A tap on the Forester's Nursery (or on its sign before it is built).</summary>
        public void ShowForester()
        {
            if (IsOpen || AnotherOpen()) return;
            IsOpen = true;
            foresterPanel.SetActive(true);
            RefreshForester();
        }

        void RefreshForester()
        {
            ForesterData data = forester.Data;
            ForesterRules rules = forester.Rules;
            int next = ForesterLogic.Next(data, rules);
            foresterTitle.text = data.level > 0 ? Texts.Get("forester.titleLevel", data.level) : Texts.Get("forester.title");
            foresterAbout.text = Texts.Get("forester.about");

            int used = 0;
            foresterRows[used++].text = Texts.Get("forester.workplaces", NowNext(data.level, next, l => rules.Workplaces[l - 1].ToString()));
            foresterRows[used++].text = Texts.Get("forester.wood", NowNext(data.level, next, l => NumberFormatter.Format(System.Math.Round(rules.WoodFactors[l - 1] * 100.0))));
            foresterRows[used++].text = Texts.Get("forester.time", NowNext(data.level, next, l => TimeFormatter.Format(System.Math.Round(forester.TripSeconds * rules.TimeFactors[l - 1]))));
            if (next > 0 && !data.Working)
            {
                int player = rules.PlayerLevels[next - 1];
                foresterRows[used++].text = Paint(forester.PlayerLevel >= player, Texts.Get("forester.playerLevel", player));
                foreach (OrderRequirement c in rules.Cost(next))
                {
                    double have = forester.Store.Get(c.resource);
                    foresterRows[used++].text = Paint(have >= c.amount, c.resource + ": " + NumberFormatter.Format(have) + " / " + NumberFormatter.Format(c.amount));
                }
            }
            for (int i = used; i < foresterRows.Count; i++) foresterRows[i].text = "";

            foresterStatus.text = data.Working ? Texts.Get(data.level > 0 ? "forester.upgrading" : "village.building", TimeFormatter.Format(forester.Remaining))
                : next == 0 ? Texts.Get("forester.max") : "";
            foresterBuildLabel.text = Texts.Get(data.level > 0 ? "forester.upgrade" : "village.build");
            foresterBuild.gameObject.SetActive(next > 0 && !data.Working);
            foresterBuild.interactable = forester.WhyNot == null;
        }

        // "2 -> 3" with the arrow of the texts; only the one that exists when it is not built or at the highest level.
        static string NowNext(int level, int next, System.Func<int, string> value) =>
            level > 0 && next > 0 ? Texts.Get("forester.next", value(level), value(next)) : value(level > 0 ? level : next);

        // ---- quests ----

        void BuildQuestPanel(Transform canvas)
        {
            questPanel = Dim("QuestDim", canvas);
            Transform box = UiKit.MakePicture("QuestPanel", questPanel.transform, UiSkin.PlainWindow, new Vector2(WindowGaps.Quests.Width, WindowGaps.Quests.Height), Vector2.zero, 80f, true).transform;
            Text(box, "Title", 52, new Vector2(900f, WindowGaps.QuestHeadHeight), new Vector2(0f, WindowGaps.QuestTitleY)).text = Texts.Get("quests.title");
            for (int i = 0; i < village.State.Quests.Count; i++)
            {
                float y = WindowGaps.QuestFirstRow - i * WindowGaps.QuestRowPitch;
                // A ground for the rows that are not open yet, and a padlock: they are plainly "locked", yet dark on light.
                RectTransform back = UiKit.MakeImage("QuestRowBack" + i, box, Color.clear, new Vector2(1040f, WindowGaps.QuestRowPitch - 4f), new Vector2(0.5f, 0.5f), new Vector2(10f, y + 1f), false);
                questBacks.Add(back.GetComponent<Image>());
                Image padlock = UiKit.MakePicture("QuestLock" + i, box, UiSkin.Padlock, new Vector2(34f, 40f), new Vector2(-515f, y + 1f));
                padlock.gameObject.SetActive(false);
                questLocks.Add(padlock);
                questTitles.Add(Text(box, "QuestTitle" + i, 28, new Vector2(960f, WindowGaps.QuestTitleHeight), new Vector2(30f, y + WindowGaps.QuestTitleHeight * 0.5f), TextAnchor.MiddleLeft));
                TMP_Text detail = Text(box, "QuestText" + i, 22, new Vector2(960f, WindowGaps.QuestDetailHeight), new Vector2(30f, y - WindowGaps.QuestDetailHeight * 0.5f), TextAnchor.MiddleLeft);
                detail.enableAutoSizing = false; // 22 points, one line: the requirements are listed with commas
                detail.textWrappingMode = TextWrappingModes.NoWrap;
                detail.overflowMode = TextOverflowModes.Ellipsis;
                questTexts.Add(detail);
            }
            Btn(box, "CloseButton", Texts.Get("common.close"), ButtonSkin.Brown, new Vector2(300f, WindowGaps.Quests.ButtonHeight), new Vector2(0f, WindowGaps.Quests.ButtonY), 42, out _)
                .onClick.AddListener(Close);
        }

        void ShowQuests()
        {
            if (IsOpen || AnotherOpen()) return;
            IsOpen = true;
            questPanel.SetActive(true);
            RefreshQuests();
        }

        void RefreshQuests()
        {
            IList<QuestDef> quests = village.State.Quests;
            int bridge = village.BridgeLevel;
            for (int i = 0; i < questTitles.Count; i++)
            {
                QuestDef q = quests[i];
                QuestStatus status = village.State.Status(q);
                string state = status == QuestStatus.Done ? "<color=" + Green + ">" + Texts.Get("quests.done") + "</color>"
                    : status == QuestStatus.Active ? Texts.Get("quests.progress", q.goals.FindAll(g => village.State.Met(g, bridge)).Count, q.goals.Count)
                    : Texts.Get("quests.locked");
                // The open quest: its requirements in one line, separated by commas; the reward at the end of the title.
                string head = (i + 1) + ". " + Texts.Get("quest." + q.id + ".title") + "  -  " + state;
                if (status != QuestStatus.Done) head += "   <size=80%>" + Reward(q) + "</size>";
                questTitles[i].text = head;

                string detail;
                if (status == QuestStatus.Active)
                {
                    var goals = new List<string>();
                    foreach (Requirement g in q.goals) goals.Add(Paint(village.State.Met(g, bridge), RequirementText(g)));
                    detail = string.Join(Texts.Get("quests.separator"), goals);
                }
                else detail = Texts.Get("quest." + q.id + ".text");
                questTexts[i].text = detail;
                bool locked = status == QuestStatus.Locked;
                float[] ink = WindowGaps.QuestLockedInk, back = WindowGaps.QuestLockedBack;
                Color text = locked ? new Color(ink[0], ink[1], ink[2], 1f) : UiKit.Ink;
                questTitles[i].color = text;
                questTexts[i].color = text;
                questBacks[i].color = locked ? new Color(back[0], back[1], back[2], 1f) : Color.clear;
                questLocks[i].gameObject.SetActive(locked);
            }
        }

        static string Reward(QuestDef q)
        {
            var text = new StringBuilder("(+").Append(NumberFormatter.Format(q.xpReward)).Append(" XP");
            foreach (OrderRequirement r in q.rewards)
                text.Append(", +").Append(NumberFormatter.Format(r.amount)).Append(' ').Append(r.resource);
            return text.Append(')').ToString();
        }

        // ---- shared ----

        static bool AnotherOpen() => TripWindows.IsOpen || ProgressUI.IsOpen || MarketUI.IsOpen || StorageUI.IsOpen;

        void Close()
        {
            plotPanel.SetActive(false);
            questPanel.SetActive(false);
            lodgePanel.SetActive(false);
            constructionPanel.SetActive(false);
            sourcePanel.SetActive(false);
            foresterPanel.SetActive(false);
            shown = null;
            IsOpen = false;
        }

        void Update()
        {
            if (!IsOpen) return;
            if (plotPanel.activeSelf && shown != null) RefreshPlot(); // timers and amounts change
            if (foresterPanel.activeSelf) RefreshForester();
            if (questPanel.activeSelf) RefreshQuests();
            if (lodgePanel.activeSelf) { RefreshLodge(); AnimateDust(); }
            if (lodgePanel.activeSelf) UpdateDoors();
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            ShowPathLines();
#endif
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        // The "Paths" button of the dev panel on the Great Lodge screen: the paths of the builder beavers as lines (magenta), the nodes (yellow), the doors (green) and the work points (cyan);
        // with "Path names" each node has its name and its place (fractions of the picture, x from the left, y from the top). With the grid or without it.
        RectTransform pathLines;
        PathGraph pathLinesFor;
        bool pathNamesFor;

        /// <summary>The lines of the paths are drawn on the Great Lodge screen now (for the scenarios).</summary>
        public bool DevPathsDrawn => pathLines != null && pathLines.gameObject.activeSelf;

        void ShowPathLines()
        {
            bool on = DevView.PathsShown && lodgePanel.activeSelf && lodgeBox != null && trips != null && trips.Balance != null;
            if (!on) { if (pathLines != null) pathLines.gameObject.SetActive(false); return; }
            PathGraph graph = Graph();
            if (pathLines == null || pathLinesFor != graph || pathNamesFor != DevView.PathNamesShown)
            {
                pathNamesFor = DevView.PathNamesShown;
                if (pathLines != null) Destroy(pathLines.gameObject);
                var centre = new Vector2(0.5f, 0.5f);
                pathLines = UiKit.MakeImage("DevPathLines", lodgeBox, new Color(0f, 0f, 0f, 0f), new Vector2(1f, 1f), centre, Vector2.zero, false);
                pathLines.GetComponent<Image>().raycastTarget = false;
                pathLinesFor = graph;
                List<ScreenBox> blockers = PathObstacles();
                for (int ei = 0; ei < graph.Edges.Count; ei++)
                {
                    int[] e = graph.Edges[ei];
                    LodgePoint a = graph.Points[e[0]], b = graph.Points[e[1]];
                    float dx = b.X - a.X, dy = b.Y - a.Y;
                    // A piece that an obstacle blocks is drawn pale: no beaver walks it.
                    RectTransform line = UiKit.MakeImage("PathPiece", pathLines, graph.Free(ei, blockers) ? new Color(1f, 0f, 1f, 0.9f) : new Color(1f, 0f, 1f, 0.25f), new Vector2(Mathf.Sqrt(dx * dx + dy * dy), 5f), centre, new Vector2((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f), false);
                    line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
                    line.GetComponent<Image>().raycastTarget = false;
                }
                for (int i = 0; i < graph.Ids.Count; i++)
                {
                    string id = graph.Ids[i];
                    Color color = id.StartsWith("door:") ? new Color(0.2f, 1f, 0.2f, 1f) : id.StartsWith("work:") ? new Color(0f, 1f, 1f, 1f) : new Color(1f, 0.9f, 0f, 1f);
                    RectTransform dot = UiKit.MakeImage("PathNode " + id, pathLines, color, new Vector2(14f, 14f), centre, new Vector2(graph.Points[i].X, graph.Points[i].Y), false);
                    dot.GetComponent<Image>().raycastTarget = false;
                    if (DevView.PathNamesShown && !id.StartsWith("door:") && !id.StartsWith("work:"))
                    {
                        string where = id + " (" + (graph.Points[i].X / LodgeScreen.Width + 0.5f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + ", " + (0.5f - graph.Points[i].Y / LodgeScreen.Height).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + ")";
                        TMP_Text name = UiKit.MakeText("PathName " + id, pathLines, where, 22, new Color(1f, 0.95f, 0.4f, 1f), new Vector2(300f, 30f), new Vector2(0f, 0f), new Vector2(graph.Points[i].X + 10f, graph.Points[i].Y + 8f), TextAnchor.LowerLeft);
                        name.raycastTarget = false;
                    }
                }
            }
            pathLines.gameObject.SetActive(true);
            pathLines.SetAsLastSibling();
        }
#endif
    }
}
