using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The Riverside Market (uGUI, built from code): the "Market" button next to "Orders" and the panel
    /// for barter: pick what to give and what to get, then how many times.
    /// A trade is instant and needs no task slot and no beaver.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class MarketUI : MonoBehaviour
    {
        class Cell
        {
            public ResourceType type;
            public Button button;
            public Image frame;
            public Image icon;
            public TMP_Text name;
            public TMP_Text amount;
            public Image padlock; // only on a locked slot
            public TMP_Text note; // "Locked", at the bottom of the slot
        }

        const int Columns = 4; // seven resources: four over three
        const float CellWidth = 132f;
        const float CellStep = 184f;
        const float FirstRow = 128f;
        const float PanelSide = 292f; // the middle of the two inner panels of the window picture
        const float MessageSeconds = 3f;
        const float TapMessageSeconds = 2f;

        /// <summary>True while the market panel is open (taps in the world are ignored then).</summary>
        public static bool IsOpen { get; private set; }

        /// <summary>A trade was made (the text for the banner).</summary>
        public event Action<string> Traded;

        WoodWallet wallet;
        SaveSystem saveSystem;
        MarketRates rates;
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
        TMP_Text previewText, previewText2;
        float messageHideAt;
        string message;

        // The "Are you sure?" window over the panel.
        CanvasGroup panelGroup;
        GameObject confirm;
        TMP_Text confirmText;
        Button yesButton;
        ResourceType confirmGive;
        ResourceType confirmGet;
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
            rates = new MarketRates(balance.tradeValues, balance.marketFee);
            UiKit.EnsureEventSystem();

            // The button is UNDER the order panel (900), so that panel covers it. The market panel is above it.
            Transform buttonCanvas = UiKit.MakeCanvas("MarketButtonCanvas", transform, 890);
            var bottomLeft = new Vector2(0f, 0f);
            Button button = UiKit.MakeButton("MarketButton", buttonCanvas, Texts.Get("market.button"), ButtonSkin.Blue,
                new Vector2(280f, 110f), bottomLeft, new Vector2(370f, 45f), 46, out _);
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

            // The window picture (3 : 2). Fits 1920x1080 and 2688x1242 (there the canvas is about 979 units high).
            Transform back = UiKit.MakePicture("MarketPanel", dim, UiSkin.MarketWindow, new Vector2(WindowGaps.Market.Width, WindowGaps.Market.Height), Vector2.zero, 0f, true).transform;
            panelGroup = back.gameObject.AddComponent<CanvasGroup>(); // switched off while the confirmation is open
            UiKit.MakeText("MarketTitle", back, Texts.Get("market.title"), 46, Color.white, new Vector2(500f, 80f), center, new Vector2(0f, 407f), TextAnchor.MiddleCenter, true);
            UiKit.MakeText("GiveHeader", back, Texts.Get("market.give"), 38, UiKit.Ink, new Vector2(500f, 44f), center, new Vector2(-PanelSide, 244f), TextAnchor.MiddleCenter, true);
            UiKit.MakeText("GetHeader", back, Texts.Get("market.get"), 38, UiKit.Ink, new Vector2(500f, 44f), center, new Vector2(PanelSide, 244f), TextAnchor.MiddleCenter, true);
            BuildGrid(back, -PanelSide, giveCells, true);
            BuildGrid(back, PanelSide, getCells, false);

            minusButton = UiKit.MakeButton("MinusButton", back, "-", ButtonSkin.Blue, new Vector2(WindowGaps.MarketRowHeight, WindowGaps.MarketRowHeight), center, new Vector2(WindowGaps.MarketMinusX, WindowGaps.MarketRowY), 44, out _);
            slider = BuildSlider(back, new Vector2(WindowGaps.MarketSliderX, WindowGaps.MarketRowY), new Vector2(WindowGaps.MarketSliderWidth, WindowGaps.MarketRowHeight));
            plusButton = UiKit.MakeButton("PlusButton", back, "+", ButtonSkin.Blue, new Vector2(WindowGaps.MarketRowHeight, WindowGaps.MarketRowHeight), center, new Vector2(WindowGaps.MarketPlusX, WindowGaps.MarketRowY), 44, out _);
            maxButton = UiKit.MakeButton("MaxButton", back, Texts.Get("market.max"), ButtonSkin.Blue, new Vector2(WindowGaps.MarketMaxWidth, WindowGaps.MarketRowHeight), center, new Vector2(WindowGaps.MarketMaxX, WindowGaps.MarketRowY), 32, out _);
            minusButton.onClick.AddListener(() => SetTimes(times - 1));
            plusButton.onClick.AddListener(() => SetTimes(times + 1));
            maxButton.onClick.AddListener(() => SetTimes(double.MaxValue));
            slider.onValueChanged.AddListener(v => SetTimes(MarketLogic.TimesFromSlider(v, Max())));
            // Under the two panels, one line in each, so that no text runs over the wooden bar between them.
            previewText = UiKit.MakeText("Preview", back, "", 30, UiKit.Ink, new Vector2(WindowGaps.MarketPreviewWidth, WindowGaps.MarketPreviewHeight), center, new Vector2(-WindowGaps.MarketPreviewX, WindowGaps.MarketPreviewY), TextAnchor.MiddleCenter);
            previewText2 = UiKit.MakeText("PreviewHave", back, "", 30, UiKit.Ink, new Vector2(WindowGaps.MarketPreviewWidth, WindowGaps.MarketPreviewHeight), center, new Vector2(WindowGaps.MarketPreviewX, WindowGaps.MarketPreviewY), TextAnchor.MiddleCenter);
            foreach (TMP_Text t in new[] { previewText, previewText2 })
            {
                t.textWrappingMode = TextWrappingModes.NoWrap;
                UiKit.Shrink(t, 22f);
            }

            tradeButton = UiKit.MakeButton("TradeButton", back, Texts.Get("market.trade"), ButtonSkin.Green, new Vector2(300f, WindowGaps.Market.ButtonHeight), center, new Vector2(-170f, WindowGaps.Market.ButtonY), 36, out _);
            tradeButton.onClick.AddListener(Ask);
            Button close = UiKit.MakeButton("CloseButton", back, Texts.Get("common.close"), ButtonSkin.Brown, new Vector2(300f, WindowGaps.Market.ButtonHeight), center, new Vector2(170f, WindowGaps.Market.ButtonY), 36, out _);
            close.onClick.AddListener(Close);
            BuildConfirm(dim);
            panel.SetActive(false);
        }

        // One slot for every resource, three in a row: the name over the icon, the amount under it.
        void BuildGrid(Transform parent, float centerX, List<Cell> cells, bool isGive)
        {
            var center = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < ResourceWallet.TypeCount; i++)
            {
                var type = (ResourceType)i;
                int inRow = Math.Min(Columns, ResourceWallet.TypeCount - i / Columns * Columns);
                float x = centerX + (i % Columns - (inRow - 1) * 0.5f) * (CellWidth + 2f);
                float y = FirstRow - CellStep * (i / Columns);
                RectTransform root = UiKit.MakeImage((isGive ? "Give" : "Get") + type, parent, Color.clear, new Vector2(CellWidth, CellStep - 4f), center, new Vector2(x, y), true);

                var cell = new Cell { type = type };
                cell.button = root.gameObject.AddComponent<Button>();
                cell.button.transition = Selectable.Transition.None; // the looks are set in Refresh
                cell.name = UiKit.MakeText("Name", root, type.ToString(), 24, UiKit.Ink, new Vector2(CellWidth - 4f, 28f), center, new Vector2(0f, 78f), TextAnchor.MiddleCenter, true);
                UiKit.Shrink(cell.name, 14f);
                cell.frame = UiKit.MakePicture("Slot", root, UiSkin.Slot(SlotSkin.Normal), new Vector2(114f, 114f), new Vector2(0f, 3f), 30f);
                cell.icon = UiKit.MakePicture("Icon", cell.frame.transform, ResourceIcons.Get(type), new Vector2(80f, 80f), Vector2.zero);
                cell.icon.preserveAspect = true;
                cell.amount = UiKit.MakeText("Amount", root, "", 30, UiKit.Ink, new Vector2(CellWidth - 4f, 32f), center, new Vector2(0f, -73f), TextAnchor.MiddleCenter, true);
                // A locked slot: the padlock over the icon, one short word under it, both inside the slot.
                cell.padlock = UiKit.MakePicture("Padlock", cell.frame.transform, UiSkin.Padlock, new Vector2(32f, 38f), new Vector2(0f, 16f));
                cell.note = UiKit.MakeText("Note", cell.frame.transform, "", Readability.LockedFontSize, Color.white,
                                           new Vector2(102f, 34f), center, new Vector2(0f, -30f), TextAnchor.MiddleCenter, true);
                cell.note.textWrappingMode = TextWrappingModes.NoWrap;
                UiSkin.UseThickOutline(cell.note);
                if (isGive) cell.button.onClick.AddListener(() => PickGive(type));
                else cell.button.onClick.AddListener(() => PickGet(type));
                cells.Add(cell);
            }
        }

        static Slider BuildSlider(Transform parent, Vector2 position, Vector2 size)
        {
            var center = new Vector2(0.5f, 0.5f);
            // A brown track in the frame of the buttons, the green of the Trade button in it.
            RectTransform root = UiKit.MakeImage("TimesSlider", parent, Color.white, size, center, position, true);
            UiSkin.Dress(root.GetComponent<Image>(), UiSkin.SliderTrack, 17.5f);
            RectTransform fillArea = UiKit.MakeImage("FillArea", root, Color.clear, Vector2.zero, center, Vector2.zero, false);
            UiKit.Stretch(fillArea);
            fillArea.offsetMin = new Vector2(8f, 8f);
            fillArea.offsetMax = new Vector2(-8f, -8f);
            RectTransform fill = UiKit.MakeImage("Fill", fillArea, Color.white, Vector2.zero, center, Vector2.zero, false);
            UiKit.Stretch(fill);
            UiSkin.Dress(fill.GetComponent<Image>(), UiSkin.SliderFill, 9.5f);
            RectTransform handleArea = UiKit.MakeImage("HandleArea", root, Color.clear, Vector2.zero, center, Vector2.zero, false);
            UiKit.Stretch(handleArea);
            handleArea.offsetMin = new Vector2(24f, 0f);
            handleArea.offsetMax = new Vector2(-24f, 0f);
            // The handle: a small green button with a soft shadow and a light middle; gray while there is nothing to choose.
            RectTransform handle = UiKit.MakeImage("Handle", handleArea, Color.clear, Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(handle);
            // The handle is as high as the track, 64 at least (a finger), so it is easy to hit.
            float grip = Mathf.Max(WindowGaps.MarketHandle, size.y);
            handle.sizeDelta = new Vector2(grip, grip - size.y);
            Image shadow = Part("Shadow", handle, new Vector2(grip, grip), new Vector2(2f, -5f));
            UiSkin.Dress(shadow, UiSkin.Button(ButtonSkin.Green), 26f);
            shadow.color = new Color(0f, 0f, 0f, 0.3f);
            Image face = Part("Face", handle, new Vector2(grip, grip), Vector2.zero);
            UiSkin.Dress(face, UiSkin.Button(ButtonSkin.Green), 26f);
            Image light = Part("Light", handle, new Vector2(grip * 0.45f, grip * 0.45f), new Vector2(0f, 2f)); // inside the face: the handle stays a square of the full size
            light.sprite = UiSkin.Glow;
            light.color = new Color(1f, 1f, 1f, 0.6f);

            var result = root.gameObject.AddComponent<Slider>();
            result.fillRect = fill;
            result.handleRect = handle;
            result.targetGraphic = face;
            result.transition = Selectable.Transition.SpriteSwap;
            result.spriteState = new SpriteState { disabledSprite = UiSkin.Button(ButtonSkin.Gray) };
            result.minValue = 0f;
            result.maxValue = 1f;
            return result;
        }

        static Image Part(string name, Transform parent, Vector2 size, Vector2 offset)
        {
            var center = new Vector2(0.5f, 0.5f);
            return UiKit.MakeImage(name, parent, Color.white, size, center, offset, false).GetComponent<Image>();
        }

        // A child of the panel's dark background, drawn last: it covers the whole screen and catches all clicks.
        void BuildConfirm(Transform parent)
        {
            var center = new Vector2(0.5f, 0.5f);
            RectTransform shade = UiKit.MakeImage("ConfirmDim", parent, new Color(0f, 0f, 0f, 0.55f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(shade);
            confirm = shade.gameObject;

            Transform box = UiKit.MakePicture("ConfirmWindow", shade, UiSkin.PlainWindow, new Vector2(980f, 520f), Vector2.zero, 80f, true).transform;
            confirmText = UiKit.MakeText("ConfirmText", box, "", 46, UiKit.Ink, new Vector2(780f, 220f), center, new Vector2(0f, 55f), TextAnchor.MiddleCenter);
            UiKit.Shrink(confirmText, 28f);
            yesButton = UiKit.MakeButton("YesButton", box, Texts.Get("market.yes"), ButtonSkin.Green, new Vector2(340f, 100f), center, new Vector2(-190f, -125f), 40, out _);
            Button cancel = UiKit.MakeButton("CancelButton", box, Texts.Get("common.cancel"), ButtonSkin.Brown, new Vector2(340f, 100f), center, new Vector2(190f, -125f), 40, out _);
            yesButton.onClick.AddListener(Confirm);
            cancel.onClick.AddListener(CloseConfirm);
            confirm.SetActive(false);
        }

        // How much can be given: 0 until both squares are picked.
        double Max()
        {
            return give == null || get == null ? 0 : MarketLogic.MaxFitting(wallet.Store, rates, give.Value, get.Value);
        }

        // A new pair starts with the smallest amount that gives 1 piece (or with all there is, if that is less).
        void StartAmount()
        {
            times = give == null || get == null ? 1
                : MarketLogic.ClampTimes(MarketLogic.MinAmount(rates, give.Value, get.Value), Max());
        }

        void PickGive(ResourceType type)
        {
            if (give != type)
            {
                give = type;
                if (get == type) get = null;
                StartAmount();
            }
            message = null;
            Refresh();
        }

        void PickGet(ResourceType type)
        {
            // A gray square cannot be picked, a tap on it says why.
            message = MarketLogic.TapText(rates, give, type, sources);
            if (message != null)
            {
                messageHideAt = Time.unscaledTime + TapMessageSeconds;
                Refresh();
                return;
            }
            if (get != type)
            {
                get = type;
                StartAmount();
            }
            Refresh();
        }

        void SetTimes(double value)
        {
            times = MarketLogic.ClampTimes(value, Max());
            Refresh();
        }

        void Ask()
        {
            if (MarketLogic.WhyNotTrade(wallet.Store, rates, give, get, sources, times) != TradeBlock.None) return;
            confirmGive = give.Value;
            confirmGet = get.Value;
            confirmTimes = times;
            confirm.SetActive(true);
            panelGroup.interactable = false;
            RefreshConfirm();
        }

        void Confirm()
        {
            if (!confirm.activeSelf) return;
            CloseConfirm();
            Trade(confirmGive, confirmGet, confirmTimes);
        }

        void CloseConfirm()
        {
            confirm.SetActive(false);
            panelGroup.interactable = true;
        }

        void RefreshConfirm()
        {
            TradeBlock block = MarketLogic.WhyNotTrade(wallet.Store, rates, confirmGive, confirmGet, sources, confirmTimes);
            bool can = block == TradeBlock.None;
            confirmText.text = MarketLogic.ConfirmText(rates, confirmGive, confirmGet, confirmTimes) +
                               "\n" + CostText.Line(confirmGive, wallet.Store.Get(confirmGive), confirmTimes) +
                               (can ? "" : "\n<color=" + CostText.Red + ">" + (block == TradeBlock.NotEnough ? Texts.Get("market.notEnough")
                                   : MarketLogic.BlockText(block, confirmGive, MarketLogic.Space(wallet.Store, confirmGet))) + "</color>");
            yesButton.interactable = can;
        }

        void Open()
        {
            if (IsOpen || TripWindows.IsOpen || ProgressUI.IsOpen || StorageUI.IsOpen || VillageUI.IsOpen) return;
            give = null;
            get = null;
            times = 1;
            message = null;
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

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        public double DevFee => rates.Fee;
        public double DevPreview(ResourceType give, ResourceType get, double amount) => rates.Received(give, get, amount);

        /// <summary>Scenarios: gives an amount of one resource for another, the way the Trade button does.</summary>
        public string DevTrade(ResourceType give, ResourceType get, double amount, out double received)
        {
            double before = wallet.Store.Get(get);
            Trade(give, get, amount);
            received = wallet.Store.Get(get) - before;
            return received > 0.0 ? null : "the trade did not happen";
        }
#endif

        void Trade(ResourceType from, ResourceType to, double amount)
        {
            if (!MarketLogic.TryTrade(wallet.Store, rates, from, to, amount, sources, out double received, out string error))
            {
                Debug.LogWarning("Market: could not trade: " + error);
                return;
            }
            saveSystem.SaveNow();
            string text = Texts.Get("market.done", NumberFormatter.Format(amount), ResourceNames.Word(from, amount),
                                    NumberFormatter.Format(received), ResourceNames.Word(to, received));
            Traded?.Invoke(text);
            message = text; // the messages of the game are hidden behind the panel
            messageHideAt = Time.unscaledTime + MessageSeconds;
            StartAmount();
            Refresh();
        }

        void Update()
        {
            if (!IsOpen) return;
            Refresh(); // the dam toll and returning beavers change the amounts
            if (confirm.activeSelf) RefreshConfirm();
            if (Time.unscaledTime >= messageHideAt) message = null;
        }

        void Refresh()
        {
            ResourceWallet store = wallet.Store;
            if (give != null && !MarketLogic.IsOpen(give.Value, sources)) give = null;
            if (get != null && (!MarketLogic.IsOpen(get.Value, sources) || get == give)) get = null;

            double max = Max();
            times = MarketLogic.ClampTimes(times, max);

            foreach (Cell cell in giveCells)
            {
                bool open = MarketLogic.IsOpen(cell.type, sources);
                Paint(cell, open, open, give == cell.type,
                      MarketLogic.CellNumber(true, open, store.Get(cell.type), 0.0, false, 1.0));
            }
            foreach (Cell cell in getCells)
            {
                bool open = MarketLogic.IsOpen(cell.type, sources);
                // Under each square: what the chosen amount would give.
                double receive = give != null && get != null ? rates.Received(give.Value, cell.type, times) : 0.0;
                Paint(cell, open, open && give != cell.type, get == cell.type,
                      MarketLogic.CellNumber(false, open, store.Get(cell.type), receive, false, 1.0));
                cell.button.interactable = true; // also the gray ones answer a tap (the looks do not change)
            }

            slider.interactable = max >= 1;
            slider.SetValueWithoutNotify((float)MarketLogic.SliderFromTimes(times, max));
            minusButton.interactable = max >= 1 && times > 1;
            plusButton.interactable = times < max;
            maxButton.interactable = times < max;
            // Gray while something is missing (the button swaps its picture itself); the text says what.
            TradeBlock block = MarketLogic.WhyNotTrade(store, rates, give, get, sources, times);
            tradeButton.interactable = block == TradeBlock.None;

            if (message != null)
                previewText.text = message;
            else if (!MarketLogic.HasAnyPair(rates, sources))
                previewText.text = Texts.Get("market.none").Replace(". ", ".\n"); // two short lines, one on each side of the bar
            else
                previewText.text = MarketLogic.StatusText(store, rates, give, get, sources, times);
            // Never empty: the preview, or the hint of what to do next; what you have goes right of the bar.
            previewText.text = MarketLogic.PreviewParts(previewText.text, give.HasValue, get.HasValue, out string second);
            previewText2.text = second;
        }

        // known = the resource can be shown in color; active = it can be clicked now.
        void Paint(Cell cell, bool known, bool active, bool selected, string number)
        {
            cell.button.interactable = active;
            SlotSkin skin = selected ? SlotSkin.Selected : known && active ? SlotSkin.Normal : SlotSkin.Off;
            Sprite frame = UiSkin.Slot(skin);
            if (cell.frame.sprite != frame) cell.frame.sprite = frame;
            float alpha = active || selected ? 1f : 0.5f;
            cell.icon.color = known ? new Color(1f, 1f, 1f, alpha) : new Color(0.3f, 0.3f, 0.3f, 0.35f);
            // The names stay as dark as any text (a locked slot is shown by the padlock and the dimmed icon, never by pale letters).
            var ink = UiKit.Ink;
            ink.a = Readability.TileNameAlpha;
            cell.name.color = ink;
            cell.amount.color = ink;
            cell.amount.text = number;
            // Locked: a smaller, higher icon makes room for the word.
            cell.icon.rectTransform.sizeDelta = known ? new Vector2(80f, 80f) : new Vector2(62f, 62f);
            cell.icon.rectTransform.anchoredPosition = known ? Vector2.zero : new Vector2(0f, 16f);
            cell.padlock.enabled = !known;
            cell.note.text = known ? "" : Texts.Get("market.lockedShort");
        }
    }
}
