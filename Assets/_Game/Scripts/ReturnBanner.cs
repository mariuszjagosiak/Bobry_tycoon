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
            trips.WoodReturned += OnWoodReturned;
        }

        public void Show(string text)
        {
            if (hud != null) hud.Show(text);
        }

        void OnWoodReturned(double wood, bool animate)
        {
            Show("Beavers returned: +" + NumberFormatter.Format(wood) + " wood");
        }

        void OnDestroy()
        {
            if (trips != null) trips.WoodReturned -= OnWoodReturned;
        }
    }
}
