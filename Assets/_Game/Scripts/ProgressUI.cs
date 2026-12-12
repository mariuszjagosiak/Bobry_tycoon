using System.Collections.Generic;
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
            public Text title;
            public Text body;
            public Text reward;
            public Button deliver;
            public Button skip;
        }

        const string Green = "7CE07C";
        const string Red = "FF7B6B";

        /// <summary>True while the order panel is open (taps in the world are ignored then).</summary>
        public static bool IsOpen { get; private set; }

        ProgressManager progress;
        Transform canvas;
        Text levelText;
        Text xpText;
        Text slotsText;
        RectTransform barFill;
        GameObject badge;
        Text badgeText;
        GameObject panel;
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
            UiKit.MakeImage("LevelBack", canvas, new Color(0f, 0f, 0f, 0.45f), new Vector2(420f, 170f), topLeft, new Vector2(24f, -24f), false);
            levelText = UiKit.MakeText("LevelText", canvas, "Level 1", 44, Color.white, new Vector2(380f, 56f), topLeft, new Vector2(44f, -32f), TextAnchor.MiddleLeft);
            UiKit.MakeImage("XpBarBack", canvas, new Color(0.15f, 0.1f, 0.05f, 1f), new Vector2(380f, 26f), topLeft, new Vector2(44f, -92f), false);
            barFill = UiKit.MakeImage("XpBarFill", canvas, new Color(0.35f, 0.8f, 0.35f, 1f), new Vector2(380f, 26f), topLeft, new Vector2(44f, -92f), false);
            xpText = UiKit.MakeText("XpText", canvas, "0 / 100", 24, Color.white, new Vector2(380f, 26f), topLeft, new Vector2(44f, -92f), TextAnchor.MiddleCenter);
            slotsText = UiKit.MakeText("TaskSlotsText", canvas, "Task slots: 0/1", 32, new Color(1f, 0.93f, 0.7f), new Vector2(380f, 40f), topLeft, new Vector2(44f, -132f), TextAnchor.MiddleLeft);
            var outline = xpText.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        // ---- the "Orders" button (bottom left) ----

        void BuildOrdersButton()
        {
            var bottomLeft = new Vector2(0f, 0f);
            Button button = UiKit.MakeButton("OrdersButton", canvas, "Orders", new Color(0.65f, 0.4f, 0.2f), new Vector2(280f, 100f),
                bottomLeft, new Vector2(60f, 50f), 44, out _);
            button.onClick.AddListener(Open);

            // The red number: how many orders can be delivered now.
            RectTransform badgeRect = UiKit.MakeImage("Badge", button.transform, new Color(0.85f, 0.15f, 0.1f), new Vector2(54f, 54f),
                new Vector2(1f, 1f), new Vector2(16f, 16f), false);
            badge = badgeRect.gameObject;
            badgeText = UiKit.MakeText("BadgeText", badgeRect, "0", 34, Color.white, new Vector2(54f, 54f), new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter);
            badge.SetActive(false);
        }

        // ---- the order panel ----

        void BuildPanel()
        {
            RectTransform dim = UiKit.MakeImage("OrdersDim", canvas, new Color(0f, 0f, 0f, 0.65f), Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, true);
            UiKit.Stretch(dim);
            panel = dim.gameObject;

            var center = new Vector2(0.5f, 0.5f);
            RectTransform back = UiKit.MakeImage("OrdersPanel", dim, new Color(0.22f, 0.14f, 0.08f), new Vector2(1560f, 820f), center, Vector2.zero, true);
            UiKit.MakeText("OrdersTitle", back, "Orders", 64, new Color(1f, 0.93f, 0.7f), new Vector2(800f, 90f), center, new Vector2(0f, 340f), TextAnchor.MiddleCenter);

            int count = Mathf.Max(1, progress.SlotCount);
            for (int i = 0; i < count; i++)
            {
                float x = (i - (count - 1) * 0.5f) * 500f;
                RectTransform card = UiKit.MakeImage("Card" + (i + 1), back, new Color(0.36f, 0.24f, 0.13f), new Vector2(470f, 560f), center, new Vector2(x, 10f), false);
                var c = new Card();
                c.title = UiKit.MakeText("CardTitle", card, "Order " + (i + 1), 38, new Color(1f, 0.93f, 0.7f), new Vector2(430f, 60f), center, new Vector2(0f, 230f), TextAnchor.MiddleCenter);
                c.body = UiKit.MakeText("CardBody", card, "", 40, Color.white, new Vector2(430f, 260f), center, new Vector2(0f, 60f), TextAnchor.MiddleCenter);
                c.reward = UiKit.MakeText("CardReward", card, "", 46, new Color(1f, 0.85f, 0.3f), new Vector2(430f, 60f), center, new Vector2(0f, -110f), TextAnchor.MiddleCenter);
                int index = i;
                c.deliver = UiKit.MakeButton("DeliverButton", card, "Deliver", new Color(0.3f, 0.65f, 0.3f), new Vector2(200f, 90f), center, new Vector2(-110f, -215f), 34, out _);
                c.skip = UiKit.MakeButton("SkipButton", card, "Skip", new Color(0.7f, 0.4f, 0.25f), new Vector2(200f, 90f), center, new Vector2(110f, -215f), 34, out _);
                c.deliver.onClick.AddListener(() => progress.Deliver(index));
                c.skip.onClick.AddListener(() => progress.Skip(index));
                cards.Add(c);
            }

            Button close = UiKit.MakeButton("CloseButton", back, "Close", new Color(0.55f, 0.35f, 0.2f), new Vector2(300f, 90f), center, new Vector2(0f, -355f), 40, out _);
            close.onClick.AddListener(Close);
            panel.SetActive(false);
        }

        void Open()
        {
            if (IsOpen || TripWindows.IsOpen || MarketUI.IsOpen) return;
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
            levelText.text = "Level " + progress.Level;
            xpText.text = NumberFormatter.Format(progress.Xp) + " / " + NumberFormatter.Format(progress.NextLevelXp);
            barFill.sizeDelta = new Vector2(380f * (float)progress.LevelProgress, 26f);

            slotsText.text = "Task slots: " + progress.UsedSlots + "/" + progress.TotalSlots;

            int ready = progress.ReadyCount;
            badge.SetActive(ready > 0);
            if (ready > 0) badgeText.text = ready.ToString();
        }

        void RefreshPanel()
        {
            double now = TripManager.NowSeconds();
            IReadOnlyList<OrderSlot> slots = progress.Slots;
            for (int i = 0; i < cards.Count; i++)
            {
                Card card = cards[i];
                OrderSlot slot = i < slots.Count ? slots[i] : null;

                if (slot == null || slot.state != OrderState.Active)
                {
                    card.body.text = "New order in " + TimeFormatter.Format(slot == null ? 0.0 : OrderBoard.WaitRemaining(slot, now));
                    card.reward.text = "";
                    card.deliver.interactable = false;
                    card.skip.interactable = false;
                    continue;
                }

                var sb = new System.Text.StringBuilder();
                foreach (OrderRequirement r in slot.requirements)
                {
                    double have = progress.Owned(r.resource);
                    bool enough = have >= r.amount;
                    sb.Append("<color=#").Append(enough ? Green : Red).Append('>')
                      .Append(r.resource).Append(' ').Append(NumberFormatter.Format(have)).Append('/').Append(NumberFormatter.Format(r.amount))
                      .Append("</color>\n");
                }
                card.body.text = sb.ToString();
                card.reward.text = "+" + NumberFormatter.Format(slot.xpReward) + " XP";
                card.deliver.interactable = progress.CanDeliver(i);
                card.skip.interactable = true;
            }
        }
    }
}
