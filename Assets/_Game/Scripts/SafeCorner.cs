using UnityEngine;

namespace BeaverTown
{
    /// <summary>Keeps something of the top left corner of the screen (the level panel, the buttons under it) inside the safe area: right of the notch of a phone, also after the phone is turned.</summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeCorner : MonoBehaviour
    {
        RectTransform rect;
        Canvas canvas;
        Vector2 home, shown;
        bool ready;

        /// <summary>How far the safe area starts from the left edge and from the top edge of the screen (screen pixels).</summary>
        public static Vector2 Inset
        {
            get
            {
                Rect area = Screen.safeArea;
                return new Vector2(Mathf.Max(0f, area.xMin), Mathf.Max(0f, Screen.height - area.yMax));
            }
        }

        void Start()
        {
            rect = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
            home = rect.anchoredPosition;
            ready = canvas != null;
            Place();
        }

        void LateUpdate() => Place();

        void Place()
        {
            if (!ready) return;
            Vector2 inset = Inset / Mathf.Max(0.01f, canvas.scaleFactor);
            if (inset == shown) return;
            shown = inset;
            rect.anchoredPosition = home + new Vector2(inset.x, -inset.y);
        }
    }
}
