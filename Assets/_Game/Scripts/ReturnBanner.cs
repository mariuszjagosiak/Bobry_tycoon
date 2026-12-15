using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// The messages of the game ("Beavers returned: +N wood", "Bridge 1 reached level 2!", ...). They are shown
    /// in the message row of the screen (HudUI), one after another.
    /// </summary>
    public class ReturnBanner : MonoBehaviour
    {
        TripManager trips;
        HudUI hud;

        public void Init(TripManager tripManager, HudUI screen)
        {
            trips = tripManager;
            hud = screen;
            trips.GoodsReturned += OnGoodsReturned;
            trips.StorageWaiting += OnStorageWaiting;
        }

        public void Show(string text)
        {
            if (hud != null) hud.Show(text);
        }

        void OnGoodsReturned(ResourceType type, double amount, bool animate)
        {
            Show(Texts.Get("trip.returned", NumberFormatter.Format(amount), ResourceNames.Word(type, amount).ToLowerInvariant()));
        }

        void OnStorageWaiting() => Show(Texts.Get("trip.waiting"));

        void OnDestroy()
        {
            if (trips == null) return;
            trips.GoodsReturned -= OnGoodsReturned;
            trips.StorageWaiting -= OnStorageWaiting;
        }
    }
}
