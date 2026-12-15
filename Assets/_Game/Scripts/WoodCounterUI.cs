using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The resource counter: an icon and a number for wood and for everything else the player has.
    /// A line that would get too wide goes on in the next line.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class WoodCounterUI : MonoBehaviour
    {
        const float IconSize = 52f;
        const float IconGap = 8f;
        const float ItemGap = 34f;
        // In pixels of the 1920 wide screen canvas. Wider would run into the level panel at the top left.
        const float MaxLineWidth = 900f;
        public const float LineHeight = 58f;

        /// <summary>How many lines the counter has now (the messages under it move down).</summary>
        public static int Lines { get; private set; } = 1;

        [SerializeField] WoodWallet wallet;
        RectTransform area;

        class Item
        {
            public RectTransform Root;
            public RectTransform Icon;
            public TMP_Text Number;
        }

        readonly List<Item> items = new List<Item>();

        /// <summary>For the baked scene: its old world text stays unused.</summary>
        public void Init(WoodWallet woodWallet, Text oldText)
        {
            wallet = woodWallet;
        }

        /// <summary>The counter on the screen; area = the top middle point it hangs from.</summary>
        public void Init(WoodWallet woodWallet, RectTransform screenArea)
        {
            wallet = woodWallet;
            area = screenArea;
        }

        void Start()
        {
            if (wallet == null || area == null) return;
            var top = new Vector2(0.5f, 1f);
            for (int i = 0; i < ResourceWallet.TypeCount; i++)
            {
                var type = (ResourceType)i;
                var item = new Item { Root = UiKit.MakeImage(type.ToString(), area, Color.clear, new Vector2(100f, LineHeight), top, Vector2.zero, false) };
                item.Icon = UiKit.MakeImage("Icon", item.Root, Color.white, new Vector2(IconSize, IconSize), new Vector2(0f, 0.5f), Vector2.zero, false);
                var image = item.Icon.GetComponent<Image>();
                image.sprite = ResourceIcons.Get(type);
                image.preserveAspect = true;
                image.enabled = image.sprite != null;
                item.Number = UiKit.MakeText("Number", item.Root, "", 42, Color.white, new Vector2(260f, LineHeight),
                                             new Vector2(0f, 0.5f), new Vector2(IconSize + IconGap, 0f), TextAnchor.MiddleLeft, true);
                item.Number.textWrappingMode = TextWrappingModes.NoWrap;
                items.Add(item);
            }
            wallet.ResourceChanged += OnResourceChanged;
            TollDisplay.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (area == null) return;
            if (wallet != null) wallet.ResourceChanged -= OnResourceChanged;
            TollDisplay.Changed -= Refresh;
        }

        void OnResourceChanged(ResourceType type, double amount)
        {
            Refresh();
        }

        void Refresh()
        {
            ResourceWallet store = wallet.Store;
            var shown = new List<Item>();
            var widths = new List<float>();
            for (int i = 0; i < items.Count; i++)
            {
                var type = (ResourceType)i;
                double amount = TollDisplay.Shown(type, store.Get(type)); // without tolls still on their way
                bool show = type == ResourceType.Wood || amount > 0.0;
                items[i].Root.gameObject.SetActive(show);
                if (!show) continue;

                string number = NumberFormatter.Format(amount);
                items[i].Number.text = number;
                shown.Add(items[i]);
                widths.Add(IconSize + IconGap + items[i].Number.GetPreferredValues(number).x);
            }

            RowPlace[] places = HudRows.Layout(widths, MaxLineWidth, ItemGap);
            Lines = 1;
            for (int i = 0; i < shown.Count; i++)
            {
                shown[i].Root.sizeDelta = new Vector2(widths[i], LineHeight);
                shown[i].Root.anchoredPosition = new Vector2(places[i].X, -places[i].Row * LineHeight);
                Lines = Mathf.Max(Lines, places[i].Row + 1);
            }
        }
    }
}
