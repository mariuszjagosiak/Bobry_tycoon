using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The screen interface of xp and orders (uGUI, built from code): the level indicator top left,
    /// the "Orders" button bottom left (with a number of orders that can be delivered) and the order panel.
    /// </summary>
    public class ProgressUI : MonoBehaviour
    {
        class Card
        {
            public GameObject root;
            public TMP_Text title;
            public GameObject icon;
            public Image face;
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
        const float BarWidth = 420f;
        const float BarHeight = BarWidth * 308f / 2058f;
        const float HoleLeft = 0.067f, HoleRight = 0.933f, HoleBottom = 0.29f, HoleTop = 0.70f;

        /// <summary>The top left corner the level panel takes (pixels of the 1920x1080 canvas, with its margin).</summary>
        public static readonly Vector2 LevelCorner = new Vector2(LevelWidth + LevelMargin, LevelHeight + LevelMargin);
        const float LevelWidth = 480f, LevelHeight = 232f, LevelMargin = 16f;

        /// <summary>True while the order panel is open (taps in the world are ignored then).</summary>
        public static bool IsOpen { get; private set; }

        ProgressManager progress;
        Transform canvas;
        TMP_Text levelText;
        TMP_Text xpText;
        TMP_Text slotsText;
        Image barFill;
        GameObject badge;
        TMP_Text badgeText;
        GameObject panel;
        TMP_Text noBridge;
        GameObject adPanel;
        const float FakeAdSeconds = 2f;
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
            UiSkin.Dress(back.GetComponent<Image>(), UiSkin.PlainWindow, 36f);

            levelText = UiKit.MakeText("LevelText", back, Texts.Get("hud.level", 1), 46, UiKit.Ink, new Vector2(400f, 56f), topLeft, new Vector2(40f, -40f), TextAnchor.MiddleLeft, true);

            RectTransform bar = UiKit.MakeImage("XpBar", back, Color.clear, new Vector2(BarWidth, BarHeight), topLeft, new Vector2(30f, -98f), false);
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
            xpText = UiKit.MakeText("XpText", bar, "", 24, Color.white, new Vector2(BarWidth, 30f), hole, Vector2.zero, TextAnchor.MiddleCenter, true);

            slotsText = UiKit.MakeText("TaskSlotsText", back, "", 30, UiKit.Ink, new Vector2(400f, 40f), topLeft, new Vector2(40f, -166f), TextAnchor.MiddleLeft);
        }

        // ---- the "Orders" button (bottom left) ----

        void BuildOrdersButton()
        {
            var bottomLeft = new Vector2(0f, 0f);
            Button button = UiKit.MakeButton("OrdersButton", canvas, Texts.Get("orders.button"), ButtonSkin.Brown, new Vector2(280f, 110f),
                bottomLeft, new Vector2(60f, 45f), 46, out _);
            button.onClick.AddListener(Open);

            // The red number: how many orders can be delivered now.
            RectTransform badgeRect = UiKit.MakeImage("Badge", button.transform, new Color(0.85f, 0.15f, 0.1f), new Vector2(58f, 58f),
                new Vector2(1f, 1f), new Vector2(16f, 16f), false);
            badgeRect.GetComponent<Image>().sprite = UiSkin.Circle;
            badge = badgeRect.gameObject;
            badgeText = UiKit.MakeText("BadgeText", badgeRect, "0", 36, Color.white, new Vector2(58f, 58f), new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, true);
            badge.SetActive(false);
        }

        // ---- the order panel ----

        void BuildPanel()
        {
            var center = new Vector2(0.5f, 0.5f);
            RectTransform dim = UiKit.MakeImage("OrdersDim", canvas, new Color(0f, 0f, 0f, 0.65f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(dim);
            panel = dim.gameObject;

            Transform back = UiKit.MakePicture("OrdersPanel", dim, UiSkin.PlainWindow, new Vector2(1680f, 920f), Vector2.zero, 90f, true).transform;
            UiKit.MakeText("OrdersTitle", back, Texts.Get("orders.title"), 68, UiKit.Ink, new Vector2(800f, 90f), center, new Vector2(0f, 310f), TextAnchor.MiddleCenter, true);

            int count = Mathf.Max(1, progress.SlotCount);
            float step = Mathf.Min(500f, 1470f / count);
            for (int i = 0; i < count; i++)
            {
                float x = (i - (count - 1) * 0.5f) * step;
                Transform card = UiKit.MakePicture("Card" + (i + 1), back, UiSkin.Slot(SlotSkin.Normal), new Vector2(step - 20f, 560f), new Vector2(x, -20f), 46f).transform;
                var c = new Card { root = card.gameObject };
                float width = step - 100f;
                c.title = UiKit.MakeText("CardTitle", card, "", 40, UiKit.Cream, new Vector2(width, 56f), center, new Vector2(0f, 222f), TextAnchor.MiddleCenter, true);
                BuildFace(card, c, new Vector2(0f, 120f));
                c.body = UiKit.MakeText("CardBody", card, "", 36, Color.white, new Vector2(width, 100f), center, new Vector2(0f, 10f), TextAnchor.MiddleCenter);
                UiKit.Shrink(c.body, 22f);
                c.have = UiKit.MakeText("CardHave", card, "", 34, Color.white, new Vector2(width, 50f), center, new Vector2(0f, -66f), TextAnchor.MiddleCenter);
                UiKit.Shrink(c.have, 22f);
                c.reward = UiKit.MakeText("CardReward", card, "", 44, new Color(1f, 0.85f, 0.3f), new Vector2(width, 56f), center, new Vector2(0f, -120f), TextAnchor.MiddleCenter, true);
                int index = i;
                var size = new Vector2((step - 90f) * 0.5f, 90f);
                c.deliver = UiKit.MakeButton("DeliverButton", card, Texts.Get("orders.deliver"), ButtonSkin.Green, size, center, new Vector2(-size.x * 0.5f - 4f, -200f), 34, out c.deliverLabel);
                c.skip = UiKit.MakeButton("SkipButton", card, Texts.Get("orders.skip"), ButtonSkin.Brown, size, center, new Vector2(size.x * 0.5f + 4f, -200f), 34, out _);
                c.ad = UiKit.MakeButton("AdButton", card, Texts.Get("orders.ad"), ButtonSkin.Green, new Vector2(size.x * 1.5f, size.y), center, new Vector2(0f, -200f), 34, out c.adLabel);
                c.deliver.onClick.AddListener(() => progress.Deliver(index));
                c.skip.onClick.AddListener(() => progress.Skip(index));
                c.ad.onClick.AddListener(() => StartCoroutine(FakeAd(index)));
                cards.Add(c);
            }
            noBridge = UiKit.MakeText("NoBridge", back, Texts.Get("orders.noBridge"), 52, UiKit.Ink, new Vector2(1200f, 200f), center, Vector2.zero, TextAnchor.MiddleCenter, true);

            Button close = UiKit.MakeButton("CloseButton", back, Texts.Get("common.close"), ButtonSkin.Brown, new Vector2(300f, 90f), center, new Vector2(0f, -340f), 42, out _);
            close.onClick.AddListener(Close);
            BuildAdPanel(dim);
            panel.SetActive(false);
        }

        // A round frame with the standing animal in it.
        static void BuildFace(Transform card, Card c, Vector2 position)
        {
            Image frame = UiKit.MakePicture("Frame", card, UiSkin.Circle, new Vector2(150f, 150f), position);
            frame.color = UiKit.Ink;
            Image paper = UiKit.MakePicture("Paper", frame.transform, UiSkin.Circle, new Vector2(136f, 136f), Vector2.zero);
            paper.color = UiKit.Cream;
            var center = new Vector2(0.5f, 0.5f);
            c.face = UiKit.MakeImage("Face", paper.transform, Color.white, new Vector2(108f, 108f), center, Vector2.zero, false).GetComponent<Image>();
            c.face.preserveAspect = true;
            c.icon = frame.gameObject;
        }

        void BuildAdPanel(Transform parent)
        {
            var center = new Vector2(0.5f, 0.5f);
            RectTransform ad = UiKit.MakeImage("OrderAd", parent, new Color(0f, 0f, 0f, 0.92f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(ad);
            UiKit.MakeText("AdTitle", ad, Texts.Get("ad.title"), 96, Color.white, new Vector2(1400f, 140f), center, new Vector2(0f, 60f), TextAnchor.MiddleCenter, true);
            UiKit.MakeText("AdNote", ad, Texts.Get("ad.note"), 44, new Color(1f, 0.85f, 0.3f), new Vector2(1400f, 80f), center, new Vector2(0f, -60f), TextAnchor.MiddleCenter);
            adPanel = ad.gameObject;
            adPanel.SetActive(false);
        }

        // Covers the whole panel while it runs, so nothing else can be pressed.
        IEnumerator FakeAd(int index)
        {
            adPanel.SetActive(true);
            yield return new WaitForSecondsRealtime(FakeAdSeconds);
            adPanel.SetActive(false);
            progress.Boost(index);
        }

        void Open()
        {
            if (IsOpen || TripWindows.IsOpen || MarketUI.IsOpen || StorageUI.IsOpen) return;
            panel.SetActive(true);
            IsOpen = true;
            RefreshPanel();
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
            IReadOnlyList<OrderSlot> slots = progress.Slots;
            int bridgeLevel = progress.BridgeLevel;
            noBridge.gameObject.SetActive(bridgeLevel < 1);
            for (int i = 0; i < cards.Count; i++)
            {
                Card card = cards[i];
                card.root.SetActive(bridgeLevel >= 1 && i < slots.Count);
                if (!card.root.activeSelf) continue;

                OrderSlot slot = slots[i];
                OrderSpecies species = progress.Rules.Species[i];
                string name = Texts.Get("animal." + species.animal);
                bool active = slot.state == OrderState.Active;
                bool open = active || bridgeLevel >= species.bridgeLevel;
                card.title.text = name;
                ShowFace(card, species.animal, open);
                card.deliver.gameObject.SetActive(active);
                card.skip.gameObject.SetActive(active);
                card.ad.gameObject.SetActive(!active && open);

                if (!active)
                {
                    double left = OrderBoard.WaitRemaining(slot, now);
                    card.body.text = open ? Texts.Get("orders.wait", TimeFormatter.Format(left))
                                          : Texts.Get("orders.locked", species.bridgeLevel, name.ToLowerInvariant());
                    card.have.text = card.reward.text = "";
                    card.ad.interactable = !slot.boosted && left > 0.0;
                    card.adLabel.text = Texts.Get(slot.boosted ? "orders.boosted" : "orders.ad");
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
                card.deliver.interactable = progress.CanDeliver(i);
                card.deliverLabel.text = Texts.Get(progress.RewardBlocked(i) ? "storage.full" : "orders.deliver");
                card.skip.interactable = true;
            }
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

        // Without the pictures there is no frame; an animal that cannot come yet is a dark shape.
        static void ShowFace(Card card, string animal, bool open)
        {
            Sprite picture = SmoothWorld.Instance == null ? null
                : TollAnimals.Standing(AnimalMath.KindFor(animal), SmoothWorld.Instance.Config.animals);
            card.icon.SetActive(picture != null);
            if (picture == null) return;
            card.face.sprite = picture;
            card.face.color = open ? Color.white : new Color(0f, 0f, 0f, 0.55f);
        }
    }
}
