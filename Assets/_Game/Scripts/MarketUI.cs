using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The Riverside Market (uGUI, built from code): the "Market" button next to "Orders" and the panel
    /// for barter: pick what to give and what to get, then how many times.
    /// A trade is instant and needs no task slot and no beaver.
    /// </summary>
    public class MarketUI : MonoBehaviour
    {
        class Cell
        {
            public ResourceType type;
            public Button button;
            public Image frame;
            public Image square;
            public Text name;
            public Text amount;
            public Text note; // "12 → 2" or "Not available yet"
        }

        const int Columns = 3;
        const float CellWidth = 230f;
        const float CellHeight = 185f;
        const float GridTop = 320f;
        const float GridHeight = 380f;
        const float MessageSeconds = 3f;

        /// <summary>True while the market panel is open (taps in the world are ignored then).</summary>
        public static bool IsOpen { get; private set; }

        /// <summary>A trade was made (the text for the banner).</summary>
        public event Action<string> Traded;

        WoodWallet wallet;
        SaveSystem saveSystem;
        List<MarketOffer> offers;
        Transform panelCanvas;
        GameObject panel;
        ResourceSources sources;
        readonly List<Cell> giveCells = new List<Cell>();
        readonly List<Cell> getCells = new List<Cell>();
        ResourceType? give;
        ResourceType? get;
        double times = 1;
        Slider slider;
        Button minusButton;
        Button plusButton;
        Button maxButton;
        Button tradeButton;
        static readonly Color TradeGreen = new Color(0.3f, 0.65f, 0.3f);
        static readonly Color TradeGray = new Color(0.45f, 0.45f, 0.45f);
        Text previewText;
        Text messageText;
        float messageHideAt;

        // The "Are you sure?" window over the panel.
        CanvasGroup panelGroup;
        GameObject confirm;
        Text confirmText;
        Button yesButton;
        int confirmIndex;
        double confirmTimes;

        void Awake()
        {
            IsOpen = false; // static values can survive between Play sessions
        }

        void OnDestroy()
        {
            IsOpen = false;
        }

        public void Init(GameBalanceData balance, WoodWallet woodWallet, SaveSystem save, ResourceSources resourceSources)
        {
            sources = resourceSources;
            wallet = woodWallet;
            saveSystem = save;
            offers = MarketLogic.ResolveOffers(balance.marketOffers);
            UiKit.EnsureEventSystem();

            // The button is UNDER the order panel (900), so that panel covers it. The market panel is above it.
            Transform buttonCanvas = UiKit.MakeCanvas("MarketButtonCanvas", transform, 890);
            var bottomLeft = new Vector2(0f, 0f);
            Button button = UiKit.MakeButton("MarketButton", buttonCanvas, "Market", new Color(0.25f, 0.5f, 0.65f),
                new Vector2(280f, 100f), bottomLeft, new Vector2(370f, 50f), 44, out _);
            button.onClick.AddListener(Open);

            panelCanvas = UiKit.MakeCanvas("MarketPanelCanvas", transform, 950);
            BuildPanel();
        }

        void BuildPanel()
        {
            var center = new Vector2(0.5f, 0.5f);
            RectTransform dim = UiKit.MakeImage("MarketDim", panelCanvas, new Color(0f, 0f, 0f, 0.65f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(dim);
            panel = dim.gameObject;

            // Fits 1920x1080 and 2688x1242 (there the canvas is only about 979 units high).
            RectTransform back = UiKit.MakeImage("MarketPanel", dim, new Color(0.12f, 0.2f, 0.26f), new Vector2(1600f, 940f), center, Vector2.zero, true);
            panelGroup = back.gameObject.AddComponent<CanvasGroup>(); // switched off while the confirmation is open
            var gold = new Color(1f, 0.85f, 0.3f);
            UiKit.MakeText("MarketTitle", back, "Riverside Market", 60, new Color(1f, 0.93f, 0.7f), new Vector2(900f, 80f), center, new Vector2(0f, 425f), TextAnchor.MiddleCenter);
            UiKit.MakeText("GiveHeader", back, "You give", 44, gold, new Vector2(700f, 60f), center, new Vector2(-400f, 350f), TextAnchor.MiddleCenter);
            UiKit.MakeText("GetHeader", back, "You get", 44, gold, new Vector2(700f, 60f), center, new Vector2(400f, 350f), TextAnchor.MiddleCenter);
            UiKit.MakeImage("Divider", back, new Color(1f, 1f, 1f, 0.15f), new Vector2(4f, 440f), center, new Vector2(0f, 150f), false);
            BuildGrid(back, -400f, giveCells, true);
            BuildGrid(back, 400f, getCells, false);

            var stepColor = new Color(0.25f, 0.5f, 0.65f);
            minusButton = UiKit.MakeButton("MinusButton", back, "-", stepColor, new Vector2(90f, 80f), center, new Vector2(-715f, -170f), 56, out _);
            slider = BuildSlider(back, new Vector2(-410f, -170f), new Vector2(460f, 30f));
            plusButton = UiKit.MakeButton("PlusButton", back, "+", stepColor, new Vector2(90f, 80f), center, new Vector2(-105f, -170f), 56, out _);
            maxButton = UiKit.MakeButton("MaxButton", back, "Max", stepColor, new Vector2(140f, 80f), center, new Vector2(30f, -170f), 40, out _);
            minusButton.onClick.AddListener(() => SetTimes(times - 1));
            plusButton.onClick.AddListener(() => SetTimes(times + 1));
            maxButton.onClick.AddListener(() => SetTimes(double.MaxValue));
            slider.onValueChanged.AddListener(v => SetTimes(MarketLogic.TimesFromSlider(v, Max(Selected()))));
            previewText = UiKit.MakeText("Preview", back, "", 36, Color.white, new Vector2(650f, 130f), center, new Vector2(445f, -170f), TextAnchor.MiddleCenter);

            messageText = UiKit.MakeText("Message", back, "", 34, new Color(1f, 0.93f, 0.55f), new Vector2(1500f, 50f), center, new Vector2(0f, -285f), TextAnchor.MiddleCenter);
            tradeButton = UiKit.MakeButton("TradeButton", back, "Trade", TradeGray, new Vector2(340f, 100f), center, new Vector2(-200f, -385f), 44, out _);
            tradeButton.transition = Selectable.Transition.None; // gray or green, set in Refresh
            tradeButton.onClick.AddListener(Ask);
            Button close = UiKit.MakeButton("CloseButton", back, "Close", new Color(0.55f, 0.35f, 0.2f), new Vector2(340f, 100f), center, new Vector2(200f, -385f), 44, out _);
            close.onClick.AddListener(Close);
            BuildConfirm(dim);
            panel.SetActive(false);
        }

        // One square for every resource, three in a row. More rows make the cells smaller.
        void BuildGrid(Transform parent, float centerX, List<Cell> cells, bool isGive)
        {
            var center = new Vector2(0.5f, 0.5f);
            int rows = (ResourceWallet.TypeCount + Columns - 1) / Columns;
            float step = Mathf.Min(CellHeight + 10f, GridHeight / rows);
            float scale = step / (CellHeight + 10f);

            for (int i = 0; i < ResourceWallet.TypeCount; i++)
            {
                var type = (ResourceType)i;
                float x = centerX + (i % Columns - (Columns - 1) * 0.5f) * (CellWidth + 12f) * scale;
                float y = GridTop - step * (i / Columns + 0.5f);
                // The root is the frame of the selection, the cell lies on it.
                RectTransform root = UiKit.MakeImage((isGive ? "Give" : "Get") + type, parent, Color.clear, new Vector2(CellWidth, CellHeight), center, new Vector2(x, y), true);
                root.localScale = new Vector3(scale, scale, 1f);
                RectTransform body = UiKit.MakeImage("Body", root, new Color(0.2f, 0.32f, 0.4f), new Vector2(CellWidth - 14f, CellHeight - 14f), center, Vector2.zero, false);

                var cell = new Cell { type = type, frame = root.GetComponent<Image>() };
                cell.button = root.gameObject.AddComponent<Button>();
                cell.button.transition = Selectable.Transition.None; // the colors are set in Refresh
                // The name over the square; the square is empty, a picture of the resource comes later.
                cell.name = UiKit.MakeText("Name", body, type.ToString(), 26, Color.white, new Vector2(CellWidth - 18f, 30f), center, new Vector2(0f, 69f), TextAnchor.MiddleCenter);
                cell.name.resizeTextForBestFit = true; // a long name gets smaller and stays on one line
                cell.name.resizeTextMinSize = 12;
                cell.name.resizeTextMaxSize = 26;
                cell.name.verticalOverflow = VerticalWrapMode.Truncate;
                cell.square = UiKit.MakeImage("Icon", body, Color.gray, new Vector2(86f, 86f), center, new Vector2(0f, 10f), false).GetComponent<Image>();
                cell.amount = UiKit.MakeText("Amount", body, "", 30, Color.white, new Vector2(CellWidth - 20f, 32f), center, new Vector2(0f, -49f), TextAnchor.MiddleCenter);
                cell.note = UiKit.MakeText("Note", body, "", 20, new Color(1f, 0.85f, 0.3f), new Vector2(CellWidth - 20f, 22f), center, new Vector2(0f, -73f), TextAnchor.MiddleCenter);
                if (isGive) cell.button.onClick.AddListener(() => PickGive(type));
                else cell.button.onClick.AddListener(() => PickGet(type));
                cells.Add(cell);
            }
        }

        static Slider BuildSlider(Transform parent, Vector2 position, Vector2 size)
        {
            var center = new Vector2(0.5f, 0.5f);
            RectTransform root = UiKit.MakeImage("TimesSlider", parent, new Color(0f, 0f, 0f, 0.45f), size, center, position, true);
            RectTransform fillArea = UiKit.MakeImage("FillArea", root, Color.clear, Vector2.zero, center, Vector2.zero, false);
            UiKit.Stretch(fillArea);
            RectTransform fill = UiKit.MakeImage("Fill", fillArea, new Color(0.3f, 0.65f, 0.3f), Vector2.zero, center, Vector2.zero, false);
            UiKit.Stretch(fill);
            RectTransform handleArea = UiKit.MakeImage("HandleArea", root, Color.clear, Vector2.zero, center, Vector2.zero, false);
            UiKit.Stretch(handleArea);
            handleArea.offsetMin = new Vector2(25f, 0f);
            handleArea.offsetMax = new Vector2(-25f, 0f);
            RectTransform handle = UiKit.MakeImage("Handle", handleArea, new Color(0.96f, 0.9f, 0.75f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(handle);
            handle.sizeDelta = new Vector2(50f, 45f); // wider and higher than the track

            var result = root.gameObject.AddComponent<Slider>();
            result.fillRect = fill;
            result.handleRect = handle;
            result.targetGraphic = handle.GetComponent<Image>();
            result.minValue = 0f;
            result.maxValue = 1f;
            return result;
        }

        static Color ColorOf(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Wood: return new Color(0.55f, 0.36f, 0.18f);
                case ResourceType.Acorns: return new Color(0.72f, 0.55f, 0.15f);
                case ResourceType.Nuts: return new Color(0.66f, 0.47f, 0.34f);
                case ResourceType.Apples: return new Color(0.8f, 0.18f, 0.18f);
                case ResourceType.Mushrooms: return new Color(0.55f, 0.35f, 0.62f);
                case ResourceType.Carrots: return new Color(0.92f, 0.5f, 0.08f);
                default: return new Color(0.25f, 0.55f, 0.55f);
            }
        }

        // A child of the panel's dark background, drawn last: it covers the whole screen and catches all clicks.
        void BuildConfirm(Transform parent)
        {
            var center = new Vector2(0.5f, 0.5f);
            RectTransform shade = UiKit.MakeImage("ConfirmDim", parent, new Color(0f, 0f, 0f, 0.55f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(shade);
            confirm = shade.gameObject;

            RectTransform box = UiKit.MakeImage("ConfirmWindow", shade, new Color(0.96f, 0.9f, 0.75f), new Vector2(900f, 420f), center, Vector2.zero, true);
            confirmText = UiKit.MakeText("ConfirmText", box, "", 46, new Color(0.25f, 0.15f, 0.07f), new Vector2(840f, 220f), center, new Vector2(0f, 70f), TextAnchor.MiddleCenter);
            yesButton = UiKit.MakeButton("YesButton", box, "Yes, trade", new Color(0.3f, 0.65f, 0.3f), new Vector2(340f, 110f), center, new Vector2(-190f, -120f), 40, out _);
            Button cancel = UiKit.MakeButton("CancelButton", box, "Cancel", new Color(0.65f, 0.4f, 0.25f), new Vector2(340f, 110f), center, new Vector2(190f, -120f), 40, out _);
            yesButton.onClick.AddListener(Confirm);
            cancel.onClick.AddListener(CloseConfirm);
            confirm.SetActive(false);
        }

        // The offer for the two selected squares, or -1.
        int Selected()
        {
            if (give == null || get == null) return -1;
            return MarketLogic.FindOffer(offers, give.Value, get.Value, sources, wallet.Store);
        }

        double Max(int index)
        {
            return index < 0 ? 0 : MarketLogic.MaxTrades(wallet.Store, offers[index]);
        }

        void PickGive(ResourceType type)
        {
            if (give != type)
            {
                give = type;
                get = null;
                times = 1;
            }
            Refresh();
        }

        void PickGet(ResourceType type)
        {
            if (get != type)
            {
                get = type;
                times = 1;
            }
            Refresh();
        }

        void SetTimes(double value)
        {
            times = MarketLogic.ClampTimes(value, Max(Selected()));
            Refresh();
        }

        void Ask()
        {
            int index = Selected();
            if (index < 0 || Max(index) < 1) return;
            confirmIndex = index;
            confirmTimes = times;
            confirm.SetActive(true);
            panelGroup.interactable = false;
            RefreshConfirm();
        }

        void Confirm()
        {
            if (!confirm.activeSelf) return;
            CloseConfirm();
            Trade(confirmIndex, confirmTimes);
        }

        void CloseConfirm()
        {
            confirm.SetActive(false);
            panelGroup.interactable = true;
        }

        void RefreshConfirm()
        {
            MarketOffer offer = offers[confirmIndex];
            bool can = MarketLogic.CanTrade(wallet.Store, offer, confirmTimes);
            confirmText.text = MarketLogic.ConfirmText(offer, confirmTimes) +
                               (can ? "" : "\n<color=#C0261A>Not enough resources</color>");
            yesButton.interactable = can;
        }

        void Open()
        {
            if (IsOpen || TripWindows.IsOpen || ProgressUI.IsOpen) return;
            give = null;
            get = null;
            times = 1;
            messageText.text = "";
            panel.SetActive(true);
            IsOpen = true;
            Refresh();
        }

        void Close()
        {
            CloseConfirm();
            panel.SetActive(false);
            IsOpen = false;
        }

        void Trade(int index, double amount)
        {
            if (!MarketLogic.TryTrade(wallet.Store, offers, index, amount, sources, out string error))
            {
                Debug.LogWarning("Market: could not trade: " + error);
                return;
            }
            saveSystem.SaveNow();
            MarketOffer o = offers[index];
            string text = "Traded: " + NumberFormatter.Format(o.giveAmount * amount) + " " + o.give +
                          " → " + NumberFormatter.Format(o.receiveAmount * amount) + " " + o.receive;
            Traded?.Invoke(text);
            messageText.text = text; // the banner of the game is hidden behind the panel
            messageHideAt = Time.unscaledTime + MessageSeconds;
            times = 1;
            Refresh();
        }

        void Update()
        {
            if (!IsOpen) return;
            Refresh(); // the dam toll and returning beavers change the amounts
            if (confirm.activeSelf) RefreshConfirm();
            if (Time.unscaledTime >= messageHideAt) messageText.text = "";
        }

        void Refresh()
        {
            ResourceWallet store = wallet.Store;
            // A selection can stop being possible (the last leftover of a locked resource is traded away).
            if (give != null && !MarketLogic.CanGive(give.Value, sources, store)) { give = null; get = null; }
            if (get != null && Selected() < 0) get = null;

            foreach (Cell cell in giveCells)
            {
                bool open = MarketLogic.CanGive(cell.type, sources, store);
                Paint(cell, open, open, give == cell.type, open ? "" : "Not available yet");
            }
            foreach (Cell cell in getCells)
            {
                bool open = sources.IsResourceAvailable(cell.type);
                int offer = give == null ? -1 : MarketLogic.FindOffer(offers, give.Value, cell.type, sources, store);
                string note = !open ? "Not available yet"
                    : offer < 0 ? ""
                    : NumberFormatter.Format(offers[offer].giveAmount) + " → " + NumberFormatter.Format(offers[offer].receiveAmount);
                Paint(cell, open, offer >= 0, get == cell.type, note);
            }

            int index = Selected();
            double max = Max(index);
            times = MarketLogic.ClampTimes(times, max);
            slider.interactable = max >= 1;
            slider.SetValueWithoutNotify((float)MarketLogic.SliderFromTimes(times, max));
            minusButton.interactable = max >= 1 && times > 1;
            plusButton.interactable = times < max;
            maxButton.interactable = times < max;
            bool canTrade = MarketLogic.CanPressTrade(store, offers, index, times);
            tradeButton.interactable = canTrade;
            tradeButton.image.color = canTrade ? TradeGreen : TradeGray;

            if (MarketLogic.VisibleOffers(offers, sources, store).Count == 0)
                previewText.text = "No trades yet. Build a dam to get new resources.";
            else if (index < 0)
                previewText.text = "Select what to give and what to get";
            else
                previewText.text = MarketLogic.PreviewText(offers[index], times) +
                                   (max >= 1 ? "" : "\n<color=#FF7B6B>Not enough resources</color>");
        }

        // known = the resource can be shown in color; active = it can be clicked now.
        void Paint(Cell cell, bool known, bool active, bool selected, string note)
        {
            cell.button.interactable = active;
            cell.frame.color = selected ? new Color(1f, 0.9f, 0.2f) : Color.clear;
            Color color = known ? ColorOf(cell.type) : new Color(0.35f, 0.35f, 0.35f);
            float alpha = active || selected ? 1f : 0.45f;
            color.a = alpha;
            cell.square.color = color;
            var white = new Color(1f, 1f, 1f, alpha);
            cell.name.color = white;
            cell.amount.color = white;
            cell.amount.text = NumberFormatter.Format(wallet.Store.Get(cell.type));
            cell.note.text = note;
        }
    }
}
