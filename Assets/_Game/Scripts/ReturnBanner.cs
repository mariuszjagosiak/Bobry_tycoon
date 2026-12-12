using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// A small message text at the top, under the resource counter. Each message shows for 3 seconds,
    /// several messages come one after another. It blocks nothing.
    /// ("Beavers returned: +N wood", "Bridge 1 reached level 2!", "Bridge toll: +N acorns, +M nuts".)
    /// </summary>
    public class ReturnBanner : MonoBehaviour
    {
        const float ShowSeconds = 3f;

        TripManager trips;
        Text label;
        readonly Queue<string> queue = new Queue<string>();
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

        /// <summary>Shows a message (after the ones that are already waiting).</summary>
        public void Show(string text)
        {
            queue.Enqueue(text);
        }

        void OnWoodReturned(double wood, bool animate)
        {
            Show("Beavers returned: +" + NumberFormatter.Format(wood) + " wood");
        }

        void Update()
        {
            if (label == null) return;
            // Stays under the resource counter, also when that has more lines.
            label.transform.localPosition = new Vector3(0f, 2.25f - (WoodCounterUI.Lines - 1) * (18f / 48f), 0f);
            if (label.enabled && Time.unscaledTime >= hideAt) label.enabled = false;
            if (!label.enabled && queue.Count > 0)
            {
                label.text = queue.Dequeue();
                label.enabled = true;
                hideAt = Time.unscaledTime + (queue.Count > 0 ? ShowSeconds * 0.7f : ShowSeconds);
            }
        }

        void OnDestroy()
        {
            if (trips != null) trips.WoodReturned -= OnWoodReturned;
        }
    }
}
