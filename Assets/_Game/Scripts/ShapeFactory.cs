using UnityEngine;

namespace BeaverTown
{
    /// <summary>Makes simple placeholder shapes (square, circle) without any image files.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ShapeFactory
    {
        static Sprite square;
        static Sprite circle;

        /// <summary>A 1x1 unit white square. Use the size parameter to stretch it.</summary>
        public static Sprite Square
        {
            get
            {
                if (square == null)
                {
                    var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                    tex.SetPixel(0, 0, Color.white);
                    tex.Apply();
                    tex.filterMode = FilterMode.Point;
                    square = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
                }
                return square;
            }
        }

        /// <summary>A 1 unit wide white circle. Stretch it to get an oval.</summary>
        public static Sprite Circle
        {
            get
            {
                if (circle == null)
                {
                    const int size = 128;
                    float radius = size * 0.5f;
                    var pixels = new Color32[size * size];
                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                        {
                            float dx = x + 0.5f - radius;
                            float dy = y + 0.5f - radius;
                            float distance = Mathf.Sqrt(dx * dx + dy * dy);
                            // One pixel of soft edge so the circle is not jagged.
                            byte alpha = (byte)(Mathf.Clamp01(radius - distance) * 255f);
                            pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                        }
                    }
                    var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                    tex.SetPixels32(pixels);
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.filterMode = FilterMode.Bilinear;
                    tex.Apply();
                    circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                }
                return circle;
            }
        }

        /// <summary>Creates a colored shape as a child object.</summary>
        public static SpriteRenderer Create(string name, Transform parent, Sprite sprite, Color color,
                                            Vector2 localPosition, Vector2 size, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }
    }
}
