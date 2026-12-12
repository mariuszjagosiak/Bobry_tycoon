using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>Loading and cutting the smooth pictures of Resources/Art/Smooth.</summary>
    public static class SmoothSprites
    {
        const string Folder = "Art/Smooth/";

        public static Texture2D Load(string name)
        {
            var texture = Resources.Load<Texture2D>(Folder + name);
            if (texture == null)
            {
                Debug.LogWarning("Smooth art: " + name + " is missing.");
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

        static void Build()
        {
            icons = new Sprite[0];
            Texture2D texture = SmoothSprites.Load("resource_icons");
            byte[] alpha = SmoothSprites.Alpha(texture);
            if (alpha == null) return;
            List<PixelBox> boxes = SpriteCuts.Figures(alpha, texture.width, texture.height, 40, 32);
            if (boxes.Count != ResourceWallet.TypeCount)
            {
                Debug.LogWarning("Smooth art: resource_icons has " + boxes.Count + " icons, expected " + ResourceWallet.TypeCount + ".");
                return;
            }
            icons = new Sprite[boxes.Count];
            for (int i = 0; i < boxes.Count; i++)
            {
                PixelBox b = boxes[i];
                icons[i] = SmoothSprites.Cut(texture, new Rect(b.X, b.Y, b.Width, b.Height), new Vector2(0.5f, 0.5f),
                                             Mathf.Max(b.Width, b.Height));
            }
        }
    }
}
