#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BeaverTown
{
    /// <summary>
    /// Development only: dashed lines over the map with the name of every square, switched by F8 or the dev
    /// panel. It only draws: nothing of it takes a tap, and the order of the other pictures stays.
    /// </summary>
    public class DevGrid : MonoBehaviour
    {
        /// <summary>Over everything in the world (the texts of the game are at 30000).</summary>
        const int Order = 31000;
        const float Thin = 0.03f, Thick = 0.08f, Dash = 0.25f;
        const float Pad = 0.06f; // of the texts from the lines
        const float UnitsPerPixel = 1f / 48f; // as the world texts

        GameObject root;
        readonly List<GridLabel> labels = new List<GridLabel>();
        CameraPanner panner;
        float shownScale;

        // A label of the grid. Far out the letters of the squares grow, and the coordinates stay only at the edge of the world.
        class GridLabel { public RectTransform rect; public bool coordinate, edge; }
        Sprite dash;

        public bool Shown => root != null && root.activeSelf;

        void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.f8Key.wasPressedThisFrame) Toggle();
            Scale();
        }

        void Track(RectTransform rect, bool coordinate, bool edge) => labels.Add(new GridLabel { rect = rect, coordinate = coordinate, edge = edge });

        void Scale()
        {
            if (root == null || !root.activeSelf) return;
            if (panner == null) panner = FindAnyObjectByType<CameraPanner>();
            if (panner == null) return;
            float scale = DevGridMath.LabelScale(panner.Zoom);
            if (Mathf.Approximately(scale, shownScale)) return;
            shownScale = scale;
            foreach (GridLabel label in labels)
            {
                if (label.rect == null) continue;
                label.rect.localScale = new Vector3(scale, scale, 1f);
                bool show = !label.coordinate || label.edge || scale <= 1.01f;
                if (label.rect.gameObject.activeSelf != show) label.rect.gameObject.SetActive(show);
            }
        }

        /// <summary>The grid on or off (scenarios).</summary>
        public void Set(bool on)
        {
            if (on != Shown) Toggle();
        }

        public void Toggle()
        {
            if (root == null) Build();
            else root.SetActive(!root.activeSelf);
        }

        void Build()
        {
            SmoothWorld world = SmoothWorld.Instance;
            if (world == null) return;
            Rect area = world.WorldBounds;
            float cell = Mathf.Max(0.5f, world.Config.devGridCell);
            int every = world.Config.devGridMajorEvery;

            root = new GameObject("DevGrid");
            root.transform.SetParent(transform, false);
            dash = DashSprite();

            int left = DevGridMath.First(area.xMin, cell), right = DevGridMath.Last(area.xMax, cell);
            int bottom = DevGridMath.First(area.yMin, cell), top = DevGridMath.Last(area.yMax, cell);
            for (int i = left; i <= right; i++)
            {
                float x = i * cell;
                if (x >= area.xMin && x <= area.xMax) Line(new Vector2(x, area.center.y), area.height, 90f, DevGridMath.Major(i, every));
            }
            for (int i = bottom; i <= top; i++)
            {
                float y = i * cell;
                if (y >= area.yMin && y <= area.yMax) Line(new Vector2(area.center.x, y), area.width, 0f, DevGridMath.Major(i, every));
            }

            var holder = new GameObject("DevGridTexts", typeof(RectTransform), typeof(Canvas));
            holder.transform.SetParent(root.transform, false);
            holder.transform.localScale = new Vector3(UnitsPerPixel, UnitsPerPixel, 1f);
            var canvas = holder.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = Order + 1; // no raycaster: taps go through
            WorldText.Sharpen(canvas);

            // The squares at the edge may be cut by the border of the world.
            for (int column = left; column < right; column++)
            {
                for (int row = top; row > bottom; row--)
                {
                    float x = Mathf.Max(column * cell, area.xMin), y = Mathf.Min(row * cell, area.yMax);
                    float under = Mathf.Max((row - 1) * cell, area.yMin);
                    Track(Text(holder.transform, DevGridMath.Cell(column - left, top - row), new Vector2(x + Pad, y - Pad), new Vector2(0f, 1f), Color.white), false, false);
                    // The world coordinates beside the main lines of this square.
                    if (DevGridMath.Major(column, every) && column * cell >= area.xMin)
                        Track(Backed(holder.transform, "x " + Number(column * cell), new Vector2(column * cell + Pad, under + 0.5f), new Vector2(0f, 0f), Color.yellow), true, row == bottom + 1);
                    if (DevGridMath.Major(row - 1, every) && (row - 1) * cell >= area.yMin)
                        Track(Backed(holder.transform, "y " + Number((row - 1) * cell), new Vector2(x + Pad, under + 0.04f), new Vector2(0f, 0f), Color.yellow), true, column == left && row != bottom + 1);
                }
            }
        }

        // A label on a dark ground, for the coordinates.
        static RectTransform Backed(Transform holder, string words, Vector2 at, Vector2 pivot, Color color)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(holder, false);
            var rect = (RectTransform)go.transform;
            rect.pivot = pivot;
            rect.sizeDelta = new Vector2(words.Length * DevGridMath.CharUnits / UnitsPerPixel + 8f, DevGridMath.LineUnits / UnitsPerPixel);
            rect.localPosition = new Vector3(at.x / UnitsPerPixel, at.y / UnitsPerPixel, 0f);
            var ground = go.GetComponent<UnityEngine.UI.Image>();
            ground.color = new Color(0f, 0f, 0f, 0.75f);
            ground.raycastTarget = false;
            RectTransform text = Text(go.transform, words, Vector2.zero, new Vector2(0.5f, 0.5f), color);
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.offsetMin = text.offsetMax = Vector2.zero;
            text.GetComponent<TMP_Text>().alignment = TextAlignmentOptions.Center;
            return rect;
        }

        static string Number(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        void Line(Vector2 middle, float length, float angle, bool major)
        {
            var go = new GameObject(major ? "MainLine" : "Line");
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(middle.x, middle.y, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            var line = go.AddComponent<SpriteRenderer>();
            line.sprite = dash;
            line.drawMode = SpriteDrawMode.Tiled;
            line.size = new Vector2(length, major ? Thick : Thin);
            line.color = major ? new Color(1f, 0.92f, 0.2f, 0.95f) : new Color(1f, 1f, 1f, 0.6f);
            line.sortingOrder = Order;
        }

        static RectTransform Text(Transform holder, string words, Vector2 at, Vector2 pivot, Color color)
        {
            var go = new GameObject("Cell", typeof(RectTransform));
            go.transform.SetParent(holder, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            RectTransform rect = text.rectTransform;
            rect.pivot = pivot;
            rect.sizeDelta = new Vector2(90f, 20f);
            rect.localPosition = new Vector3(at.x / UnitsPerPixel, at.y / UnitsPerPixel, 0f);
            text.fontSize = 16f;
            text.alignment = pivot.y > 0.5f ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.BottomLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = color;
            text.raycastTarget = false;
            text.text = words;
            UiSkin.Outline(text, true);
            return rect;
        }

        // One dash and one gap; repeated along a line.
        static Sprite DashSprite()
        {
            var texture = new Texture2D(16, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[16];
            for (int i = 0; i < 16; i++) pixels[i] = new Color32(255, 255, 255, (byte)(i < 10 ? 255 : 0));
            texture.SetPixels32(pixels);
            texture.Apply();
            // 16 pixels are Dash units; one pixel high, tiled to the thickness.
            return Sprite.Create(texture, new Rect(0, 0, 16, 1), new Vector2(0.5f, 0.5f), 16f / Dash, 0, SpriteMeshType.FullRect);
        }
    }
}
#endif
