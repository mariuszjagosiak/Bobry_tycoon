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

        GameObject plotPanel, questPanel, lodgePanel, sourcePanel;
        TMP_Text sourceText;
        TMP_Text plotTitle, plotAbout, plotStatus;
        readonly List<TMP_Text> chamberStates = new List<TMP_Text>();
        readonly List<Image> chamberLocks = new List<Image>(); // the padlock of a chamber that is not open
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

        public void Init(VillageManager manager)
        {
            village = manager;
            UiKit.EnsureEventSystem();

            // Like the storage button: under the order panel, the window above it.
            Transform buttonCanvas = UiKit.MakeCanvas("QuestsButtonCanvas", transform, 890);
            Button button = UiKit.MakeButton("QuestsButton", buttonCanvas, Texts.Get("quests.button"), ButtonSkin.Brown,
                new Vector2(280f, 110f), Vector2.zero, new Vector2(990f, 45f), 46, out _);
            button.onClick.AddListener(ShowQuests);

            Transform canvas = UiKit.MakeCanvas("VillagePanelCanvas", transform, 960);
            BuildPlotPanel(canvas);
            BuildQuestPanel(canvas);
            BuildSourcePanel(canvas);
            BuildLodgePanel(canvas); // over the plot window: its links open it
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
        public bool DevLodgeOpen => lodgePanel != null && lodgePanel.activeInHierarchy;
        public int DevChambers => chamberStates.Count;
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

        // ---- the Great Lodge ----

        /// <summary>A tap on the Great Lodge on the map.</summary>
        public void ShowLodge()
        {
            if (IsOpen || AnotherOpen()) return;
            OpenScreen(VillageScreen.Academy);
        }

        /// <summary>
        /// The ONE place the "Workshop" and "Academy" links (and the lodge itself) lead through. All chambers
        /// are on one screen for now. Change the target here.
        /// </summary>
        public void OpenScreen(VillageScreen screen)
        {
            IsOpen = true;
            lodgePanel.SetActive(true);
            RefreshLodge();
        }

        // Back to the plot window if the screen was opened over it.
        void CloseLodge()
        {
            lodgePanel.SetActive(false);
            if (!plotPanel.activeSelf) Close();
        }

        void BuildLodgePanel(Transform canvas)
        {
            lodgePanel = Dim("LodgeDim", canvas);
            Transform box = UiKit.MakePicture("LodgePanel", lodgePanel.transform, UiSkin.PlainWindow, new Vector2(1300f, 940f), Vector2.zero, 80f, true).transform;
            Text(box, "Title", 56, new Vector2(900f, WindowGaps.LodgeTitleHeight), new Vector2(0f, WindowGaps.LodgeTitleY)).text = Texts.Get("lodge.title");
            List<ChamberDef> chambers = VillageDefaults.Chambers();
            for (int i = 0; i < chambers.Count; i++)
            {
                float y = WindowGaps.LodgeFirstRow - i * 150f;
                string key = "chamber." + chambers[i].id;
                Text(box, "Name" + i, 40, new Vector2(560f, 50f), new Vector2(-270f, y + 30f), TextAnchor.MiddleLeft).text = Texts.Get(key);
                // A chamber that is closed says what opens it, with a padlock at the end of the line.
                chamberStates.Add(Text(box, "State" + i, 32, new Vector2(520f, 50f), new Vector2(262f, y + 30f), TextAnchor.MiddleRight));
                Image lodgeLock = UiKit.MakePicture("ChamberLock" + i, box, UiSkin.Padlock, new Vector2(34f, 40f), new Vector2(548f, y + 30f));
                chamberLocks.Add(lodgeLock);
                Text(box, "About" + i, 30, new Vector2(820f, 46f), new Vector2(-140f, y - 25f), TextAnchor.MiddleLeft).text = Texts.Get(key + ".about");
            }
            Btn(box, "CloseButton", Texts.Get("common.close"), ButtonSkin.Brown, new Vector2(300f, WindowGaps.Lodge.ButtonHeight), new Vector2(0f, WindowGaps.Lodge.ButtonY), 42, out _)
                .onClick.AddListener(CloseLodge);
        }

        void RefreshLodge()
        {
            List<ChamberDef> chambers = VillageDefaults.Chambers();
            int level = village.PlayerLevel, land = village.LandPercent;
            for (int i = 0; i < chambers.Count; i++)
            {
                ChamberDef c = chambers[i];
                bool open = c.Open(level, land);
                chamberLocks[i].gameObject.SetActive(!open);
                chamberStates[i].text = Paint(open, open ? Texts.Get("lodge.unlocked")
                    : c.landPercent > 0 ? Texts.Get("lodge.lockedLand", c.landPercent) : Texts.Get("lodge.lockedLevel", c.playerLevel));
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
            sourcePanel.SetActive(false);
            shown = null;
            IsOpen = false;
        }

        void Update()
        {
            if (!IsOpen) return;
            if (plotPanel.activeSelf && shown != null) RefreshPlot(); // timers and amounts change
            if (questPanel.activeSelf) RefreshQuests();
            if (lodgePanel.activeSelf) RefreshLodge();
        }
    }
}
