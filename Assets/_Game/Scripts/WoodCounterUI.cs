using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>Shows "Wood: N" and keeps it up to date.</summary>
    public class WoodCounterUI : MonoBehaviour
    {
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
            wallet.Changed += Refresh;
            Refresh(wallet.Wood);
        }

        void OnDestroy()
        {
            if (wallet != null) wallet.Changed -= Refresh;
        }

        void Refresh(double wood)
        {
            label.text = "Wood: " + NumberFormatter.Format(wood);
        }
    }
}
