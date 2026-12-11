using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>A small text at the top: "Beavers returned: +N wood". It shows for 3 seconds and blocks nothing.</summary>
    public class ReturnBanner : MonoBehaviour
    {
        const float ShowSeconds = 3f;

        TripManager trips;
        Text label;
        float hideAt;

        public void Init(TripManager tripManager, Transform world)
        {
            trips = tripManager;
            // Under the "Wood: N" text (it is at y = 2.7, 16 px high).
            label = WorldText.Create(world, "ReturnedText", new Vector2(0f, 2.25f), new Vector2(300f, 16f),
                new Vector2(0.5f, 1f), TextAnchor.UpperCenter, 12, "");
            label.color = new Color(1f, 0.93f, 0.55f);
            label.enabled = false;
            trips.WoodReturned += OnWoodReturned;
        }

        void OnWoodReturned(double wood, bool animate)
        {
            label.text = "Beavers returned: +" + NumberFormatter.Format(wood) + " wood";
            label.enabled = true;
            hideAt = Time.unscaledTime + ShowSeconds;
        }

        void Update()
        {
            if (label != null && label.enabled && Time.unscaledTime >= hideAt) label.enabled = false;
        }

        void OnDestroy()
        {
            if (trips != null) trips.WoodReturned -= OnWoodReturned;
        }
    }
}
