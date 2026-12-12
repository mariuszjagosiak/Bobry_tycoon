using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// Creates text that lives in the game world (a world space canvas), so it is drawn together with
    /// the pixel art and scales with the 480x270 pixel grid. All game texts share this one style.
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

        /// <summary>A thicker dark outline, for texts over bright pictures.</summary>
        public static void Strengthen(Text text)
        {
            var outline = text.GetComponent<Outline>();
            if (outline == null) outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.12f, 0.06f, 0.02f, 1f);
            outline.effectDistance = new Vector2(1.4f, -1.4f);
        }

        /// <summary>screenSize: the text keeps its size on the screen when the camera zooms.</summary>
        public static Text Create(Transform parent, string name, Vector2 localPosition, Vector2 sizeInPixels,
                                  Vector2 pivot, TextAnchor alignment, int fontSize, string startText, bool screenSize = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(localPosition.x, localPosition.y, 0f);
            go.transform.localScale = new Vector3(UnitsPerPixel, UnitsPerPixel, 1f);

            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = sizeInPixels;
            rect.pivot = pivot;

            // Texts are always drawn above the sprites.
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = DepthOrder.Texts;

            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = startText;

            Sharpen(canvas);
            if (screenSize) go.AddComponent<KeepScreenSize>();

            // Dark outline, one art pixel thick, so the text is readable on the green meadow.
            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0.05f, 0.05f, 0.05f, 1f);
            outline.effectDistance = new Vector2(1f, -1f);

            return text;
        }
    }
}
