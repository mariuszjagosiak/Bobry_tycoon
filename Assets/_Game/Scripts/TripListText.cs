using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The list of running trips above the tree: up to 3 lines like "3 beavers 4:12".
    /// The first line is the text that is already in the scene, so you can still move it in the Scene view.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class TripListText : MonoBehaviour
    {
        const int MaxLines = 3;
        // Distance between the lines in world units (14 art pixels at 48 pixels per unit).
        public const float LineSpacing = 14f / 48f;

        [SerializeField, FormerlySerializedAs("chopper")] ForestTapArea forestArea; // kept so the baked scene keeps its reference
        [SerializeField] Text label;

        public static TripListText Instance { get; private set; }

        readonly List<TMP_Text> lines = new List<TMP_Text>();
        readonly Trip[] shown = new Trip[MaxLines];
        readonly List<Trip> sorted = new List<Trip>();
        TripManager trips;

        const float Padding = 5f;        // around the list, in text units (48 per world unit)
        const float TreeSpace = 0.1f;    // between the tree and a list beside it (world units)
        static readonly Color Paper = new Color(1f, 0.96f, 0.84f, 0.82f);

        SpriteRenderer background;
        readonly List<Bounds> obstacles = new List<Bounds>();
        readonly List<ScreenBox> avoid = new List<ScreenBox>();
        SpriteRenderer treePicture;

        public void Init(ForestTapArea tapArea, Text text)
        {
            forestArea = tapArea;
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

            // The text of the scene only says where the list is (so you can move it); it is not shown in the game.
            label.enabled = false;
            var outline = label.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;
            Transform parent = label.transform.parent;
            for (int i = 0; i < MaxLines; i++)
            {
                Vector3 p = label.transform.localPosition;
                TMP_Text line = WorldText.Create(parent, "TripLine" + (i + 1), new Vector2(p.x, p.y - i * LineSpacing),
                    label.rectTransform.sizeDelta, label.rectTransform.pivot, label.alignment, label.fontSize, "");
                // Dark letters on the light paper behind the list.
                line.color = UiKit.Ink;
                UiSkin.Outline(line, true);
                line.enabled = false;
                lines.Add(line);
            }

            var back = new GameObject("TripListBackground");
            back.transform.SetParent(parent, false);
            background = back.AddComponent<SpriteRenderer>();
            background.sprite = UiSkin.Rounded;
            background.drawMode = SpriteDrawMode.Sliced;
            background.color = Paper;
            background.sortingOrder = DepthOrder.Texts - 1; // over everything in the world, under the letters
            background.enabled = false;
            WorldText.MarkBubble(background, lines); // the paper and the lines hide together
        }

        // After the camera has moved: the list is placed on the screen.
        void LateUpdate()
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

            int count = 0;
            float widest = 0f;
            for (int i = 0; i < lines.Count; i++)
            {
                bool show = i < sorted.Count;
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                show &= !DevView.UiHidden;
#endif
                shown[i] = show ? sorted[i] : null;
                if (lines[i].enabled != show) lines[i].enabled = show;
                if (!show) continue;

                Trip t = sorted[i];
                int n = t.beaverIds.Count;
                lines[i].text = trips.WaitsForRoom(t)
                    ? Texts.Get(n == 1 ? "trip.lineFull" : "trip.linesFull", n, ResourceNames.Word(t.resource, 2.0))
                    : trips.IsWaiting(t)
                    ? Texts.Get(n == 1 ? "trip.lineWaiting" : "trip.linesWaiting", n)
                    : Texts.Get(n == 1 ? "trip.line" : "trip.lines", n, TimeFormatter.Format(trips.RemainingSeconds(t)));
                widest = Mathf.Max(widest, lines[i].preferredWidth);
                count++;
            }
            if (background != null) background.enabled = count > 0;
            if (count > 0) Place(count, widest);
        }

        // Over the tree; beside it when there is no room there, and always completely on the screen.
        void Place(int count, float widest)
        {
            Camera view = Camera.main;
            if (view == null) return;
            WorldConfig config = SmoothWorld.Instance != null ? SmoothWorld.Instance.Config : null;

            float unit = KeepScreenSize.Factor / 48f; // world units of one text unit
            float pixels = view.pixelHeight / (2f * view.orthographicSize); // screen pixels of one world unit
            float step = LineSpacing * KeepScreenSize.Factor;
            float width = (widest + 2f * Padding) * unit;
            float height = (count - 1) * step + (14f + 2f * Padding) * unit;

            // The top of the crown: the scene text stands two lines over it.
            Vector3 anchor = label.transform.position;
            var above = Box(view, new Vector2(anchor.x - width * 0.5f, anchor.y - 2f * LineSpacing - Padding * unit), width, height, pixels);

            if (treePicture == null && forestArea != null) treePicture = forestArea.GetComponentInChildren<SpriteRenderer>();
            Bounds tree = treePicture != null ? treePicture.bounds : new Bounds(anchor + new Vector3(0f, -1.3f, 0f), new Vector3(2.6f, 2.6f, 0f));
            var side = Box(view, new Vector2(tree.max.x + TreeSpace, tree.center.y - height * 0.5f), width, height, pixels);

            float scale = Readability.UiScale(view.pixelWidth, view.pixelHeight);
            float left = (config != null ? config.tripListMarginLeft : 20f) * scale;
            float right = (config != null ? config.tripListMarginRight : 20f) * scale;
            float top = (config != null ? config.tripListMarginTop : 140f) * scale;
            float bottom = (config != null ? config.tripListMarginBottom : 175f) * scale;
            Rect screen = Screen.safeArea; // without the notch of a phone
            var safe = new ScreenBox(screen.x + left, screen.y + bottom, screen.width - left - right, screen.height - top - bottom);
            ScreenBox panel = ProgressUI.CornerBox(scale, true); // the level panel and the buttons under it

            // The doors and the names of the buildings stay free.
            obstacles.Clear();
            VillageVisuals.AddObstacles(obstacles);
            avoid.Clear();
            foreach (Bounds o in obstacles) avoid.Add(Box(view, new Vector2(o.min.x, o.min.y), o.size.x, o.size.y, pixels));
            ScreenBox box = ListPlacement.Place(above, side, safe, panel, avoid);

            // Back to the world.
            Vector3 corner = view.ScreenToWorldPoint(new Vector3(box.X, box.Y, -view.transform.position.z));
            float middle = corner.x + width * 0.5f;
            for (int i = 0; i < count; i++)
                lines[i].transform.position = new Vector3(middle, corner.y + Padding * unit + (count - 1 - i) * step, anchor.z);
            if (background == null) return;
            background.transform.position = new Vector3(middle, corner.y + height * 0.5f, anchor.z);
            // The corners keep their size on the screen too.
            float k = KeepScreenSize.Factor;
            background.transform.localScale = new Vector3(k, k, 1f);
            background.size = new Vector2(width / k, height / k);
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Development only: how many doors, names and signs the list of trips covers now (it must be 0).</summary>
        public int DevOverlaps
        {
            get
            {
                if (background == null || !background.enabled) return 0;
                var boxes = new List<Bounds>();
                VillageVisuals.AddObstacles(boxes);
                Bounds list = background.bounds;
                int count = 0;
                foreach (Bounds o in boxes)
                    if (list.min.x < o.max.x && o.min.x < list.max.x && list.min.y < o.max.y && o.min.y < list.max.y) count++;
                return count;
            }
        }
#endif

        static ScreenBox Box(Camera view, Vector2 corner, float width, float height, float pixels)
        {
            Vector3 at = view.WorldToScreenPoint(new Vector3(corner.x, corner.y, 0f));
            return new ScreenBox(at.x, at.y, width * pixels, height * pixels);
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
