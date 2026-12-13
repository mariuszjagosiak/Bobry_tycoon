using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The storage (uGUI, built from code): the "Storage" button next to "Market" and the window with every
    /// resource: its icon, name and amount; a locked one is dimmed. In the style of the market window.
    /// There is no limit of the storage yet (CostText.Amount takes one).
    /// </summary>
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
        }

        const int Columns = 3; // three in each inner panel of the window picture
        const float CellWidth = 172f;
        const float PanelSide = 292f;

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

            Transform back = UiKit.MakePicture("StoragePanel", dim, UiSkin.MarketWindow, new Vector2(1410f, 940f), Vector2.zero, 0f, true).transform;
            UiKit.MakeText("StorageTitle", back, Texts.Get("storage.title"), 46, Color.white, new Vector2(500f, 80f), center, new Vector2(0f, 383f), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < ResourceWallet.TypeCount; i++) cells.Add(BuildCell(back, (ResourceType)i, i));
            Button close = UiKit.MakeButton("CloseButton", back, Texts.Get("common.close"), ButtonSkin.Brown, new Vector2(300f, 84f), center, new Vector2(0f, -309f), 42, out _);
            close.onClick.AddListener(Close);
            panel.SetActive(false);
        }

        // The name over the icon, the amount under it. The amount has the whole width of the cell for "/ limit".
        Cell BuildCell(Transform parent, ResourceType type, int i)
        {
            var center = new Vector2(0.5f, 0.5f);
            float middle = i < Columns ? -PanelSide : PanelSide;
            float x = middle + (i % Columns - (Columns - 1) * 0.5f) * CellWidth;
            RectTransform root = UiKit.MakeImage(type.ToString(), parent, Color.clear, new Vector2(CellWidth, 250f), center, new Vector2(x, 0f), false);

            var cell = new Cell { type = type };
            cell.name = UiKit.MakeText("Name", root, type.ToString(), 28, UiKit.Ink, new Vector2(CellWidth - 4f, 34f), center, new Vector2(0f, 96f), TextAnchor.MiddleCenter, true);
            UiKit.Shrink(cell.name, 14f);
            cell.frame = UiKit.MakePicture("Slot", root, UiSkin.Slot(SlotSkin.Normal), new Vector2(150f, 150f), new Vector2(0f, 3f), 36f);
            cell.icon = UiKit.MakePicture("Icon", cell.frame.transform, ResourceIcons.Get(type), new Vector2(100f, 100f), Vector2.zero);
            cell.icon.preserveAspect = true;
            cell.amount = UiKit.MakeText("Amount", root, "", 36, UiKit.Ink, new Vector2(CellWidth - 4f, 40f), center, new Vector2(0f, -98f), TextAnchor.MiddleCenter, true);
            UiKit.Shrink(cell.amount, 18f);
            cell.padlock = UiKit.MakePicture("Padlock", cell.frame.transform, UiSkin.Padlock, new Vector2(38f, 45f), new Vector2(0f, 20f));
            cell.note = UiKit.MakeText("Note", cell.frame.transform, "", Readability.LockedFontSize, Color.white,
                                       new Vector2(132f, 34f), center, new Vector2(0f, -36f), TextAnchor.MiddleCenter, true);
            cell.note.textWrappingMode = TextWrappingModes.NoWrap;
            UiSkin.UseThickOutline(cell.note);
            return cell;
        }

        void Open()
        {
            if (IsOpen || TripWindows.IsOpen || ProgressUI.IsOpen || MarketUI.IsOpen) return;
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

        void Refresh()
        {
            foreach (Cell cell in cells)
            {
                // Without the tolls that the animals still carry.
                double have = TollDisplay.Shown(cell.type, wallet.Store.Get(cell.type));
                bool known = have > 0.0 || MarketLogic.IsOpen(cell.type, sources);
                Sprite frame = UiSkin.Slot(known ? SlotSkin.Normal : SlotSkin.Off);
                if (cell.frame.sprite != frame) cell.frame.sprite = frame;
                cell.icon.color = known ? Color.white : new Color(0.3f, 0.3f, 0.3f, 0.35f);
                var ink = UiKit.Ink;
                ink.a = known ? 1f : 0.6f;
                cell.name.color = ink;
                cell.amount.text = known ? CostText.Amount(have, 0.0) : "";
                // Locked: a smaller, higher icon makes room for the word.
                cell.icon.rectTransform.sizeDelta = known ? new Vector2(100f, 100f) : new Vector2(76f, 76f);
                cell.icon.rectTransform.anchoredPosition = known ? Vector2.zero : new Vector2(0f, 20f);
                cell.padlock.enabled = !known;
                cell.note.text = known ? "" : Texts.Get("market.lockedShort");
            }
        }
    }
}
