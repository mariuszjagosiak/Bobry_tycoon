using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// Creates text that lives in the game world (a world space canvas), so it is drawn together with
    /// the world (48 canvas units = 1 world unit). All game texts share this one style.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class WorldText
    {
        // 48 pixels per unit: one canvas unit is one art pixel.
        const float UnitsPerPixel = 1f / 48f;

        /// <summary>Draws the letters with more pixels, so they are sharp without the Pixel Perfect Camera.</summary>
        public static void Sharpen(Canvas canvas)
        {
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 6f;
        }

        /// <summary>A legacy uGUI text, only for baking the scene (SceneBuilder): the game shows TextMeshPro texts.</summary>
        public static Text CreateLegacy(Transform parent, string name, Vector2 localPosition, Vector2 sizeInPixels,
                                        Vector2 pivot, TextAnchor alignment, int fontSize, string startText)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(localPosition.x, localPosition.y, 0f);
            go.transform.localScale = new Vector3(UnitsPerPixel, UnitsPerPixel, 1f);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = sizeInPixels;
            rect.pivot = pivot;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = startText;
            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0.05f, 0.05f, 0.05f, 1f);
            outline.effectDistance = new Vector2(1f, -1f);
            return text;
        }

        class Entry { public Canvas canvas; public TMP_Text text; public float share; public Transform sign; public Renderer bubble; public bool covered, farHide; }
        static readonly System.Collections.Generic.List<SpriteRenderer> pieces = new System.Collections.Generic.List<SpriteRenderer>();
        static readonly System.Collections.Generic.List<Entry> All = new System.Collections.Generic.List<Entry>();
        static readonly Vector3[] corners = new Vector3[8];

        /// <summary>
        /// The texts of the map that lie under a window (screen boxes) are hidden: the window pictures have see-through edges, and a
        /// text under them would show through. The other texts stay. No windows: every text is shown.
        /// </summary>
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Development only: how many texts of the map are hidden now.</summary>
        public static int DevHidden
        {
            get
            {
                int count = 0;
                foreach (Entry e in All) if (e.canvas != null && !e.canvas.enabled) count++;
                return count;
            }
        }
