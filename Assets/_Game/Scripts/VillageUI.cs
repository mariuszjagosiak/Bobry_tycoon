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

        GameObject plotPanel, questPanel, lodgePanel, sourcePanel, constructionPanel;
        TripManager trips;
        readonly List<Image> houseImages = new List<Image>();
        readonly List<Puff> puffs = new List<Puff>();
        TMP_Text beaversText, housesText;
        RectTransform lodgeBox;
        int housesShown;
        readonly CameraBookmark bookmark = new CameraBookmark();
        static Sprite puffSprite;

        class Puff
        {
            public Image image;
            public float age;
        }
        TMP_Text sourceText;
        TMP_Text plotTitle, plotAbout, plotStatus;
        readonly List<TMP_Text> chamberStates = new List<TMP_Text>();
        readonly List<Image> chamberPlates = new List<Image>();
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
        public bool DevLodgeOpen => lodgePanel != null && lodgePanel.activeInHierarchy;
        public int DevChambers => chamberStates.Count;
        public int DevHouses => lodgePanel != null && lodgePanel.activeInHierarchy ? houseImages.FindAll(h => h.gameObject.activeSelf).Count : 0;
        public bool DevConstruction => constructionPanel != null && constructionPanel.activeInHierarchy;
        public List<KeyValuePair<string, ScreenBox>> DevScreenBoxes => LodgeScreen.Boxes(DevHouses);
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
            Camera view = Camera.main;
            if (view != null && !lodgePanel.activeSelf) bookmark.Save(view.transform.position.x, view.transform.position.y, view.orthographicSize);
            IsOpen = true;
            lodgePanel.SetActive(true);
            foreach (Image h in houseImages) h.gameObject.SetActive(false); // every house of the entry comes with dust
            housesShown = -1;
            RefreshLodge();
        }

        // Back: to the plot window if the screen was opened over it, else to the map, the camera where it was.
        void CloseLodge()
        {
            constructionPanel.SetActive(false);
            lodgePanel.SetActive(false);
            foreach (Puff p in puffs) if (p.image != null) Destroy(p.image.gameObject);
            puffs.Clear();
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
            RectTransform back = UiKit.MakeImage("LodgeDim", canvas, new Color(0.13f, 0.2f, 0.19f, 1f), Vector2.zero, middle, Vector2.zero, true);
            UiKit.Stretch(back);
            back.gameObject.SetActive(false);
            lodgePanel = back.gameObject;
            // The screen itself keeps the size of the reference canvas whatever the shape of the phone; its name is the one the window checks look for.
            Transform box = UiKit.MakeImage("LodgeScreen", lodgePanel.transform, Color.clear, new Vector2(LodgeScreen.Width, LodgeScreen.Height), middle, Vector2.zero, false);
            Text(box, "Title", (int)LodgeScreen.TitleFont, LodgeScreen.Title(), Centre).text = Texts.Get("lodge.title");
            List<ChamberDef> chambers = VillageDefaults.Chambers();
            for (int i = 0; i < chambers.Count; i++)
            {
                ScreenBox tile = LodgeScreen.Tile(i);
                string key = "chamber." + chambers[i].id;
                Image plate = UiKit.MakePicture("Building" + i, box, UiSkin.PlainWindow, new Vector2(tile.Width, tile.Height), Centre(tile), 30f, true);
                var button = plate.gameObject.AddComponent<Button>();
                button.targetGraphic = plate;
                int index = i;
                button.onClick.AddListener(() => OpenBuilding(index));
                chamberPlates.Add(plate);
                Text(plate.transform, "Name" + i, LodgeScreen.NameFont, new Vector2(tile.Width - 40f, 90f), new Vector2(0f, 60f)).text = Texts.Get(key);
                chamberStates.Add(Text(plate.transform, "State" + i, LodgeScreen.StateFont, new Vector2(tile.Width - 40f, 90f), new Vector2(0f, -50f)));
                chamberLocks.Add(UiKit.MakePicture("ChamberLock" + i, plate.transform, UiSkin.Padlock, new Vector2(52f, 62f), new Vector2(tile.Width * 0.5f - 52f, tile.Height * 0.5f - 62f)));
            }
            Btn(box, "BackButton", Texts.Get("lodge.back"), ButtonSkin.Brown, new Vector2(LodgeScreen.BackWidth, LodgeScreen.BackHeight), Centre(LodgeScreen.Back()), 54, out _)
                .onClick.AddListener(CloseLodge);
            // Dark letters on a paper plate, as on the windows: no outline, a strong contrast.
            UiKit.MakePicture("BeaversPlate", box, UiSkin.PlainWindow, new Vector2(LodgeScreen.LabelWidth, LodgeScreen.LabelHeight), Centre(LodgeScreen.Beavers()), 20f);
            UiKit.MakePicture("HousesPlate", box, UiSkin.PlainWindow, new Vector2(LodgeScreen.LabelWidth, LodgeScreen.LabelHeight), Centre(LodgeScreen.Houses()), 20f);
            beaversText = Text(box, "Beavers", (int)LodgeScreen.LabelFont, LodgeScreen.Beavers(), Centre);
            housesText = Text(box, "Houses", (int)LodgeScreen.LabelFont, LodgeScreen.Houses(), Centre);
            lodgeBox = (RectTransform)box;
            Sprite house = VillageVisuals.HousePicture(1f);
            for (int i = 0; i < BaseLayout.MaxHouses; i++)
            {
                ScreenBox slot = LodgeScreen.House(i);
                Image picture = UiKit.MakePicture("BeaverHouse" + i, box, house, new Vector2(slot.Width, slot.Height), Centre(slot));
                picture.raycastTarget = false; // the houses are not tappable
                picture.gameObject.SetActive(false);
                houseImages.Add(picture);
            }
        }

        static TMP_Text Text(Transform parent, string name, int size, ScreenBox box, System.Func<ScreenBox, Vector2> centre) =>
            Text(parent, name, size, new Vector2(box.Width, box.Height), centre(box));

        void OpenBuilding(int index)
        {
            ChamberDef chamber = VillageDefaults.Chambers()[index];
            if (LodgeScreen.StateOf(chamber, village.PlayerLevel, village.LandPercent) != LodgeScreen.Lock.Open) return;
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
                chamberLocks[i].gameObject.SetActive(!open);
                chamberPlates[i].color = open ? Color.white : new Color(0.55f, 0.55f, 0.55f, 1f); // a closed building is dim
                chamberStates[i].text = Paint(open, open ? Texts.Get("lodge.unlocked")
                    : state == LodgeScreen.Lock.Level ? Texts.Get("lodge.lockedLevel", chambers[i].playerLevel) : Texts.Get("lodge.locked"));
            }
            // The screen is laid out for 1920 x 1080 and made smaller when the phone shows less (a long, low screen): all of it is always seen.
            var area = ((RectTransform)lodgePanel.transform).rect;
            float fit = Mathf.Min(1f, area.width / LodgeScreen.Width, area.height / LodgeScreen.Height);
            if (fit > 0f) lodgeBox.localScale = new Vector3(fit, fit, 1f);
            if (trips == null) trips = FindAnyObjectByType<TripManager>();
            int beavers = trips != null && trips.Logic != null ? trips.Logic.Beavers.Count : 0;
            int houses = BaseLayout.Houses(beavers, trips != null ? trips.BeaversPerHouse : 5);
            beaversText.text = Texts.Get("lodge.beavers", beavers);
            housesText.text = Texts.Get("lodge.houses", houses);
            if (houses != housesShown)
            {
                for (int i = 0; i < houseImages.Count; i++)
                {
                    bool shows = i < houses;
                    bool isNew = shows && !houseImages[i].gameObject.activeSelf;
                    houseImages[i].gameObject.SetActive(shows);
                    if (isNew) SpawnDust(LodgeScreen.House(i), (RectTransform)houseImages[i].transform.parent);
                }
                housesShown = houses;
            }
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
            shown = null;
            IsOpen = false;
        }

        void Update()
        {
            if (!IsOpen) return;
            if (plotPanel.activeSelf && shown != null) RefreshPlot(); // timers and amounts change
            if (questPanel.activeSelf) RefreshQuests();
            if (lodgePanel.activeSelf) { RefreshLodge(); AnimateDust(); }
        }
    }
}
