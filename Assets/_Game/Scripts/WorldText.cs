using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// Creates text that lives in the game world (a world space canvas), so it is drawn together with
    /// the world (48 canvas units = 1 world unit). All game texts share this one style.
    /// </summary>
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

        static readonly System.Collections.Generic.List<Canvas> All = new System.Collections.Generic.List<Canvas>();
        static bool hidden;

        /// <summary>
        /// The texts of the map are hidden while a window is open: the window pictures have see-through edges, and a text of the
        /// map must not show through them.
        /// </summary>
        public static void HideAll(bool hide)
        {
            if (hide == hidden) return;
            hidden = hide;
            All.RemoveAll(c => c == null);
            foreach (Canvas c in All) c.enabled = !hide;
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
            All.Add(canvas);
            if (screenSize) go.AddComponent<KeepScreenSize>();
            return text;
        }
    }
}
