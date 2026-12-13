using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>Small helpers to build uGUI (screen space) from code.</summary>
    public static class UiKit
    {
        /// <summary>The colour of texts on the light parchment of the windows.</summary>
        public static readonly Color Ink = new Color(0.27f, 0.13f, 0.03f, 1f);
        public static readonly Color Cream = new Color(1f, 0.94f, 0.76f, 1f);

        /// <summary>A canvas over the game with the reference size 1920x1080.</summary>
        public static Transform MakeCanvas(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return go.transform;
        }

        // Buttons need an EventSystem. The project uses the new Input System, so use its UI module.
        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        /// <summary>A colored rectangle. The anchor is the same for the pivot and the position.</summary>
        public static RectTransform MakeImage(string name, Transform parent, Color color, Vector2 size, Vector2 anchor,
                                              Vector2 position, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return rect;
        }

        /// <summary>A picture of the skin, centred on position (from the middle of the parent).</summary>
        public static Image MakePicture(string name, Transform parent, Sprite sprite, Vector2 size, Vector2 position,
                                        float border = 0f, bool raycast = false)
        {
            var center = new Vector2(0.5f, 0.5f);
            Image image = MakeImage(name, parent, Color.white, size, center, position, raycast).GetComponent<Image>();
            UiSkin.Dress(image, sprite, border);
            return image;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>title = Lilita One (headings, numbers), otherwise Fredoka (descriptions).</summary>
        public static TMP_Text MakeText(string name, Transform parent, string content, int size, Color color, Vector2 rectSize,
                                        Vector2 anchor, Vector2 position, TextAnchor alignment, bool title = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            var rect = text.rectTransform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.sizeDelta = rectSize;
            rect.anchoredPosition = position;

            text.color = color;
            UiSkin.Outline(text, title);
            text.fontSize = Mathf.Max(size, Readability.MinCanvasSize(UiSkin.MinTextPixels));
            text.alignment = Alignment(alignment);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.richText = true;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        /// <summary>The text gets smaller (down to min) until it fits its rectangle.</summary>
        public static void Shrink(TMP_Text text, float min)
        {
            text.enableAutoSizing = true;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = Mathf.Min(text.fontSize, Mathf.Max(min, Readability.MinCanvasSize(UiSkin.MinTextPixels)));
        }

        public static TextAlignmentOptions Alignment(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.Center;
            }
        }

        /// <summary>A wooden button. While it cannot be pressed it is gray.</summary>
        public static Button MakeButton(string name, Transform parent, string label, ButtonSkin skin, Vector2 size,
                                        Vector2 anchor, Vector2 position, int fontSize, out TMP_Text labelText)
        {
            RectTransform rect = MakeImage(name, parent, Color.gray, size, anchor, position, true);
            var image = rect.GetComponent<Image>();
            UiSkin.Dress(image, UiSkin.Button(skin), size.y * 0.4f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState { disabledSprite = UiSkin.Button(ButtonSkin.Gray) };

            labelText = MakeText("Label", rect, label, fontSize, Color.white, size - new Vector2(30f, 16f),
                                 new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), TextAnchor.MiddleCenter, true);
            Shrink(labelText, 18f);
            return button;
        }
    }
}