#endif

        /// <summary>The text is the writing of a sign (sign = the object with its board): the board and the writing hide together, by the board.</summary>
        public static void MarkSign(TMP_Text text, Transform sign)
        {
            foreach (Entry e in All) if (e.text == text) { e.share = TextCover.SignShare; e.sign = sign; }
        }

        // The board of a sign (its picture without the post), as a screen box, or null when the sign is not shown.
        static ScreenBox? BoardBox(Entry e, Camera view)
        {
            if (e.sign == null || !e.sign.gameObject.activeInHierarchy) return null;
            e.sign.GetComponentsInChildren(true, pieces);
            foreach (SpriteRenderer piece in pieces)
            {
                if (piece.name != "SignPicture" || piece.sprite == null) continue;
                Bounds b = piece.bounds;
                Vector3 a = view.WorldToScreenPoint(b.min), c = view.WorldToScreenPoint(b.max);
                var picture = new ScreenBox(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Abs(c.x - a.x), Mathf.Abs(c.y - a.y));
                return SignLock.Board(picture);
            }
            return null;
        }

        // What a window covers of an entry: the board of a sign, the letters of a name.
        static ScreenBox? CoverBox(Entry e, Camera view) => e.sign != null ? BoardBox(e, view) : e.bubble != null ? BubbleBox(e, view) : LettersBox(e, view);

        /// <summary>The lines of a bubble (the list of trips) belong to its background: it hides and comes back with them, by the same rule as a sign.</summary>
        public static void MarkBubble(Renderer background, System.Collections.Generic.IList<TMP_Text> lines)
        {
            foreach (Entry e in All)
                if (lines.Contains(e.text)) { e.share = TextCover.SignShare; e.bubble = background; }
        }

        static ScreenBox? BubbleBox(Entry e, Camera view)
        {
            if (e.bubble == null || !e.bubble.enabled || !e.bubble.gameObject.activeInHierarchy) return null;
            Bounds b = e.bubble.bounds;
            Vector3 a = view.WorldToScreenPoint(b.min), c = view.WorldToScreenPoint(b.max);
            return new ScreenBox(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Abs(c.x - a.x), Mathf.Abs(c.y - a.y));
        }

        /// <summary>The camera is farther out than WorldConfig.minZoom: the names of the map are hidden (set by the camera).</summary>
        public static bool Far { get; private set; }

        public static void SetFar(bool far)
        {
            if (Far == far) return;
            Far = far;
            All.RemoveAll(e => e.canvas == null);
            foreach (Entry e in All) Apply(e, e.covered);
        }

        // The writing and the board of a sign hide and come back together; they never stand apart.
        static void Apply(Entry e, bool hide)
        {
            e.covered = hide;
            // Far out, the names and the fog (the writing that shrinks with the map and is no sign) are hidden: they would be too small to read. Signs and the lists keep to their own rule.
            bool off = hide || (Far && e.farHide && e.sign == null && e.bubble == null);
            if (e.canvas.enabled == off) e.canvas.enabled = !off;
            if (e.bubble != null && e.bubble.forceRenderingOff != hide) e.bubble.forceRenderingOff = hide;
            if (e.sign == null) return;
            e.sign.GetComponentsInChildren(true, pieces);
            foreach (SpriteRenderer piece in pieces) if (piece.forceRenderingOff != hide) piece.forceRenderingOff = hide;
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Development only: signs shown with no writing, or writing with no board (it must be 0).</summary>
        public static int DevEmptySigns()
        {
            int count = 0;
            foreach (Entry e in All)
            {
                if (e.canvas == null || e.sign == null || !e.sign.gameObject.activeInHierarchy) continue;
                SpriteRenderer picture = null;
                e.sign.GetComponentsInChildren(true, pieces);
                foreach (SpriteRenderer piece in pieces) if (piece.name == "SignPicture") picture = piece;
                bool board = picture != null && picture.enabled && !picture.forceRenderingOff;
                bool writing = e.canvas.enabled && e.text != null && !string.IsNullOrEmpty(e.text.text);
                if (board != writing) count++;
            }
            return count;
        }
#endif

        // The screen box of the letters of a text of the map, or null when it is not shown.
        static ScreenBox? LettersBox(Entry e, Camera view)
        {
            if (e.text == null || !e.text.gameObject.activeInHierarchy || string.IsNullOrEmpty(e.text.text)) return null;
            Bounds b = e.text.bounds; // of the letters, in the space of the text
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 local = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i < 2 ? b.min.y : b.max.y, 0f);
                Vector3 screen = view.WorldToScreenPoint(e.text.transform.TransformPoint(local));
                x0 = Mathf.Min(x0, screen.x); x1 = Mathf.Max(x1, screen.x);
                y0 = Mathf.Min(y0, screen.y); y1 = Mathf.Max(y1, screen.y);
            }
            return new ScreenBox(x0, y0, x1 - x0, y1 - y0);
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        // Does the text really draw now: its object is active, its canvas and its component are on, its letters are not clear, and the board
        // or the bubble it belongs to is not switched off.
        static bool Draws(Entry e)
        {
            if (e.canvas == null || e.text == null) return false;
            bool partOk = true;
            if (e.sign != null)
            {
                partOk = false;
                e.sign.GetComponentsInChildren(true, pieces);
                foreach (SpriteRenderer piece in pieces) if (piece.name == "SignPicture") partOk = piece.enabled && !piece.forceRenderingOff;
            }
            if (e.bubble != null) partOk = e.bubble.enabled && !e.bubble.forceRenderingOff;
            return TextCover.Draws(e.text.gameObject.activeInHierarchy, e.canvas.enabled && e.text.enabled, e.text.color.a, !partOk) && !string.IsNullOrEmpty(e.text.text);
        }

        static string State(Entry e) => (e.text != null ? e.text.name : "?") + " [active=" + (e.text != null && e.text.gameObject.activeInHierarchy) + " canvas=" + (e.canvas != null && e.canvas.enabled)
            + " component=" + (e.text != null && e.text.enabled) + " alpha=" + (e.text != null ? e.text.color.a.ToString("0.##") : "-") + " drawn=" + Draws(e) + "]";

        /// <summary>Development only: the texts that draw now and lie under these windows, one line each (name and state).</summary>
        public static System.Collections.Generic.List<string> DevShownUnderList(System.Collections.Generic.IList<ScreenBox> windows, System.Collections.Generic.IList<ScreenBox> frames, Camera view, bool all = false)
        {
            var list = new System.Collections.Generic.List<string>();
            if (view == null) return list;
            foreach (Entry e in All)
            {
                if (e.canvas == null) continue;
                ScreenBox? box = CoverBox(e, view);
                if (!box.HasValue || !TextCover.Hidden(box.Value, e.share > 0f ? frames : windows, e.share)) continue;
                if (all || Draws(e)) list.Add(State(e));
            }
            return list;
        }

        /// <summary>Development only: how many texts that draw now should be hidden by these windows.</summary>
        public static int DevShownUnder(System.Collections.Generic.IList<ScreenBox> windows, System.Collections.Generic.IList<ScreenBox> frames, Camera view) =>
            DevShownUnderList(windows, frames, view).Count;

        /// <summary>Development only: bubbles (the list of trips) with a background and no writing, or writing and no background (it must be 0).</summary>
        public static int DevEmptyBubbles()
        {
            var seen = new System.Collections.Generic.HashSet<Renderer>();
            int count = 0;
            foreach (Entry e in All)
            {
                if (e.bubble == null || !seen.Add(e.bubble)) continue;
                bool back = e.bubble.enabled && e.bubble.gameObject.activeInHierarchy && !e.bubble.forceRenderingOff, writing = false;
                foreach (Entry f in All) if (f.bubble == e.bubble && Draws(f)) writing = true;
                if (back != writing) count++;
            }
            return count;
        }
