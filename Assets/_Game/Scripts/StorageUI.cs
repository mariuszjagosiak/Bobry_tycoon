using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The storage (uGUI, built from code): the "Storage" button next to "Market" and the window with every
    /// resource: its icon, name, "amount / limit" and a bar (red when full); a locked one is dimmed. With a full
    /// resource a hint says how to raise the limit. In the style of the market window.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class StorageUI : MonoBehaviour
    {
        class Cell
        {
            public ResourceType type;
            public Image frame;
            public Image icon;
            public TMP_Text name;
            public TMP_Text amount;
            public Image padlock;
            public TMP_Text note;
            public Image bar;
            public Image fill;
            public Button bin;
        }

        const int Columns = 4; // four in the left inner panel of the window picture, the rest in the right one
        const float CellWidth = 134f;
        const float PanelSide = 292f;
        const float BarWidth = 112f, BarHeight = 18f;
        static readonly Color BarBack = new Color(0.35f, 0.22f, 0.12f, 0.85f);
        static readonly Color FullRed = new Color(0.82f, 0.17f, 0.12f);
        TMP_Text hint;

        // The window "Discard <resource>" over the storage.
        SaveSystem saveSystem;
        CanvasGroup panelGroup;
        GameObject discard;
        TMP_Text discardTitle, discardText;
        Slider discardSlider;
        Button discardMinus, discardPlus, discardAll, discardConfirm;
        ResourceType discardType;
        double discardAmount = 1;

        /// <summary>True while the storage window is open (taps in the world are ignored then).</summary>
        public static bool IsOpen { get; private set; }

        WoodWallet wallet;
        ResourceSources sources;
        GameObject panel;
        readonly List<Cell> cells = new List<Cell>();

        void Awake()
        {
            IsOpen = false; // static values can survive between Play sessions
        }

        void OnDestroy()
        {
            IsOpen = false;
        }

        public void Init(WoodWallet woodWallet, ResourceSources resourceSources, SaveSystem save)
        {
            saveSystem = save;
            wallet = woodWallet;
            sources = resourceSources;
            UiKit.EnsureEventSystem();

            // Like the market button: under the order panel, the window above it.
            Transform buttonCanvas = UiKit.MakeCanvas("StorageButtonCanvas", transform, 890);
            Button button = ProgressUI.MakeHudButton("StorageButton", buttonCanvas, Texts.Get("storage.button"), ButtonSkin.Green);
            button.onClick.AddListener(Open);
            BuildPanel(UiKit.MakeCanvas("StoragePanelCanvas", transform, 950));
        }

        void BuildPanel(Transform canvas)
        {
            var center = new Vector2(0.5f, 0.5f);
            RectTransform dim = UiKit.MakeImage("StorageDim", canvas, new Color(0f, 0f, 0f, 0.65f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(dim);
            panel = dim.gameObject;

            Transform back = UiKit.MakePicture("StoragePanel", dim, UiSkin.MarketWindow, new Vector2(WindowGaps.Storage.Width, WindowGaps.Storage.Height), Vector2.zero, 0f, true).transform;
            panelGroup = back.gameObject.AddComponent<CanvasGroup>(); // switched off while the discard window is open
            UiKit.MakeText("StorageTitle", back, Texts.Get("storage.title"), 46, Color.white, new Vector2(500f, 80f), center, new Vector2(0f, 407f), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < ResourceWallet.TypeCount; i++) cells.Add(BuildCell(back, (ResourceType)i, i));
            hint = UiKit.MakeText("Hint", back, "", 32, FullRed, new Vector2(1000f, WindowGaps.StorageHintHeight), center, new Vector2(0f, WindowGaps.StorageHintY), TextAnchor.MiddleCenter, true);
            UiKit.Shrink(hint, 20f);
            Button close = UiKit.MakeButton("CloseButton", back, Texts.Get("common.close"), ButtonSkin.Brown, new Vector2(300f, WindowGaps.Storage.ButtonHeight), center, new Vector2(0f, WindowGaps.Storage.ButtonY), 38, out _);
            close.onClick.AddListener(Close);
            BuildDiscard(dim);
            panel.SetActive(false);
        }

        // The name over the icon, the amount under it. The amount has the whole width of the cell for "/ limit".
        Cell BuildCell(Transform parent, ResourceType type, int i)
        {
            var center = new Vector2(0.5f, 0.5f);
            float middle = i < Columns ? -PanelSide : PanelSide;
            int inRow = i < Columns ? Columns : ResourceWallet.TypeCount - Columns;
            float x = middle + (i % Columns - (inRow - 1) * 0.5f) * CellWidth;
            RectTransform root = UiKit.MakeImage(type.ToString(), parent, Color.clear, new Vector2(CellWidth, 250f), center, new Vector2(x, 70f), false);

            var cell = new Cell { type = type };
            cell.name = UiKit.MakeText("Name", root, type.ToString(), 28, UiKit.Ink, new Vector2(CellWidth - 4f, 34f), center, new Vector2(0f, 96f), TextAnchor.MiddleCenter, true);
            UiKit.Shrink(cell.name, 14f);
            cell.frame = UiKit.MakePicture("Slot", root, UiSkin.Slot(SlotSkin.Normal), new Vector2(126f, 126f), new Vector2(0f, 3f), 36f);
            cell.icon = UiKit.MakePicture("Icon", cell.frame.transform, ResourceIcons.Get(type), new Vector2(86f, 86f), Vector2.zero);
            cell.icon.preserveAspect = true;
            cell.amount = UiKit.MakeText("Amount", root, "", 34, UiKit.Ink, new Vector2(CellWidth - 8f, 68f), center, new Vector2(0f, -112f), TextAnchor.MiddleCenter, true);
            cell.amount.textWrappingMode = TextWrappingModes.Normal; // the value over the limit: two lines, so that neighbours never touch
            UiKit.Shrink(cell.amount, 18f);
            RectTransform bar = UiKit.MakeImage("Bar", root, BarBack, new Vector2(BarWidth, BarHeight), center, new Vector2(0f, -164f), false);
            cell.bar = bar.GetComponent<Image>();
            cell.bar.sprite = UiSkin.Rounded;
            // From the left end of the bar.
            RectTransform fill = UiKit.MakeImage("Fill", bar, Color.white, new Vector2(0f, BarHeight - 6f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), false);
            fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = new Vector2(3f, 0f);
            cell.fill = fill.GetComponent<Image>();
            // The bin under the bar: throws some of this resource away.
            cell.bin = UiKit.MakeButton("Discard" + type + "Button", root, "", ButtonSkin.Brown, new Vector2(64f, 64f), center, new Vector2(0f, -216f), 20, out _);
            UiKit.MakePicture("Bin", cell.bin.transform, UiSkin.Bin, new Vector2(32f, 38f), new Vector2(0f, 2f)).raycastTarget = false;
            cell.bin.onClick.AddListener(() => OpenDiscard(type));
            cell.padlock = UiKit.MakePicture("Padlock", cell.frame.transform, UiSkin.Padlock, new Vector2(38f, 45f), new Vector2(0f, 20f));
            cell.note = UiKit.MakeText("Note", cell.frame.transform, "", Readability.LockedFontSize, Color.white,
                                       new Vector2(114f, 34f), center, new Vector2(0f, -36f), TextAnchor.MiddleCenter, true);
            cell.note.textWrappingMode = TextWrappingModes.NoWrap;
            UiSkin.UseThickOutline(cell.note);
            return cell;
        }

        // A child of the dark background, drawn last: it covers the storage window and catches all clicks (as the question of the market).
        void BuildDiscard(Transform parent)
        {
            var center = new Vector2(0.5f, 0.5f);
            RectTransform shade = UiKit.MakeImage("DiscardDim", parent, new Color(0f, 0f, 0f, 0.55f), Vector2.zero, center, Vector2.zero, true);
            UiKit.Stretch(shade);
            discard = shade.gameObject;
            Transform box = UiKit.MakePicture("DiscardPanel", shade, UiSkin.PlainWindow, new Vector2(WindowGaps.Discard.Width, WindowGaps.Discard.Height), Vector2.zero, 80f, true).transform;
            discardTitle = UiKit.MakeText("DiscardTitle", box, "", 46, UiKit.Ink, new Vector2(780f, WindowGaps.DiscardTitleHeight), center, new Vector2(0f, WindowGaps.DiscardTitleY), TextAnchor.MiddleCenter, true);
            discardText = UiKit.MakeText("DiscardAmount", box, "", 38, UiKit.Ink, new Vector2(780f, 50f), center, new Vector2(0f, WindowGaps.DiscardAmountY), TextAnchor.MiddleCenter);
            UiKit.Shrink(discardText, 24f);

            const float row = WindowGaps.MarketRowHeight;
            discardMinus = UiKit.MakeButton("DiscardMinusButton", box, "-", ButtonSkin.Blue, new Vector2(row, row), center, new Vector2(WindowGaps.DiscardMinusX, WindowGaps.DiscardRowY), 44, out _);
            discardSlider = MarketUI.BuildSlider(box, new Vector2(WindowGaps.DiscardSliderX, WindowGaps.DiscardRowY), new Vector2(WindowGaps.DiscardSliderWidth, row));
            discardPlus = UiKit.MakeButton("DiscardPlusButton", box, "+", ButtonSkin.Blue, new Vector2(row, row), center, new Vector2(WindowGaps.DiscardPlusX, WindowGaps.DiscardRowY), 44, out _);
            discardAll = UiKit.MakeButton("DiscardAllButton", box, Texts.Get("storage.discardAll"), ButtonSkin.Blue, new Vector2(WindowGaps.DiscardAllWidth, row), center, new Vector2(WindowGaps.DiscardAllX, WindowGaps.DiscardRowY), 32, out _);
            discardMinus.onClick.AddListener(() => SetDiscard(discardAmount - 1));
            discardPlus.onClick.AddListener(() => SetDiscard(discardAmount + 1));
            discardAll.onClick.AddListener(() => SetDiscard(double.MaxValue));
            discardSlider.onValueChanged.AddListener(v => SetDiscard(MarketLogic.TimesFromSlider(v, DiscardLogic.Most(Have(discardType)))));

            TMP_Text warning = UiKit.MakeText("DiscardWarning", box, Texts.Get("storage.discardWarning"), 32, FullRed, new Vector2(800f, WindowGaps.DiscardWarningHeight), center, new Vector2(0f, WindowGaps.DiscardWarningY), TextAnchor.MiddleCenter, true);
            UiKit.Shrink(warning, 22f);
            discardConfirm = UiKit.MakeButton("DiscardConfirmButton", box, Texts.Get("storage.discardConfirm"), ButtonSkin.Green, new Vector2(340f, WindowGaps.Discard.ButtonHeight), center, new Vector2(-190f, WindowGaps.Discard.ButtonY), 36, out _);
            Button cancel = UiKit.MakeButton("CancelButton", box, Texts.Get("common.cancel"), ButtonSkin.Brown, new Vector2(340f, WindowGaps.Discard.ButtonHeight), center, new Vector2(190f, WindowGaps.Discard.ButtonY), 36, out _);
            discardConfirm.onClick.AddListener(ConfirmDiscard);
            cancel.onClick.AddListener(CloseDiscard);
            discard.SetActive(false);
        }

        // What the player sees of it: without the tolls that the animals still carry.
        double Have(ResourceType type) => TollDisplay.Shown(type, wallet.Store.Get(type));

        void OpenDiscard(ResourceType type)
        {
            if (DiscardLogic.Most(Have(type)) < 1.0) return;
            discardType = type;
            discardAmount = 1;
            discard.SetActive(true);
            panelGroup.interactable = false;
            RefreshDiscard();
        }

        void CloseDiscard()
        {
            discard.SetActive(false);
            panelGroup.interactable = true;
        }

        void SetDiscard(double amount)
        {
            discardAmount = DiscardLogic.Clamp(amount, Have(discardType));
            RefreshDiscard();
        }

        // Beavers that wait with their load bring it in by themselves as soon as there is room (TripManager).
        void ConfirmDiscard()
        {
            if (!discard.activeSelf) return;
            if (DiscardLogic.Discard(wallet.Store, discardType, discardAmount, Have(discardType)) > 0.0) saveSystem.SaveNow();
            CloseDiscard();
            Refresh();
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Scenarios: the discard window from the bin to Confirm.</summary>
        public string DevDiscard(ResourceType type, double amount)
        {
            if (!IsOpen) Open();
            if (!IsOpen) return "another window is open";
            double before = wallet.Store.Get(type);
            OpenDiscard(type);
            if (!discard.activeSelf) { Close(); return "nothing to discard"; }
            SetDiscard(amount);
            ConfirmDiscard();
            Close();
            return wallet.Store.Get(type) < before ? null : "nothing was discarded";
        }
#endif

        void RefreshDiscard()
        {
            double have = Have(discardType), most = DiscardLogic.Most(have);
            discardAmount = Math.Max(1.0, DiscardLogic.Clamp(discardAmount, have));
            discardTitle.text = Texts.Get("storage.discardTitle", ResourceNames.Word(discardType, 2.0));
            discardText.text = Texts.Get("storage.discardAmount", NumberFormatter.Format(most >= 1.0 ? discardAmount : 0.0), NumberFormatter.Format(have));
            discardSlider.interactable = most >= 1.0;
            discardSlider.SetValueWithoutNotify((float)MarketLogic.SliderFromTimes(discardAmount, most));
            discardMinus.interactable = most >= 1.0 && discardAmount > 1.0;
            discardPlus.interactable = discardAll.interactable = discardAmount < most;
            discardConfirm.interactable = most >= 1.0;
        }

        void Open()
        {
            if (IsOpen || TripWindows.IsOpen || ProgressUI.IsOpen || MarketUI.IsOpen || VillageUI.IsOpen) return;
            panel.SetActive(true);
            IsOpen = true;
            Refresh();
        }

        void Close()
        {
            CloseDiscard();
            panel.SetActive(false);
            IsOpen = false;
        }

        void Update()
        {
            if (!IsOpen) return;
            Refresh(); // tolls and returning beavers change the amounts
            if (discard.activeSelf) RefreshDiscard();
        }

        // The green of the Trade button; red when full.
        static void PaintBar(Cell cell, float part, bool full)
        {
            cell.fill.enabled = part > 0f;
            cell.fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(BarHeight - 6f, (BarWidth - 6f) * part), BarHeight - 6f);
            if (full)
            {
                cell.fill.sprite = UiSkin.Rounded;
                cell.fill.type = Image.Type.Sliced;
                cell.fill.pixelsPerUnitMultiplier = 3f;
                cell.fill.color = FullRed;
            }
            else UiSkin.Dress(cell.fill, UiSkin.SliderFill, (BarHeight - 6f) * 0.5f);
        }

        void Refresh()
        {
            bool anyFull = false;
            foreach (Cell cell in cells)
            {
                // Without the tolls that the animals still carry.
                double have = Have(cell.type);
                bool known = have > 0.0 || MarketLogic.IsOpen(cell.type, sources);
                Sprite frame = UiSkin.Slot(known ? SlotSkin.Normal : SlotSkin.Off);
                if (cell.frame.sprite != frame) cell.frame.sprite = frame;
                cell.icon.color = known ? Color.white : new Color(0.3f, 0.3f, 0.3f, 0.35f);
                var ink = UiKit.Ink;
                ink.a = Readability.TileNameAlpha;
                cell.name.color = ink;
                double limit = wallet.Store.Capacity(cell.type);
                bool full = known && have >= limit - 1e-6;
                anyFull |= full;
                cell.amount.text = !known ? "" : double.IsInfinity(limit) ? NumberFormatter.Format(have) : NumberFormatter.Format(have) + "\n<size=70%>/ " + NumberFormatter.Format(limit) + "</size>";
                cell.amount.color = full ? FullRed : ink;
                cell.bar.gameObject.SetActive(known);
                cell.bin.gameObject.SetActive(known);
                cell.bin.interactable = DiscardLogic.Most(have) >= 1.0;
                if (known) PaintBar(cell, limit > 0.0 ? Mathf.Clamp01((float)(have / limit)) : 1f, full);
                // Locked: a smaller, higher icon makes room for the word.
                cell.icon.rectTransform.sizeDelta = known ? new Vector2(86f, 86f) : new Vector2(66f, 66f);
                cell.icon.rectTransform.anchoredPosition = known ? Vector2.zero : new Vector2(0f, 20f);
                cell.padlock.enabled = !known;
                cell.note.text = known ? "" : Texts.Get("market.lockedShort");
            }
            hint.text = anyFull ? Texts.Get("storage.hint") : "";
        }
    }
}
