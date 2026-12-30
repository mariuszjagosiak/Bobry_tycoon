using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The screen interface of xp and orders (uGUI, built from code): the level indicator top left,
    /// the "Orders" button under it (with a number of orders that can be delivered) and the order panel.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class ProgressUI : MonoBehaviour
    {
        class Card
        {
            public GameObject root;
            public TMP_Text title;
            public int index; // the slot it shows
            public readonly List<GameObject> frames = new List<GameObject>();
            public readonly List<Image> faces = new List<Image>();
            public TMP_Text note; // under a grey ad button
            public TMP_Text wait; // "New order in", always at the same height
            public Image picture;
            public TMP_Text body;
            public TMP_Text have;
            public TMP_Text reward;
            public Button ad;
            public TMP_Text adLabel;
            public Button deliver;
            public TMP_Text deliverLabel;
            public Button skip;
        }

        const string Green = "7CE07C";
        const string Red = "FF7B6B";

        // The bar picture is shown this wide; its hole is this part of it (from the left, from the bottom).
        const float BarWidth = LevelPanel.BarWidth, BarHeight = LevelPanel.BarHeight;
        const float HoleLeft = 0.067f, HoleRight = 0.933f, HoleBottom = 0.29f, HoleTop = 0.70f;

        /// <summary>The top left corner the level panel takes (pixels of the 1920x1080 canvas, with its margin).</summary>
        public static readonly Vector2 LevelCorner = new Vector2(LevelWidth + LevelMargin, LevelHeight + LevelMargin);

        static WorldConfig fallback;
        static WorldConfig Settings
        {
            get
            {
                if (SmoothWorld.Instance != null && SmoothWorld.Instance.Config != null) return SmoothWorld.Instance.Config;
                if (fallback == null) fallback = ScriptableObject.CreateInstance<WorldConfig>();
                return fallback;
            }
        }

        /// <summary>One of HudButtons.Names, at its place in the column under the level panel (its size and gaps: WorldConfig).</summary>
        public static Button MakeHudButton(string name, Transform canvas, string label, ButtonSkin skin)
        {
            WorldConfig c = Settings;
            float top = HudColumn.Top(System.Array.IndexOf(HudButtons.Names, name), LevelCorner.y, c.hudButtonHeight, c.hudButtonGap);
            Button button = UiKit.MakeButton(name, canvas, label, skin, new Vector2(c.hudButtonWidth, c.hudButtonHeight),
                new Vector2(0f, 1f), new Vector2(LevelMargin, -top), c.hudButtonFont, out _);
            button.gameObject.AddComponent<SafeCorner>();
            return button;
        }

        /// <summary>The top left part of the screen that the level panel takes, with the buttons under it or without them (screen pixels).</summary>
        public static ScreenBox CornerBox(float scale, bool withButtons)
        {
            WorldConfig c = Settings;
            Vector2 inset = SafeCorner.Inset;
            float width = LevelCorner.x, height = LevelCorner.y;
            if (withButtons)
            {
                width = Mathf.Max(width, LevelMargin + c.hudButtonWidth);
                height = HudColumn.Bottom(HudButtons.Names.Length, LevelCorner.y, c.hudButtonHeight, c.hudButtonGap);
            }
            float w = inset.x + width * scale, h = inset.y + height * scale;
            return new ScreenBox(0f, Screen.height - h, w, h);
        }

        const int MaxFaces = 3;
        const float LevelWidth = LevelPanel.Width, LevelHeight = LevelPanel.Height, LevelMargin = LevelPanel.Margin;

        /// <summary>True while the order panel is open (taps in the world are ignored then).</summary>
        public static bool IsOpen { get; private set; }

        ProgressManager progress;
        Transform canvas;
        RectTransform levelBack, levelBar;
        TMP_Text levelText;
        TMP_Text xpText;
        TMP_Text slotsText;
        Image barFill;
        GameObject badge;
        TMP_Text badgeText;
        GameObject panel;
        RectTransform window;
        TMP_Text noBridge, ordersTitle;
        RectTransform closeRect;
        readonly List<Card> cards = new List<Card>();
        float nextRefresh;

        void Awake()
        {
            IsOpen = false; // static values can survive between Play sessions
        }

        void OnDestroy()
        {
            IsOpen = false;
        }

        public void Init(ProgressManager progressManager)
        {
            progress = progressManager;
            UiKit.EnsureEventSystem();
            canvas = UiKit.MakeCanvas("ProgressCanvas", transform, 900);
            BuildLevelIndicator();
            BuildOrdersButton();
            BuildPanel();
        }

        // ---- level indicator (top left) ----

        void BuildLevelIndicator()
        {
            var topLeft = new Vector2(0f, 1f);
            RectTransform back = UiKit.MakeImage("LevelBack", canvas, new Color(0f, 0f, 0f, 0.45f), new Vector2(LevelWidth, LevelHeight), topLeft, new Vector2(LevelMargin, -LevelMargin), false);
            back.gameObject.AddComponent<SafeCorner>();
            UiSkin.Dress(back.GetComponent<Image>(), UiSkin.PlainWindow, LevelPanel.Border);
            levelBack = back;

            levelText = UiKit.MakeText("LevelText", back, Texts.Get("hud.level", 1), 34, UiKit.Ink, new Vector2(LevelPanel.TextWidth, LevelPanel.LevelHeight), topLeft, new Vector2(LevelPanel.TextX, -LevelPanel.LevelY), TextAnchor.MiddleLeft, true);

            RectTransform bar = UiKit.MakeImage("XpBar", back, Color.clear, new Vector2(BarWidth, BarHeight), topLeft, new Vector2(LevelPanel.BarX, -LevelPanel.BarY), false);
            levelBar = bar;
            UiSkin.Dress(bar.GetComponent<Image>(), UiSkin.BarFrame);
            var hole = new Vector2(0.5f, 0.5f);
            RectTransform fill = UiKit.MakeImage("XpBarFill", bar, new Color(0.35f, 0.8f, 0.35f, 1f), Vector2.zero, hole, Vector2.zero, false);
            UiKit.Stretch(fill);
            fill.anchorMin = new Vector2(HoleLeft, HoleBottom);
            fill.anchorMax = new Vector2(HoleRight, HoleTop);
            barFill = fill.GetComponent<Image>();
            UiSkin.Dress(barFill, UiSkin.BarFill);
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            barFill.fillAmount = 0f;
            xpText = UiKit.MakeText("XpText", bar, "", 21, Color.white, new Vector2(BarWidth, 26f), hole, Vector2.zero, TextAnchor.MiddleCenter, true);

            slotsText = UiKit.MakeText("TaskSlotsText", back, "", 24, UiKit.Ink, new Vector2(LevelPanel.TextWidth, LevelPanel.SlotsHeight), topLeft, new Vector2(LevelPanel.TextX, -LevelPanel.SlotsY), TextAnchor.MiddleLeft);
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        // The ink of the letters of a text, in the units of the level panel (y down from its top). The corners that TextMeshPro gives (bottomLeft, topRight) are those of the
        // quad, with the empty room for the outline (5 to 7 units here) on every side: the letter is in the middle of it, with the size of its metrics.
        ScreenBox DevLetters(TMP_Text text)
        {
            text.ForceMeshUpdate();
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            TMP_TextInfo info = text.textInfo;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo letter = info.characterInfo[i];
                if (!letter.isVisible || letter.textElement == null) continue;
                Vector3 middle = (letter.bottomLeft + letter.topRight) * 0.5f;
                Vector3 half = new Vector3(letter.textElement.glyph.metrics.width, letter.textElement.glyph.metrics.height, 0f) * (letter.scale * 0.5f);
                Vector2 a = levelBack.InverseTransformPoint(text.transform.TransformPoint(middle - half));
                Vector2 b = levelBack.InverseTransformPoint(text.transform.TransformPoint(middle + half));
                min = Vector2.Min(min, a);
                max = Vector2.Max(max, b);
            }
            Rect r = levelBack.rect;
            return new ScreenBox(min.x - r.xMin, r.yMax - max.y, max.x - min.x, max.y - min.y);
        }

        /// <summary>Scenarios: what is wrong with the level panel, in words ("none" = nothing): the letters and the bar inside the paper of the frame, the same space at the left, the top and the bottom, no text on the bar.</summary>
        public string DevLevelPanelProblems()
        {
            ScreenBox level = DevLetters(levelText), slots = DevLetters(slotsText);
            if (level.Width <= 0f || slots.Width <= 0f) return "a text is empty";
            float right = LevelPanel.Width - LevelPanel.PaperSide, bottom = LevelPanel.Height - LevelPanel.PaperSide;
            var gaps = new[] { level.X - LevelPanel.PaperSide, slots.X - LevelPanel.PaperSide, level.Y - LevelPanel.PaperTop, bottom - slots.YMax };
            string sizes = string.Format(System.Globalization.CultureInfo.InvariantCulture, "level left {0:0.0}, slots left {1:0.0}, top {2:0.0}, bottom {3:0.0}", gaps[0], gaps[1], gaps[2], gaps[3]);
            Debug.Log("level panel: " + sizes);
            foreach (float gap in gaps) if (gap < LevelPanel.MinGap || gap > LevelPanel.MaxGap) return "space to the frame: " + sizes;
            if (level.XMax > right - LevelPanel.MinGap || slots.XMax > right - LevelPanel.MinGap) return "a text reaches the right side of the frame";
            Vector2 barMin = levelBack.InverseTransformPoint(levelBar.TransformPoint(levelBar.rect.min)), barMax = levelBack.InverseTransformPoint(levelBar.TransformPoint(levelBar.rect.max));
            Rect r = levelBack.rect;
            if (barMin.x - r.xMin < LevelPanel.PaperSide || barMax.x - r.xMin > right) return "the bar touches the frame";
            if (level.YMax > r.yMax - barMax.y || slots.Y < r.yMax - barMin.y) return "a text on the bar";
            return "none";
        }
#endif

        // ---- the "Orders" button (under the level panel) ----

        void BuildOrdersButton()
        {
            Button button = MakeHudButton("OrdersButton", canvas, Texts.Get("orders.button"), ButtonSkin.Brown);
            button.onClick.AddListener(Open);

            // The red number: how many orders can be delivered now.
            float size = Settings.hudBadgeSize;
            RectTransform badgeRect = UiKit.MakeImage("Badge", button.transform, new Color(0.85f, 0.15f, 0.1f), new Vector2(size, size),
                new Vector2(1f, 1f), new Vector2(size * 0.28f, size * 0.28f), false);
            badgeRect.GetComponent<Image>().sprite = UiSkin.Circle;
            badge = badgeRect.gameObject;
            badgeText = UiKit.MakeText("BadgeText", badgeRect, "0", Mathf.RoundToInt(size * 0.62f), Color.white, new Vector2(size, size), new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, true);
            badge.SetActive(false);
        }

        // ---- the order panel ----

        void BuildPanel()
        {
            var center = new Vector2(0.5f, 0.5f);
            RectTransform dim = UiKit.MakeImage("OrdersDim", canvas, new Color(0f, 0f, 0f, 0.65f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(dim);
            panel = dim.gameObject;

            Transform back = UiKit.MakePicture("OrdersPanel", dim, UiSkin.PlainWindow, new Vector2(OrderLayout.PanelWidth, OrderLayout.PanelHeight), Vector2.zero, 90f, true).transform;
            window = (RectTransform)back;
            ordersTitle = UiKit.MakeText("OrdersTitle", back, Texts.Get("orders.title"), 68, UiKit.Ink, new Vector2(800f, 90f), center, new Vector2(0f, 345f), TextAnchor.MiddleCenter, true);

            // The slots side by side.
            int count = progress.SlotCount;
            for (int i = 0; i < count; i++)
                cards.Add(BuildCard(back, "Card" + (i + 1), i, OrderLayout.CardX(i, count), OrderLayout.CardWidth(count), MaxFaces));
            noBridge = UiKit.MakeText("NoBridge", back, Texts.Get("orders.noBridge"), 52, UiKit.Ink, new Vector2(1000f, 200f), center, Vector2.zero, TextAnchor.MiddleCenter, true);

            Button close = UiKit.MakeButton("CloseButton", back, Texts.Get("common.close"), ButtonSkin.Brown, new Vector2(300f, WindowGaps.Orders.ButtonHeight), center, new Vector2(0f, WindowGaps.Orders.ButtonY), 42, out _);
            closeRect = (RectTransform)close.transform;
            close.onClick.AddListener(Close);
            panel.SetActive(false);
        }

        Card BuildCard(Transform back, string objectName, int index, float x, float cardWidth, int faces)
        {
            var center = new Vector2(0.5f, 0.5f);
            Image picture = UiKit.MakePicture(objectName, back, UiSkin.Slot(SlotSkin.Normal), new Vector2(cardWidth, AdLayout.CardHeight), new Vector2(x, WindowGaps.CardY), 46f);
            Transform card = picture.transform;
            var c = new Card { root = card.gameObject, index = index, picture = picture };
            float width = cardWidth - 70f;
            c.title = UiKit.MakeText("CardTitle", card, "", 40, UiKit.Cream, new Vector2(width, 56f), center, new Vector2(0f, 222f), TextAnchor.MiddleCenter, true);
            UiKit.Shrink(c.title, 24f);
            for (int i = 0; i < faces; i++) BuildFace(card, c, new Vector2(0f, 120f));
            c.body = UiKit.MakeText("CardBody", card, "", 36, Color.white, new Vector2(width, 110f), center, new Vector2(0f, 8f), TextAnchor.MiddleCenter);
            UiKit.Shrink(c.body, 20f);
            c.body.textWrappingMode = TextWrappingModes.NoWrap; // two lines (the animals, then the trade), never a lonely word on a third
            c.have = UiKit.MakeText("CardHave", card, "", 34, Color.white, new Vector2(width, 50f), center, new Vector2(0f, -70f), TextAnchor.MiddleCenter);
            UiKit.Shrink(c.have, 20f);
            c.reward = UiKit.MakeText("CardReward", card, "", 44, new Color(1f, 0.85f, 0.3f), new Vector2(width, 56f), center, new Vector2(0f, -120f), TextAnchor.MiddleCenter, true);
            c.wait = UiKit.MakeText("CardWait", card, "", 36, Color.white, new Vector2(width, OrderLayout.WaitHeight), center,
                                    new Vector2(0f, OrderLayout.WaitTop - OrderLayout.WaitHeight * 0.5f), TextAnchor.UpperCenter);
            UiKit.Shrink(c.wait, 20f);
            var size = new Vector2((cardWidth - 50f) * 0.5f, 90f);
            c.deliver = UiKit.MakeButton("DeliverButton", card, Texts.Get("orders.deliver"), ButtonSkin.Green, size, center, new Vector2(-size.x * 0.5f - 4f, -188f), 34, out c.deliverLabel);
            c.skip = UiKit.MakeButton("SkipButton", card, Texts.Get("orders.skip"), ButtonSkin.Brown, size, center, new Vector2(size.x * 0.5f + 4f, -188f), 34, out _);
            c.ad = UiKit.MakeButton("AdButton", card, Texts.Get("orders.ad"), ButtonSkin.Green, new Vector2(width, AdLayout.CardButtonHeight), center, new Vector2(0f, AdLayout.CardButtonY), 34, out c.adLabel);
            ScreenBox note = AdLayout.CardNote(cardWidth);
            c.note = UiKit.MakeText("AdNote", card, "", AdLayout.CardNoteSize, Color.white, new Vector2(note.Width, note.Height), center,
                                    new Vector2(0f, note.Y + note.Height * 0.5f), TextAnchor.MiddleCenter);
            UiKit.Shrink(c.note, 14f); // never under the smallest text of the game
            c.deliver.onClick.AddListener(() => progress.Deliver(index));
            c.skip.onClick.AddListener(() => progress.Skip(index));
            c.ad.onClick.AddListener(() => RewardedAds.Current.Show(watched => { if (watched) progress.Boost(index); }));
            return c;
        }

        // A round frame with the standing animal in it.
        static void BuildFace(Transform card, Card c, Vector2 position)
        {
            Image frame = UiKit.MakePicture("Frame", card, UiSkin.Circle, new Vector2(150f, 150f), position);
            frame.color = UiKit.Ink;
            Image paper = UiKit.MakePicture("Paper", frame.transform, UiSkin.Circle, new Vector2(136f, 136f), Vector2.zero);
            paper.color = UiKit.Cream;
            var center = new Vector2(0.5f, 0.5f);
            Image face = UiKit.MakeImage("Face", paper.transform, Color.white, new Vector2(108f, 108f), center, Vector2.zero, false).GetComponent<Image>();
            face.preserveAspect = true;
            c.frames.Add(frame.gameObject);
            c.faces.Add(face);
        }

        void Open()
        {
            if (IsOpen || TripWindows.IsOpen || MarketUI.IsOpen || StorageUI.IsOpen || VillageUI.IsOpen) return;
            IsOpen = true;
            RefreshPanel();
            panel.SetActive(true);
        }

        void Close()
        {
            panel.SetActive(false);
            IsOpen = false;
        }

        // ---- refreshing ----

        void Update()
        {
            if (progress == null || !progress.HasBoard) return;

            if (IsOpen) RefreshPanel();
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 0.1f;
                RefreshHud();
            }
        }

        void RefreshHud()
        {
            levelText.text = Texts.Get("hud.level", progress.Level);
            xpText.text = Texts.Get("hud.xp", NumberFormatter.Format(progress.Xp), NumberFormatter.Format(progress.NextLevelXp));
            barFill.fillAmount = Mathf.Clamp01((float)progress.LevelProgress);

            slotsText.text = Texts.Get("hud.slots", progress.UsedSlots, progress.TotalSlots);

            int ready = progress.ReadyCount;
            badge.SetActive(ready > 0);
            if (ready > 0) badgeText.text = ready.ToString();
        }

        void RefreshPanel()
        {
            double now = TripManager.NowSeconds();
            OrderBoard board = progress.Board;
            int bridgeLevel = progress.BridgeLevel;
            noBridge.gameObject.SetActive(bridgeLevel < 1);
            Shape(bridgeLevel < 1);
            PlaceWindow();
            // The same list the red number counts.
            List<int> shown = board.Shown(bridgeLevel);
            foreach (Card card in cards)
            {
                card.root.SetActive(shown.Contains(card.index));
                if (!card.root.activeSelf) continue;

                OrderSlot slot = board.At(card.index);
                bool active = slot.state == OrderState.Active;
                bool daily = active && slot.daily;
                string[] animals = active ? slot.animal.Split('+') : new string[0];
                var names = new string[animals.Length];
                for (int i = 0; i < names.Length; i++) names[i] = Texts.Get("animal." + animals[i]);
                string name = string.Join(" + ", names);

                card.picture.color = daily ? new Color(1f, 0.82f, 0.35f) : Color.white;
                card.title.text = daily ? Texts.Get("orders.daily") : active ? name : Texts.Get("orders.card", card.index + 1);
                ShowFaces(card, animals);
                card.deliver.gameObject.SetActive(active);
                card.skip.gameObject.SetActive(active);
                card.ad.gameObject.SetActive(!active);
                card.note.text = "";
                card.wait.text = "";

                if (!active)
                {
                    card.body.text = card.have.text = card.reward.text = "";
                    double left = OrderBoard.WaitRemaining(slot, now);
                    card.wait.text = Texts.Get("orders.wait", TimeFormatter.Format(left));
                    AdButtonState ad = RewardedAds.Button(!slot.boosted && left > 0.0);
                    card.ad.interactable = ad.Enabled;
                    card.adLabel.text = Texts.Get(slot.boosted ? "orders.boosted" : "orders.ad");
                    if (ad.NoteKey != null) card.note.text = Texts.Get(ad.NoteKey);
                    continue;
                }

                var have = new System.Text.StringBuilder();
                foreach (OrderRequirement r in slot.requirements)
                {
                    double owned = progress.Owned(r.resource);
                    if (have.Length > 0) have.Append("   ");
                    have.Append("<color=#").Append(owned >= r.amount ? Green : Red).Append('>')
                        .Append(r.resource).Append(": ").Append(CostText.HaveNeed(owned, r.amount, "#" + Red))
                        .Append("</color>");
                }
                card.body.text = Texts.Get("orders.line", name, Amounts(slot.requirements), Amounts(slot.rewards));
                card.have.text = have.ToString();
                card.reward.text = Texts.Get("orders.reward", NumberFormatter.Format(slot.xpReward));
                card.deliver.interactable = progress.CanDeliver(card.index);
                card.deliverLabel.text = Texts.Get(progress.RewardBlocked(card.index) ? "storage.full" : "orders.deliver");
                card.skip.interactable = true;
            }
        }

        // No orders yet: a small window made for the one sentence. With orders the window is the big one, as ever.
        void Shape(bool empty)
        {
            WindowSpec spec = empty ? WindowGaps.OrdersEmpty : WindowGaps.Orders;
            window.sizeDelta = new Vector2(spec.Width, spec.Height);
            ordersTitle.rectTransform.anchoredPosition = new Vector2(0f, spec.TitleY);
            closeRect.anchoredPosition = new Vector2(0f, spec.ButtonY);
            noBridge.rectTransform.sizeDelta = empty ? new Vector2(WindowGaps.EmptyTextWidth, WindowGaps.EmptyTextHeight) : new Vector2(1000f, 200f);
            noBridge.rectTransform.anchoredPosition = new Vector2(0f, empty ? WindowGaps.EmptyTextY : 0f);
            noBridge.fontSize = empty ? 46 : 52;
            noBridge.textWrappingMode = TextWrappingModes.Normal;
        }

        // Inside the safe part of the screen and beside the panel of the development tools.
        void PlaceWindow()
        {
            float unit = Mathf.Max(0.01f, canvas.GetComponent<Canvas>().scaleFactor);
            Rect area = Screen.safeArea;
            var safe = new ScreenBox((area.x - Screen.width * 0.5f) / unit, (area.y - Screen.height * 0.5f) / unit, area.width / unit, area.height / unit);
            ScreenBox place = OrderLayout.Place(safe, Screen.width * 0.5f / unit, OrderLayout.RightTaken, out float scale, window.sizeDelta.x, window.sizeDelta.y);
            window.localScale = new Vector3(scale, scale, 1f);
            window.anchoredPosition = new Vector2(place.X + place.Width * 0.5f, place.Y + place.Height * 0.5f);
        }

        static string Amounts(List<OrderRequirement> list)
        {
            var sb = new System.Text.StringBuilder();
            foreach (OrderRequirement r in list)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(NumberFormatter.Format(r.amount)).Append(' ').Append(ResourceNames.Word(r.resource, r.amount));
            }
            return sb.ToString();
        }

        // One round picture for each animal of the order, side by side. Without the pictures there is no frame.
        static void ShowFaces(Card card, string[] animals)
        {
            float size = animals.Length > 2 ? 0.6f : animals.Length > 1 ? 0.72f : 1f;
            for (int i = 0; i < card.frames.Count; i++)
            {
                Sprite picture = i >= animals.Length || SmoothWorld.Instance == null ? null
                    : BridgeAnimals.Standing(AnimalMath.KindFor(animals[i]), SmoothWorld.Instance.Config.animals);
                card.frames[i].SetActive(picture != null);
                if (picture == null) continue;
                var rect = (RectTransform)card.frames[i].transform;
                rect.localScale = new Vector3(size, size, 1f);
                rect.anchoredPosition = new Vector2((i - (animals.Length - 1) * 0.5f) * 150f * size, 120f);
                card.faces[i].sprite = picture;
            }
        }
    }
}