#endif

        /// <summary>
        /// windows = the frames of the windows made bigger by the soft edges (a name is hidden by any touch); frames = the frames as they are
        /// (a sign loses its writing only when they cover more than half of it).
        /// </summary>
        public static void HideBehind(System.Collections.Generic.IList<ScreenBox> windows, System.Collections.Generic.IList<ScreenBox> frames, Camera view)
        {
            All.RemoveAll(e => e.canvas == null);
            bool any = windows != null && windows.Count > 0 && view != null;
            foreach (Entry e in All)
            {
                bool hide = false;
                if (any)
                {
                    ScreenBox? box = CoverBox(e, view);
                    if (box.HasValue) hide = TextCover.Hidden(box.Value, e.share > 0f ? frames : windows, e.share);
                }
                Apply(e, hide);
            }
        }

        /// <summary>screenSize: the text keeps its size on the screen when the camera zooms.</summary>
        public static TMP_Text Create(Transform parent, string name, Vector2 localPosition, Vector2 sizeInPixels,
                                      Vector2 pivot, TextAnchor alignment, int fontSize, string startText, bool screenSize = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(localPosition.x, localPosition.y, 0f);
            go.transform.localScale = new Vector3(UnitsPerPixel, UnitsPerPixel, 1f);

            // Texts are always drawn above the sprites.
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = DepthOrder.Texts;

            var text = go.AddComponent<TextMeshProUGUI>();
            var rect = text.rectTransform;
            rect.sizeDelta = sizeInPixels;
            rect.pivot = pivot;
            text.color = Color.white;
            UiSkin.Outline(text, true);
            // Texts that keep their size on the screen are 4 pixels per unit of font size on a 2688x1242 screen.
            text.fontSize = screenSize ? Mathf.Max(fontSize, Mathf.Ceil(Readability.MinWorldSize(UiSkin.MinTextPixels, 1f))) : fontSize;
            text.alignment = UiKit.Alignment(alignment);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.text = startText;

            Sharpen(canvas);
            All.Add(new Entry { canvas = canvas, text = text, farHide = !screenSize && !name.StartsWith("BridgeStatus") });
            if (screenSize) go.AddComponent<KeepScreenSize>();
            return text;
        }
    }
}
