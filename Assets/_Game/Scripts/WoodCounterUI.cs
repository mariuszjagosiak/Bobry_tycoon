using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// Shows "Wood: N   Acorns: N   Nuts: N" in one row and keeps it up to date.
    /// Acorns and nuts stay hidden until the player has some.
    /// </summary>
    public class WoodCounterUI : MonoBehaviour
    {
        const string Gap = "   ";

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
            string text = "Wood: " + NumberFormatter.Format(store.Get(ResourceType.Wood));
            if (store.Get(ResourceType.Acorns) > 0.0) text += Gap + "Acorns: " + NumberFormatter.Format(store.Get(ResourceType.Acorns));
            if (store.Get(ResourceType.Nuts) > 0.0) text += Gap + "Nuts: " + NumberFormatter.Format(store.Get(ResourceType.Nuts));
            label.text = text;
        }
    }
}
