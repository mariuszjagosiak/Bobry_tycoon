using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// Shows "Wood: N   Acorns: N   Nuts: N   Apples: N ..." and keeps it up to date. Everything but wood stays
    /// hidden until the player has some. A line that would get too wide goes on in the next line.
    /// </summary>
    public class WoodCounterUI : MonoBehaviour
    {
        const string Gap = "   ";
        // In art pixels (the screen is 480 wide). Wider would run into the level panel at the top left.
        const float MaxLineWidth = 260f;

        /// <summary>How many lines the counter has now (the banner under it moves down).</summary>
        public static int Lines { get; private set; } = 1;

        [SerializeField] WoodWallet wallet;
        [SerializeField] Text label;

        public void Init(WoodWallet woodWallet, Text text)
        {
            wallet = woodWallet;
            label = text;
        }

        void Start()
        {
            if (wallet == null || label == null) return;
            wallet.ResourceChanged += OnResourceChanged;
            Refresh();
        }

        void OnDestroy()
        {
            if (wallet != null) wallet.ResourceChanged -= OnResourceChanged;
        }

        void OnResourceChanged(ResourceType type, double amount)
        {
            Refresh();
        }

        void Refresh()
        {
            ResourceWallet store = wallet.Store;
            string text = "";
            string line = "";
            int lines = 1;
            for (int i = 0; i < ResourceWallet.TypeCount; i++)
            {
                var type = (ResourceType)i;
                if (type != ResourceType.Wood && !(store.Get(type) > 0.0)) continue;

                string item = type + ": " + NumberFormatter.Format(store.Get(type));
                if (line.Length == 0) { line = item; continue; }

                label.text = line + Gap + item; // only to measure it
                if (label.preferredWidth <= MaxLineWidth)
                {
                    line += Gap + item;
                    continue;
                }
                text += line + "\n";
                line = item;
                lines++;
            }
            label.text = text + line;
            Lines = lines;
        }
    }
}
