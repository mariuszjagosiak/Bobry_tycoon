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
        }

        const int Columns = 4; // four in the left inner panel of the window picture, the rest in the right one
        const float CellWidth = 134f;
        const float PanelSide = 292f;
        const float BarWidth = 112f, BarHeight = 18f;
        static readonly Color BarBack = new Color(0.35f, 0.22f, 0.12f, 0.85f);
        static readonly Color FullRed = new Color(0.82f, 0.17f, 0.12f);
        TMP_Text hint;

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

        public void Init(WoodWallet woodWallet, ResourceSources resourceSources)
        {
            wallet = woodWallet;
            sources = resourceSources;
            UiKit.EnsureEventSystem();

            // Like the market button: under the order panel, the window above it.
            Transform buttonCanvas = UiKit.MakeCanvas("StorageButtonCanvas", transform, 890);
            var bottomLeft = new Vector2(0f, 0f);
            Button button = UiKit.MakeButton("StorageButton", buttonCanvas, Texts.Get("storage.button"), ButtonSkin.Green,
                new Vector2(280f, 110f), bottomLeft, new Vector2(680f, 45f), 46, out _);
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
            UiKit.MakeText("StorageTitle", back, Texts.Get("storage.title"), 46, Color.white, new Vector2(500f, 80f), center, new Vector2(0f, 407f), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < ResourceWallet.TypeCount; i++) cells.Add(BuildCell(back, (ResourceType)i, i));
            hint = UiKit.MakeText("Hint", back, "", 32, FullRed, new Vector2(1000f, WindowGaps.StorageHintHeight), center, new Vector2(0f, WindowGaps.StorageHintY), TextAnchor.MiddleCenter, true);
            UiKit.Shrink(hint, 20f);
            Button close = UiKit.MakeButton("CloseButton", back, Texts.Get("common.close"), ButtonSkin.Brown, new Vector2(300f, WindowGaps.Storage.ButtonHeight), center, new Vector2(0f, WindowGaps.Storage.ButtonY), 38, out _);
            close.onClick.AddListener(Close);
            panel.SetActive(false);
        }

        // The name over the icon, the amount under it. The amount has the whole width of the cell for "/ limit".
        Cell BuildCell(Transform parent, ResourceType type, int i)
        {
            var center = new Vector2(0.5f, 0.5f);
            float middle = i < Columns ? -PanelSide : PanelSide;
            int inRow = i < Columns ? Columns : ResourceWallet.TypeCount - Columns;
            float x = middle + (i % Columns - (inRow - 1) * 0.5f) * CellWidth;
            RectTransform root = UiKit.MakeImage(type.ToString(), parent, Color.clear, new Vector2(CellWidth, 250f), center, new Vector2(x, 30f), false);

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
            cell.padlock = UiKit.MakePicture("Padlock", cell.frame.transform, UiSkin.Padlock, new Vector2(38f, 45f), new Vector2(0f, 20f));
            cell.note = UiKit.MakeText("Note", cell.frame.transform, "", Readability.LockedFontSize, Color.white,
                                       new Vector2(114f, 34f), center, new Vector2(0f, -36f), TextAnchor.MiddleCenter, true);
            cell.note.textWrappingMode = TextWrappingModes.NoWrap;
            UiSkin.UseThickOutline(cell.note);
            return cell;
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
            panel.SetActive(false);
            IsOpen = false;
        }

        void Update()
        {
            if (IsOpen) Refresh(); // tolls and returning beavers change the amounts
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
                double have = TollDisplay.Shown(cell.type, wallet.Store.Get(cell.type));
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
