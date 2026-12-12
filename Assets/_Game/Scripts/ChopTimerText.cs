using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The list of running trips above the tree: up to 3 lines like "3 beavers 4:12".
    /// (The class keeps its old name, because the baked Main scene uses it. The old chop countdown is gone.)
    /// The first line is the text that is already in the scene, so you can still move it in the Scene view.
    /// </summary>
    public class ChopTimerText : MonoBehaviour
    {
        const int MaxLines = 3;
        // Distance between the lines in world units (14 art pixels at 48 pixels per unit).
        public const float LineSpacing = 14f / 48f;

        [SerializeField] TreeChopper chopper; // kept so the baked scene keeps its reference
        [SerializeField] Text label;

        public static ChopTimerText Instance { get; private set; }

        readonly List<Text> lines = new List<Text>();
        readonly Trip[] shown = new Trip[MaxLines];
        readonly List<Trip> sorted = new List<Trip>();
        TripManager trips;

        public void Init(TreeChopper treeChopper, Text text)
        {
            chopper = treeChopper;
            label = text;
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (label == null) return;

            // In the editor the first text is visible (so you can move it); in the game it starts hidden.
            label.enabled = false;
            lines.Add(label);
            Transform parent = label.transform.parent;
            for (int i = 1; i < MaxLines; i++)
            {
                // Same style as the first line, one line lower each.
                Vector3 p = label.transform.localPosition;
                Text extra = WorldText.Create(parent, "TripLine" + (i + 1), new Vector2(p.x, p.y - i * LineSpacing),
                    label.rectTransform.sizeDelta, label.rectTransform.pivot, label.alignment, label.fontSize, "");
                extra.enabled = false;
                WorldText.Strengthen(extra);
                lines.Add(extra);
            }
        }

        void Update()
        {
            if (label == null || lines.Count == 0) return;
            if (trips == null)
            {
                trips = FindAnyObjectByType<TripManager>();
                if (trips == null) return;
            }

            // The trips that end first are on top. Only the first 3 are shown.
            sorted.Clear();
            foreach (Trip trip in trips.Trips) sorted.Add(trip);
            sorted.Sort((a, b) => a.endUtc.CompareTo(b.endUtc));

            for (int i = 0; i < lines.Count; i++)
            {
                bool show = i < sorted.Count;
                shown[i] = show ? sorted[i] : null;
                if (lines[i].enabled != show) lines[i].enabled = show;
                if (!show) continue;

                // The lines keep their size on the screen, so their distance does too.
                Vector3 first = lines[0].transform.position;
                if (i > 0) lines[i].transform.position = new Vector3(first.x, first.y - i * LineSpacing * KeepScreenSize.Factor, first.z);

                Trip t = sorted[i];
                int n = t.beaverIds.Count;
                lines[i].text = n + (n == 1 ? " beaver " : " beavers ") + TimeFormatter.Format(trips.RemainingSeconds(t));
            }
        }

        /// <summary>The trip whose line is at this world point (a bit of extra room makes tapping easier).</summary>
        public bool TryGetTripAt(Vector2 worldPoint, out Trip trip)
        {
            trip = null;
            for (int i = 0; i < lines.Count; i++)
            {
                if (shown[i] == null || !lines[i].enabled) continue;

                RectTransform rect = lines[i].rectTransform;
                float scale = rect.lossyScale.x;
                // The text can be wider than its rectangle (it overflows), so use the real text width.
                float width = Mathf.Max(60f, lines[i].preferredWidth + 16f) * scale;
                float height = (Mathf.Max(rect.sizeDelta.y, lines[i].fontSize) + 6f) * scale;

                // The pivot is bottom center.
                Vector3 pos = rect.position;
                if (Mathf.Abs(worldPoint.x - pos.x) <= width * 0.5f && worldPoint.y >= pos.y - 3f * scale && worldPoint.y <= pos.y + height)
                {
                    trip = shown[i];
                    return true;
                }
            }
            return false;
        }
    }
}
