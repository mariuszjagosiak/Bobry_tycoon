using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>Loading and cutting the smooth pictures of Resources/Art/Smooth.</summary>
    public static class SmoothSprites
    {
        public const string Folder = "Art/Smooth/";

        public const string LodgeFolder = "Art/Lodge/";

        public static Texture2D Load(string name) => Load(Folder, name);

        /// <summary>A picture of the given folder of Resources (Folder or LodgeFolder).</summary>
        public static Texture2D Load(string folder, string name)
        {
            var texture = Resources.Load<Texture2D>(folder + name);
            if (texture == null)
            {
                Debug.LogWarning("Smooth art: " + folder + name + " is missing.");
                return null;
            }
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        /// <summary>The transparency of a readable picture, bottom row first (null if it cannot be read).</summary>
        public static byte[] Alpha(Texture2D texture)
        {
            if (texture == null || !texture.isReadable) return null;
            Color32[] pixels = texture.GetPixels32();
            var alpha = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++) alpha[i] = pixels[i].a;
            return alpha;
        }

        /// <summary>A sprite of a part of the picture. pivot = parts of that part.</summary>
        public static Sprite Cut(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit)
        {
            return Sprite.Create(texture, rect, pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        /// <summary>count equal cells in a row; one cell is one unit wide at scale 1. Null if missing.</summary>
        public static Sprite[] Row(string name, int count)
        {
            Texture2D texture = Load(name);
            if (texture == null) return null;
            var sprites = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                SheetCell cell = SpriteSheetMath.Cell(texture.width, texture.height, i, count);
                sprites[i] = Cut(texture, new Rect(cell.X, cell.Y, cell.Width, cell.Height), new Vector2(0.5f, 0.5f), cell.Width);
            }
            return sprites;
        }
    }

    /// <summary>
    /// The icons of the resources (Wood, Acorns, Nuts, Apples, Mushrooms, Carrots), cut to what is visible.
    /// For the toll popups now; the screen interface can use the same later. The longer side is one unit at scale 1.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ResourceIcons
    {
        static Sprite[] icons;

        /// <summary>The icon, or null if the picture is missing.</summary>
        public static Sprite Get(ResourceType type)
        {
            if (icons == null || (icons.Length > 0 && icons[0] == null)) Build();
            int i = (int)type;
            return i >= 0 && i < icons.Length ? icons[i] : null;
        }

        /// <summary>The place of each resource in resource_icons.png (the second picture, the acorn, is not used); -1 = own picture.</summary>
        public static readonly int[] SheetPlace = { 0, -1, -1, 2, 3, 4, 5 };
        const int SheetIcons = 6;

        // Art/Smooth/icon_clay.png and icon_flint.png are used if they are there. Until they are, a coloured square with a letter stands in
        // (no warning in the log: the missing pictures are known).
        static readonly string[] LetterC = { " ### ", "#   #", "#    ", "#    ", "#    ", "#   #", " ### " };
        static readonly string[] LetterF = { "#####", "#    ", "#### ", "#    ", "#    ", "#    ", "#    " };

        static Sprite OwnIcon(ResourceType type)
        {
            var file = Resources.Load<Texture2D>(SmoothSprites.Folder + "icon_" + type.ToString().ToLowerInvariant());
            if (file != null)
            {
                file.filterMode = FilterMode.Bilinear;
                file.wrapMode = TextureWrapMode.Clamp;
                return SmoothSprites.Cut(file, new Rect(0, 0, file.width, file.height), new Vector2(0.5f, 0.5f), Mathf.Max(file.width, file.height));
            }

            const int size = 64, edge = 4, pixel = 6;
            bool clay = type == ResourceType.Clay;
            Color body = clay ? new Color(0.72f, 0.38f, 0.22f) : new Color(0.36f, 0.39f, 0.45f);
            string[] letter = clay ? LetterC : LetterF;
            int left = (size - 5 * pixel) / 2, bottom = (size - 7 * pixel) / 2;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool rim = x < edge || y < edge || x >= size - edge || y >= size - edge;
                    int col = (x - left) / pixel, row = 6 - (y - bottom) / pixel;
                    bool ink = x >= left && y >= bottom && col < 5 && row >= 0 && row < 7 && letter[row][col] == '#';
                    texture.SetPixel(x, y, ink ? Color.white : rim ? body * 0.55f : body);
                }
            texture.Apply();
            return SmoothSprites.Cut(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        static void Build()
        {
            icons = new Sprite[0];
            Texture2D texture = SmoothSprites.Load("resource_icons");
            byte[] alpha = SmoothSprites.Alpha(texture);
            if (alpha == null) return;
            List<PixelBox> boxes = SpriteCuts.Figures(alpha, texture.width, texture.height, 40, 32);
            if (boxes.Count != SheetIcons)
            {
                Debug.LogWarning("Smooth art: resource_icons has " + boxes.Count + " icons, expected " + SheetIcons + ".");
                return;
            }
            icons = new Sprite[ResourceWallet.TypeCount];
            for (int i = 0; i < icons.Length; i++)
            {
                if (SheetPlace[i] < 0)
                {
                    icons[i] = OwnIcon((ResourceType)i);
                    continue;
                }
                PixelBox b = boxes[SheetPlace[i]];
                icons[i] = SmoothSprites.Cut(texture, new Rect(b.X, b.Y, b.Width, b.Height), new Vector2(0.5f, 0.5f),
                                             Mathf.Max(b.Width, b.Height));
            }
        }
    }
}
