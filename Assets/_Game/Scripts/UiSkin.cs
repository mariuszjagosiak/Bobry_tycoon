using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace BeaverTown
{
    public enum ButtonSkin { Green, Brown, Blue, Gray }

    public enum SlotSkin { Normal, Selected, Off }

    /// <summary>
    /// The fonts (TextMeshPro assets made at Play from the ttf files, dynamic atlas) and the pictures of the
    /// interface (Resources/Art/Smooth/UI). Rects below are in picture pixels, counted from the bottom left.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class UiSkin
    {
        const string Folder = "Art/Smooth/UI/";
        static readonly Color DarkOutline = new Color(0.24f, 0.11f, 0.02f, 1f);
        static readonly Color LightOutline = new Color(1f, 0.95f, 0.8f, 1f);

        // The atlas: letters this big with this much room around them; the outline needs that room.
        public const int Sampling = 60, Padding = 12;
        public const float OutlineWidth = 0.35f, Dilate = 0.25f;

        static Material titleLight, bodyLight;

        static float minPixels;

        /// <summary>No text is smaller than this on a 2688x1242 screen (WorldConfig).</summary>
        public static float MinTextPixels
        {
            get
            {
                if (minPixels <= 0f)
                {
                    WorldConfig config = SmoothWorld.Instance != null ? SmoothWorld.Instance.Config : null;
                    if (config == null) return 22f;
                    minPixels = config.minTextPixels;
                }
                return minPixels;
            }
        }

        /// <summary>Gives the text the outline that shows on its background: light around dark letters, else dark.</summary>
        public static void Outline(TMP_Text text, bool title)
        {
            TMP_FontAsset font = title ? TitleFont : BodyFont;
            if (font == null) return;
            text.font = font;
            Color c = text.color;
            if (Readability.Luminance(c.r, c.g, c.b) >= 0.2) return; // the material of the font: dark outline
            UseLightOutline(text, title);
        }

        /// <summary>A light outline, also around light letters (labels on the dark slots).</summary>
        public static void UseLightOutline(TMP_Text text, bool title)
        {
            TMP_FontAsset font = title ? TitleFont : BodyFont;
            if (font == null) return;

            Material light = title ? titleLight : bodyLight;
            if (light == null)
            {
                light = new Material(font.material) { name = font.name + " light outline" };
                light.SetColor(ShaderUtilities.ID_OutlineColor, LightOutline);
                if (title) titleLight = light;
                else bodyLight = light;
            }
            text.fontSharedMaterial = light;
        }

        static Material locked;

        /// <summary>White letters with a thick dark outline, for the word on a locked slot.</summary>
        public static void UseThickOutline(TMP_Text text)
        {
            TMP_FontAsset font = TitleFont;
            if (font == null) return;
            if (locked == null)
            {
                locked = new Material(font.material) { name = font.name + " thick outline" };
                locked.SetColor(ShaderUtilities.ID_OutlineColor, Rgb(Readability.LockedOutline));
                locked.SetFloat(ShaderUtilities.ID_OutlineWidth, Readability.LockedOutlineWidth);
                locked.SetFloat(ShaderUtilities.ID_FaceDilate, Readability.LockedDilate);
            }
            text.font = font;
            text.fontSharedMaterial = locked;
            text.characterSpacing = Readability.LockedSpacing;
        }

        // ---- fonts ----

        static TMP_FontAsset titleFont, bodyFont;

        /// <summary>Lilita One: headings and numbers.</summary>
        public static TMP_FontAsset TitleFont
        {
            get
            {
                if (titleFont == null) Build();
                return titleFont;
            }
        }

        /// <summary>Fredoka: descriptions.</summary>
        public static TMP_FontAsset BodyFont
        {
            get
            {
                if (bodyFont == null) Build();
                return bodyFont;
            }
        }

        static void Build()
        {
            titleFont = MakeFont("LilitaOne-Regular");
            bodyFont = MakeFont("Fredoka-SemiBold");
            // A letter missing in one font is taken from the other.
            if (titleFont != null && bodyFont != null && titleFont != bodyFont)
            {
                titleFont.fallbackFontAssetTable = new List<TMP_FontAsset> { bodyFont };
                bodyFont.fallbackFontAssetTable = new List<TMP_FontAsset> { titleFont };
            }
        }

        static TMP_FontAsset MakeFont(string name)
        {
            var font = Resources.Load<Font>("Fonts/" + name);
            TMP_FontAsset asset = font == null ? null
                : TMP_FontAsset.CreateFontAsset(font, Sampling, Padding, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            if (asset == null)
            {
                Debug.LogWarning("Font " + name + " could not be used, the default one is shown.");
                return TMP_Settings.defaultFontAsset;
            }
            asset.name = name;
            asset.TryAddCharacters(Characters(), out _); // any other letter is added when it is first shown

            Material material = asset.material;
            Shader shader = Shader.Find("TextMeshPro/Distance Field"); // the outline always works with it
            if (shader != null) material.shader = shader;
            material.SetFloat(ShaderUtilities.ID_FaceDilate, Dilate);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, OutlineWidth);
            material.SetColor(ShaderUtilities.ID_OutlineColor, DarkOutline);
            return asset;
        }

        // ASCII and the extended Latin letters (Polish, German, French, Spanish, ...), and a few signs.
        static string Characters()
        {
            var text = new System.Text.StringBuilder();
            for (int c = 0x20; c <= 0x7E; c++) text.Append((char)c);
            for (int c = 0xA0; c <= 0x24F; c++) text.Append((char)c);
            text.Append("→–—‘’‚“”„…€");
            return text.ToString();
        }

        // ---- pictures ----

        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        static Sprite paper;

        /// <summary>A white rounded rectangle for backgrounds of texts (sliced; colour it as needed).</summary>
        public static Sprite Rounded
        {
            get
            {
                if (paper != null) return paper;
                const int size = 48, radius = 16;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Max(0f, radius - (x + 0.5f), x + 0.5f - (size - radius));
                        float dy = Mathf.Max(0f, radius - (y + 0.5f), y + 0.5f - (size - radius));
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy))));
                    }
                }
                texture.Apply();
                // 100 pixels per unit: the corners are 0.16 units wide at scale 1.
                paper = Sprite.Create(texture, new Rect(0, 0, size, size), Middle, 100f, 0, SpriteMeshType.FullRect,
                                      new Vector4(radius, radius, radius, radius));
                return paper;
            }
        }

        static readonly Dictionary<Texture2D, Texture2D> solid = new Dictionary<Texture2D, Texture2D>();

        // The paper of a window is fully opaque: what the picture has as almost opaque (the paper) becomes opaque; the soft edges stay as they are.
        static Texture2D SolidPaper(Texture2D texture, string name)
        {
            if (solid.TryGetValue(texture, out Texture2D done) && done != null) return done;
            if (!texture.isReadable) return texture;
            Color32[] pixels = texture.GetPixels32();
            for (int i = 0; i < pixels.Length; i++) pixels[i].a = WindowPaper.Alpha(pixels[i].a);
            if (WindowPaper.HasSeam(name)) SmoothSeam(pixels, texture.width, texture.height);
            var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            copy.SetPixels32(pixels);
            copy.Apply();
            solid[texture] = copy;
            return copy;
        }

        static float Light(Color32 c) => (c.r + c.g + c.b) / 3f;

        // The bars of the plain window are darker in their 180 pixel ends than beside them: where the window stretches, that is a seam. The middle
        // starts as dark as the end and returns to its own colour (WindowPaper.SeamGain).
        static void SmoothSeam(Color32[] pixels, int width, int height)
        {
            int border = WindowPaper.PlainBorder, look = WindowPaper.SeamLook;
            foreach (bool top in new[] { true, false })
            {
                // Texture rows count from the bottom: the top bar is at the end.
                int from = top ? height - WindowPaper.BarTo : WindowPaper.BarFrom, to = top ? height - WindowPaper.BarFrom : WindowPaper.BarTo;
                foreach (bool left in new[] { true, false })
                {
                    float end = 0f, middle = 0f; int n = 0;
                    for (int y = from; y < to; y++)
                        for (int k = 0; k < look; k++)
                        {
                            int outer = left ? border - 1 - k : width - border + k, inner = left ? border + k : width - border - 1 - k;
                            end += Light(pixels[y * width + outer]); middle += Light(pixels[y * width + inner]); n++;
                        }
                    float gain = WindowPaper.SeamGain(end / n, middle / n);
                    for (int y = from; y < to; y++)
                        for (int d = 0; d < WindowPaper.SeamRamp; d++)
                        {
                            int x = left ? border + d : width - border - 1 - d;
                            Color32 c = pixels[y * width + x];
                            float g = WindowPaper.GainAt(gain, d);
                            pixels[y * width + x] = new Color32((byte)(c.r * g), (byte)(c.g * g), (byte)(c.b * g), c.a);
                        }
                }
            }
        }

        static Sprite Get(string name, float x, float y, float width, float height, Vector4 border, Vector2 pivot)
        {
            string key = name + x + "," + y;
            if (sprites.TryGetValue(key, out Sprite sprite) && sprite != null) return sprite;

            var texture = Resources.Load<Texture2D>(Folder + name);
            if (texture == null)
            {
                Debug.LogWarning("Smooth art: " + Folder + name + " is missing.");
                return null;
            }
            if (WindowPaper.Is(name)) texture = SolidPaper(texture, name);
            sprite = Sprite.Create(texture, new Rect(x, y, width, height), pivot, 100f, 0, SpriteMeshType.FullRect, border);
            sprites[key] = sprite;
            return sprite;
        }

        static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);

        /// <summary>The whole market window (ribbon on top, two inner panels), 1536 x 1024.</summary>
        public static Sprite MarketWindow => Get("ui_window", 0, 0, 1536, 1024, Vector4.zero, Middle);

        /// <summary>The same wooden frame without ribbon and panels; it can be stretched (9 slices).</summary>
        public static Sprite PlainWindow => Get("ui_window_plain", 0, 0, 1512, 956, new Vector4(180, 180, 180, 180), Middle);

        public static Sprite Button(ButtonSkin skin) =>
            Get("ui_buttons", 4 + 512 * (int)skin, 3, 504, 250, new Vector4(100, 100, 100, 100), Middle);

        public static Sprite Slot(SlotSkin skin)
        {
            float x = skin == SlotSkin.Normal ? 65 : skin == SlotSkin.Selected ? 747 : 1430;
            return Get("ui_slot", x, 13, skin == SlotSkin.Off ? 677 : 680, 698, new Vector4(190, 190, 190, 190), Middle);
        }

        /// <summary>The wooden frame of a bar (2058 x 308).</summary>
        public static Sprite BarFrame => Get("ui_bar", 57, 307, 2058, 308, Vector4.zero, Middle);
        public static Sprite BarFill => Get("ui_bar", 78, 87, 2016, 111, Vector4.zero, Middle);

        /// <summary>The empty wooden sign; the pivot is the foot of its post.</summary>
        public static Sprite Sign => Get("ui_sign", 11, 76, 1230, 1100, Vector4.zero, new Vector2(0.5f, 0f));

        static Sprite circle;

        /// <summary>A white disc with a soft edge (for the number badge).</summary>
        public static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size, size) * 0.5f);
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(size * 0.5f - d)));
                    }
                }
                texture.Apply();
                circle = Sprite.Create(texture, new Rect(0, 0, size, size), Middle, size);
                return circle;
            }
        }

        static Sprite sliderTrack, sliderFill, glow;

        /// <summary>A brown pill in the frame of the buttons (dark outline, golden ring), 36 units high.</summary>
        public static Sprite SliderTrack => sliderTrack != null ? sliderTrack : sliderTrack = Pill(72, (depth, up) =>
            depth < 6f ? Rgb(SliderLook.Outline)
            : depth < 14f ? Rgb(SliderLook.Ring)
            : depth < 16f ? Rgb(SliderLook.RingEdge)
            : Rgb(SliderLook.Track));

        /// <summary>A pill with the green of the Trade button (light on top), 20 units high.</summary>
        public static Sprite SliderFill => sliderFill != null ? sliderFill : sliderFill = Pill(40, (depth, up) =>
            up > 0.6f ? Color.Lerp(Rgb(SliderLook.FillMiddle), Rgb(SliderLook.FillTop), (up - 0.6f) / 0.4f)
            : Color.Lerp(Rgb(SliderLook.FillBottom), Rgb(SliderLook.FillMiddle), up / 0.6f));

        /// <summary>A round soft light (white, fading to the edge).</summary>
        public static Sprite Glow
        {
            get
            {
                if (glow != null) return glow;
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size, size) * 0.5f) / (size * 0.5f);
                        float a = Mathf.Clamp01(1f - d);
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                    }
                }
                texture.Apply();
                return glow = Sprite.Create(texture, new Rect(0, 0, size, size), Middle, size);
            }
        }

        static Color Rgb(float[] c) => new Color(c[0], c[1], c[2], 1f);

        static Sprite padlock;

        static Sprite bin;

        /// <summary>A white bin with a lid in a dark outline (64 x 76 picture pixels), drawn here.</summary>
        public static Sprite Bin
        {
            get
            {
                if (bin != null) return bin;
                const int width = 64, height = 76;
                const float edge = 4f;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        float px = Mathf.Abs(x + 0.5f - 32f), py = y + 0.5f;
                        // How far outside the white shape: the can (wider at the top), the lid, the handle.
                        float can = Mathf.Max(px - (17f + 4f * Mathf.InverseLerp(6f, 50f, py)), Mathf.Abs(py - 28f) - 22f);
                        float lid = Mathf.Max(px - 26f, Mathf.Abs(py - 58f) - 4f);
                        float handle = Mathf.Max(px - 9f, Mathf.Abs(py - 65f) - 4f);
                        float d = Mathf.Min(can, Mathf.Min(lid, handle));
                        bool line = py > 13f && py < 44f && (px < 2f || Mathf.Abs(px - 10f) < 2f); // the three ribs
                        Color color = d <= 0f && !line ? Rgb(Readability.LockedText) : Rgb(Readability.LockedOutline);
                        color.a = Mathf.Clamp01(edge + 0.5f - d);
                        texture.SetPixel(x, y, color);
                    }
                }
                texture.Apply();
                bin = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
                return bin;
            }
        }

        /// <summary>A white padlock in a dark outline (64 x 76 picture pixels), drawn here.</summary>
        public static Sprite Padlock
        {
            get
            {
                if (padlock != null) return padlock;
                const int width = 64, height = 76;
                const float edge = 4f;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        // How far outside the white shape: the body, the shackle (a half ring and two legs).
                        var q = new Vector2(Mathf.Abs(p.x - 32f) - 18f, Mathf.Abs(p.y - 24f) - 14f);
                        float body = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - 6f;
                        float shackle = p.y >= 52f
                            ? Mathf.Abs(Vector2.Distance(p, new Vector2(32f, 52f)) - 15f) - 4.5f
                            : Mathf.Max(Mathf.Abs(Mathf.Abs(p.x - 32f) - 15f) - 4.5f, 40f - p.y);
                        float d = Mathf.Min(body, shackle);
                        // The key hole.
                        bool hole = Vector2.Distance(p, new Vector2(32f, 28f)) < 6f || (Mathf.Abs(p.x - 32f) < 3f && p.y > 15f && p.y < 28f);
                        Color color = d <= 0f && !hole ? Rgb(Readability.LockedText) : Rgb(Readability.LockedOutline);
                        color.a = Mathf.Clamp01(edge + 0.5f - d);
                        texture.SetPixel(x, y, color);
                    }
                }
                texture.Apply();
                return padlock = Sprite.Create(texture, new Rect(0, 0, width, height), Middle, 100f);
            }
        }

        // A sliced pill, size x size picture pixels (shown at half: 2 picture pixels are 1 unit).
        // paint: depth from the edge in picture pixels, up = 0 at the bottom .. 1 at the top.
        static Sprite Pill(int size, System.Func<float, float, Color> paint)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float radius = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float depth = radius - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius, radius));
                    Color color = paint(Mathf.Max(0f, depth), (y + 0.5f) / size);
                    color.a = Mathf.Clamp01(depth);
                    texture.SetPixel(x, y, color);
                }
            }
            texture.Apply();
            float border = radius - 1f;
            return Sprite.Create(texture, new Rect(0, 0, size, size), Middle, 100f, 0, SpriteMeshType.FullRect,
                                 new Vector4(border, border, border, border));
        }

        /// <summary>Puts a picture on an Image. border = how wide the sliced edge is shown (0 = not sliced).</summary>
        public static void Dress(Image image, Sprite sprite, float border = 0f)
        {
            if (sprite == null) return; // the plain colour stays
            image.sprite = sprite;
            image.color = Color.white;
            if (border > 0f && sprite.border.x > 0f)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = sprite.border.x / border;
            }
            else
            {
                image.type = Image.Type.Simple;
            }
        }
    }
}
