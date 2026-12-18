#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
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
        class GridLabel { public RectTransform rect; public bool coordinate, edge; public float cellWidth, cellHeight; public int chars; }
        Sprite dash;

        public bool Shown => root != null && root.activeSelf;

        // ---- the paths of the beavers on the map (GameBalance.mapPaths): the pieces of the graph (magenta; a piece that is blocked now, by water or an unbuilt bridge, is dim), the nodes (yellow),
        // the door of the Great Lodge and the point in front of it (green), the work points (cyan). Shown by the "Paths" button (DevView.PathsShown), with the grid or without it; drawn again every second.
        // With "Path names" every node carries its name and its place (x, y in world units), to read the paths from a picture.
        GameObject mapPaths;
        float nextMapPaths;
        bool mapNamesDrawn;

        /// <summary>The lines of the paths are on the map now (for the scenarios).</summary>
        public bool PathsDrawn => mapPaths != null && mapPaths.activeSelf;

        void MapPathLines()
        {
            if (!DevView.PathsShown || SmoothWorld.Instance == null || !VillageVisuals.HasLodgeDoor)
            {
                if (mapPaths != null) mapPaths.SetActive(false);
                return;
            }
            if (mapPaths != null && Time.unscaledTime < nextMapPaths && mapNamesDrawn == DevView.PathNamesShown) { mapPaths.SetActive(true); return; }
            mapNamesDrawn = DevView.PathNamesShown;
            nextMapPaths = Time.unscaledTime + 1f;
            if (mapPaths != null) Destroy(mapPaths);
            mapPaths = new GameObject("DevMapPaths");
            mapPaths.transform.SetParent(transform, false);
            SmoothWorld world = SmoothWorld.Instance;
            MapPaths data = VillageVisuals.MapData;
            var index = new Dictionary<string, Vector3>();
            foreach (PathNode n in data.nodes) index[n.id] = new Vector3(n.x, n.y, 0f);
            foreach (PathEdge e in data.edges)
            {
                if (!index.TryGetValue(e.a, out Vector3 a) || !index.TryGetValue(e.b, out Vector3 b)) continue;
                bool free = world.Nav == null || world.Nav.ClearBetween(world.ToMap(a), world.ToMap(b), 0f, 0f);
                Piece(a, b, free ? new Color(1f, 0f, 1f, 0.95f) : new Color(1f, 0f, 1f, 0.3f));
            }
            foreach (KeyValuePair<string, Vector3> p in index)
            {
                Dot(p.Value, new Color(1f, 0.9f, 0f, 1f), 0.18f);
                if (DevView.PathNamesShown) NodeName(p.Key + " (" + p.Value.x.ToString("0.0", CultureInfo.InvariantCulture) + ", " + p.Value.y.ToString("0.0", CultureInfo.InvariantCulture) + ")", p.Value);
            }
            Vector3 door = VillageVisuals.DevLodgeDoorPoint, front = VillageVisuals.LodgeDoorFront;
            Dot(door, new Color(0.2f, 1f, 0.2f, 1f), 0.22f);
            Dot(front, new Color(0.2f, 1f, 0.2f, 1f), 0.18f);
            Piece(door, front, new Color(0.2f, 1f, 0.2f, 0.95f));
            foreach (Vector3 w in VillageVisuals.DevMapTargets()) Dot(w, new Color(0f, 1f, 1f, 1f), 0.22f);
        }

        void Piece(Vector3 a, Vector3 b, Color color)
        {
            var go = new GameObject("MapPathPiece");
            go.transform.SetParent(mapPaths.transform, false);
            go.transform.position = (a + b) * 0.5f;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            var line = go.AddComponent<SpriteRenderer>();
            line.sprite = dash != null ? dash : DashSprite();
            line.drawMode = SpriteDrawMode.Tiled;
            line.size = new Vector2(Vector3.Distance(a, b), 0.07f);
            line.color = color;
            line.sortingOrder = Order + 1;
        }

        // The name of a node, beside its dot.
        void NodeName(string text, Vector3 at)
        {
            TMP_Text label = WorldText.Create(mapPaths.transform, "MapPathName", new Vector2(at.x + 0.12f, at.y + 0.1f), new Vector2(260f, 26f), new Vector2(0f, 0f), TextAnchor.LowerLeft, 12, text, false);
            label.color = new Color(1f, 0.95f, 0.4f, 1f);
            label.raycastTarget = false;
            label.GetComponent<Canvas>().sortingOrder = Order + 3;
        }

        void Dot(Vector3 at, Color color, float size)
        {
            ShapeFactory.Create("MapPathDot", mapPaths.transform, ShapeFactory.Circle, color, new Vector2(at.x, at.y), new Vector2(size, size), Order + 2);
        }

        void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.f8Key.wasPressedThisFrame) Toggle();
            Scale();
            MapPathLines();
        }

        void Track(RectTransform rect, bool coordinate, bool edge, float cellWidth = 0f, float cellHeight = 0f, int chars = 0) =>
            labels.Add(new GridLabel { rect = rect, coordinate = coordinate, edge = edge, cellWidth = cellWidth, cellHeight = cellHeight, chars = chars });

        // The size of a label in the world, from its corner (the pivot): where the text of the game must stay free.
        Rect Bounds(GridLabel label, float scale)
        {
            int chars = label.chars;
            if (chars == 0)
            {
                TMP_Text words = label.rect.GetComponentInChildren<TMP_Text>();
                chars = words == null ? 4 : words.text.Length;
            }
            float width = DevGridMath.LabelWidth(chars, scale), height = DevGridMath.LabelHeight(scale);
            Vector3 at = label.rect.position;
            return new Rect(at.x, label.rect.pivot.y > 0.5f ? at.y - height : at.y, width, height);
        }

        void Scale()
        {
            if (root == null || !root.activeSelf) return;
            if (panner == null) panner = FindAnyObjectByType<CameraPanner>();
            if (panner == null) return;
            float scale = DevGridMath.LabelScale(panner.Zoom);
            bool changed = !Mathf.Approximately(scale, shownScale);
            shownScale = scale;
            Rect? avoid = VillageVisuals.FogTextArea; // the text over the far bank is never covered by a label
            foreach (GridLabel label in labels)
            {
                if (label.rect == null) continue;
                if (changed) label.rect.localScale = new Vector3(scale, scale, 1f);
                bool show = !label.coordinate || label.edge || scale <= 1.01f;
                // A square cut by the border of the world may be too narrow for its letter: then the letter is left out (no "A1B1").
                if (!label.coordinate && label.chars > 0)
                    show = label.cellWidth >= DevGridMath.LabelWidth(label.chars, scale) && label.cellHeight >= DevGridMath.LabelHeight(scale) + Pad;
                if (show && avoid.HasValue && avoid.Value.Overlaps(Bounds(label, scale))) show = false;
                if (label.rect.gameObject.activeSelf != show) label.rect.gameObject.SetActive(show);
            }
        }

        /// <summary>Scenarios: how many labels that are shown lie over the text of the fog (it must be 0).</summary>
        public int DevFogOverlaps
        {
            get
            {
                Scale();
                Rect? avoid = VillageVisuals.FogTextArea;
                if (!avoid.HasValue) return 0;
                int count = 0;
                foreach (GridLabel label in labels)
                    if (label.rect != null && label.rect.gameObject.activeSelf && avoid.Value.Overlaps(Bounds(label, shownScale))) count++;
                return count;
            }
        }

        readonly List<Rect> lineBoxes = new List<Rect>();

        /// <summary>Scenarios: how many pieces of the grid lines cross the text of the fog (it must be 0).</summary>
        public int DevFogLineOverlaps
        {
            get
            {
                Rect? avoid = VillageVisuals.FogTextArea;
                if (!avoid.HasValue || root == null || !root.activeSelf) return 0;
                int count = 0;
                {
                    var a = new ScreenBox(avoid.Value.x, avoid.Value.y, avoid.Value.width, avoid.Value.height);
                    foreach (Rect line in lineBoxes) if (DevGridMath.Crosses(new ScreenBox(line.x, line.y, line.width, line.height), a)) count++;
                }
                return count;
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
            lineBoxes.Clear();
            Rect? fogText = VillageVisuals.FogTextArea; // no dashes through the text over the far bank

            int left = DevGridMath.First(area.xMin, cell), right = DevGridMath.Last(area.xMax, cell);
            int bottom = DevGridMath.First(area.yMin, cell), top = DevGridMath.Last(area.yMax, cell);
            for (int i = left; i <= right; i++)
            {
                float x = i * cell;
                if (x >= area.xMin && x <= area.xMax) Line(new Vector2(x, area.center.y), area.height, 90f, DevGridMath.Major(i, every), fogText);
            }
            for (int i = bottom; i <= top; i++)
            {
                float y = i * cell;
                if (y >= area.yMin && y <= area.yMax) Line(new Vector2(area.center.x, y), area.width, 0f, DevGridMath.Major(i, every), fogText);
            }

            var holder = new GameObject("DevGridTexts", typeof(RectTransform), typeof(Canvas));
            holder.transform.SetParent(root.transform, false);
            holder.transform.localScale = new Vector3(UnitsPerPixel, UnitsPerPixel, 1f);
            var canvas = holder.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = DepthOrder.Texts - 1; // under the texts of the game (they stay readable), over the pictures; no raycaster
            WorldText.Sharpen(canvas);

            // The squares at the edge may be cut by the border of the world.
            for (int column = left; column < right; column++)
            {
                for (int row = top; row > bottom; row--)
                {
                    float x = Mathf.Max(column * cell, area.xMin), y = Mathf.Min(row * cell, area.yMax);
                    float under = Mathf.Max((row - 1) * cell, area.yMin);
                    string name = DevGridMath.Cell(column - left, top - row);
                    Track(Text(holder.transform, name, new Vector2(x + Pad, y - Pad), new Vector2(0f, 1f), Color.white), false, false,
                          (column + 1) * cell - x, y - under, name.Length);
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

        // A line of dashes; the part that would cross the text (avoid) is left out.
        void Line(Vector2 middle, float length, float angle, bool major, Rect? avoid)
        {
            bool vertical = angle > 45f;
            float from = (vertical ? middle.y : middle.x) - length * 0.5f, to = from + length, at = vertical ? middle.x : middle.y;
            ScreenBox? box = avoid.HasValue ? new ScreenBox(avoid.Value.x, avoid.Value.y, avoid.Value.width, avoid.Value.height) : (ScreenBox?)null;
            foreach (float[] piece in DevGridMath.Pieces(at, from, to, major ? Thick : Thin, vertical, box)) Segment(at, piece[0], piece[1], vertical, major);
        }

        void Segment(float at, float from, float to, bool vertical, bool major)
        {
            if (to - from < 0.01f) return;
            float thick = major ? Thick : Thin;
            Vector2 middle = vertical ? new Vector2(at, (from + to) * 0.5f) : new Vector2((from + to) * 0.5f, at);
            ScreenBox b = DevGridMath.LineBox(at, from, to, thick, vertical);
            lineBoxes.Add(new Rect(b.X, b.Y, b.Width, b.Height));
            Draw(middle, to - from, vertical ? 90f : 0f, major);
        }

        void Draw(Vector2 middle, float length, float angle, bool major)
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
