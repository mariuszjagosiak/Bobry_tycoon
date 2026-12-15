using System;

namespace BeaverTown
{
    /// <summary>A rectangle on the screen in pixels, y grows upwards (no Unity code).</summary>
    public struct ScreenBox
    {
        public float X, Y, Width, Height;

        public ScreenBox(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float XMax => X + Width;
        public float YMax => Y + Height;

        public bool Overlaps(ScreenBox o) => X < o.XMax && o.X < XMax && Y < o.YMax && o.Y < YMax;

        /// <summary>True if this box lies completely in the other one.</summary>
        public bool Inside(ScreenBox o) => X >= o.X - 0.01f && XMax <= o.XMax + 0.01f && Y >= o.Y - 0.01f && YMax <= o.YMax + 0.01f;

        /// <summary>The same box moved (not resized) into area. A box too big starts at the left or bottom edge.</summary>
        public ScreenBox MovedInto(ScreenBox area) => new ScreenBox(
            Math.Max(area.X, Math.Min(X, area.XMax - Width)),
            Math.Max(area.Y, Math.Min(Y, area.YMax - Height)), Width, Height);
    }

    /// <summary>Where the list of trips stands so that all of it can be read.</summary>
    public static class ListPlacement
    {
        /// <summary>
        /// above = the usual place over the tree; side = right of the tree; safe = the part of the screen the list
        /// may use; panel = a part of it that is taken (the level panel).
        /// </summary>
        public static ScreenBox Place(ScreenBox above, ScreenBox side, ScreenBox safe, ScreenBox panel)
        {
            if (above.Inside(safe) && !above.Overlaps(panel)) return above;
            return Avoid(side.MovedInto(safe), panel, safe);
        }

        // Out from under the panel: to the right of it or below it, whichever is the shorter way.
        static ScreenBox Avoid(ScreenBox box, ScreenBox panel, ScreenBox safe)
        {
            if (!box.Overlaps(panel)) return box;
            var right = new ScreenBox(panel.XMax, box.Y, box.Width, box.Height);
            var below = new ScreenBox(box.X, panel.Y - box.Height, box.Width, box.Height);
            bool rightFits = right.Inside(safe), belowFits = below.Inside(safe);
            if (rightFits && (!belowFits || right.X - box.X <= box.Y - below.Y)) return right;
            return belowFits ? below : right.MovedInto(safe);
        }
    }

    /// <summary>How a world label ("Building 1:23") is shown at one zoom.</summary>
    public struct WorldLabelSize
    {
        /// <summary>False = too small for words: only the time, on the thing itself.</summary>
        public bool Word;
        /// <summary>The size in the world, as a part of the size at zoom 1.</summary>
        public float Scale;
        /// <summary>The font size on the screen.</summary>
        public float Pixels;
    }

    /// <summary>
    /// World labels get smaller with the map (no Unity code). At the start zoom and closer they keep the size
    /// they have there; farther out they shrink like the things of the world. Under the smallest size the word
    /// goes and only the time stays, at the smallest size.
    /// </summary>
    public static class WorldLabel
    {
        /// <summary>The height of a line and the width of a letter, in font sizes (rather too big than too small).</summary>
        public const float Line = 1.15f, Letter = 0.6f;
        /// <summary>World units between a bridge and the label over it.</summary>
        public const float Above = 0.05f;

        /// <summary>basePixels = the font size on the screen at the start zoom.</summary>
        public static WorldLabelSize At(float zoom, float startZoom, float basePixels, float minPixels)
        {
            float pixels = basePixels * Math.Min(1f, zoom / startZoom);
            if (pixels >= minPixels) return new WorldLabelSize { Word = true, Scale = 1f / Math.Max(zoom, startZoom), Pixels = pixels };
            return new WorldLabelSize { Word = false, Scale = minPixels / (basePixels * zoom), Pixels = minPixels };
        }

        /// <summary>
        /// The room a bridge label takes (world units): two lines over the bridge, or the time alone in the
        /// middle of it. font = the font size in world units at this zoom; letters = of the longer line.
        /// </summary>
        public static ScreenBox Box(float centerX, float centerY, float deckHeight, bool word, float font, int letters)
        {
            float width = letters * Letter * font, height = (word ? 2f : 1f) * Line * font;
            float y = word ? centerY + deckHeight * 0.5f + Above : centerY - height * 0.5f;
            return new ScreenBox(centerX - width * 0.5f, y, width, height);
        }
    }

    /// <summary>The colours of the market slider; each is red, green, blue (0..1).</summary>
    public static class SliderLook
    {
        /// <summary>The parchment of the market window under the slider.</summary>
        public static readonly float[] Paper = { 0.996f, 0.878f, 0.682f };
        public static readonly float[] Track = { 0.353f, 0.227f, 0.118f };      // #5A3A1E
        // The frame of the buttons (sampled from ui_buttons).
        public static readonly float[] Outline = { 0.251f, 0.075f, 0f };          // #401300
        public static readonly float[] Ring = { 0.988f, 0.682f, 0.192f };         // #FCAE31
        public static readonly float[] RingEdge = { 0.647f, 0.243f, 0f };         // #A53E00
        // The green of the Trade button, from top to bottom.
        public static readonly float[] FillTop = { 0.792f, 0.949f, 0.145f };      // #CAF225
        public static readonly float[] FillMiddle = { 0.557f, 0.761f, 0.016f };   // #8EC204
        public static readonly float[] FillBottom = { 0.404f, 0.631f, 0.012f };   // #67A103

        public static float Contrast(float[] a, float[] b) => Readability.Contrast(a[0], a[1], a[2], b[0], b[1], b[2]);
    }

    /// <summary>Sizes and colours that decide whether a text can be read (no Unity code).</summary>
    public static class Readability
    {
        /// <summary>The smallest size of the letters on the bridge signs is worked out for this zoom.</summary>
        public const float SignTextZoom = 0.7f;
        /// <summary>The screen the smallest text size is given for.</summary>
        public const int ScreenWidth = 2688, ScreenHeight = 1242;

        /// <summary>Screen pixels of one unit of the interface canvas (1920 x 1080, match 0.5).</summary>
        public static float UiScale(int width, int height) => (float)Math.Sqrt(width / 1920.0 * (height / 1080.0));

        /// <summary>Screen pixels of one world unit at this camera zoom.</summary>
        public static float PixelsPerUnit(int width, int height, float zoom) =>
            height / (2f * SpriteSheetMath.OrthographicSize(width, height)) * zoom;

        /// <summary>The smallest font size of an interface text that is minPixels high on the screen.</summary>
        public static int MinCanvasSize(float minPixels) =>
            (int)Math.Ceiling(minPixels / UiScale(ScreenWidth, ScreenHeight) - 0.001f);

        /// <summary>The smallest font size of a world text (48 per world unit) at this zoom.</summary>
        public static float MinWorldSize(float minPixels, float zoom) =>
            minPixels * 48f / PixelsPerUnit(ScreenWidth, ScreenHeight, zoom);

        /// <summary>The distance of two lines on a sign, and the height of three such lines, in font sizes.</summary>
        public const float SignLine = 0.8f, SignBlock = 2.45f;
        /// <summary>A sign with fewer lines than three has bigger letters, up to this many times those of three lines.</summary>
        public const float SignFewLines = 1.25f;

        /// <summary>The writing field of a sign: its share of the height and the width of the board picture (the nails are at the sides).</summary>
        public const float SignFieldHeight = 0.92f, SignFieldWidth = 0.85f;
        /// <summary>The board of a sign as it is (wood), and the colour of the board that cannot be used yet (it keeps being a grey wood).</summary>
        public static readonly float[] SignBoard = { 0.98f, 0.65f, 0.22f };
        public const float SignLockedTint = 0.85f;
        /// <summary>The least contrast of the writing on a sign (web rules, normal text).</summary>
        public const float SignContrast = 4.5f;

        /// <summary>
        /// The font size of the three lines of a sign: as high as the field allows, smaller only if a line is too
        /// wide, but never under min. widthPerSize = width of the longest line at font size 1.
        /// </summary>
        public static float SignFontSize(float fieldWidth, float fieldHeight, float widthPerSize, float min, int lines = 3)
        {
            float basic = fieldHeight * 0.97f / SignBlock;
            float block = lines >= 3 ? SignBlock : Math.Max(SignLine, SignBlock - (3 - lines) * SignLine);
            float size = Math.Min(fieldHeight * 0.97f / block, basic * SignFewLines);
            if (widthPerSize > 0f) size = Math.Min(size, fieldWidth / widthPerSize);
            return Math.Max(min, size);
        }

        /// <summary>How wide the outline of a TextMeshPro letter is on the screen.</summary>
        public static float OutlinePixels(float outlineWidth, int atlasPadding, int samplingSize, float fontPixels) =>
            outlineWidth * (atlasPadding + 1) * fontPixels / samplingSize;

        /// <summary>
        /// The word "Locked" on a dark slot: white letters in a thick dark outline, set a bit apart so that the
        /// outlines do not run into each other. Colours are red, green, blue.
        /// </summary>
        public const float LockedOutlineWidth = 0.45f, LockedDilate = 0.45f, LockedSpacing = 6f;
        public const int LockedFontSize = 26;
        public static readonly float[] LockedText = { 1f, 1f, 1f };
        public static readonly float[] LockedOutline = { 0.12f, 0.06f, 0.01f };

        /// <summary>The contrast of two colours as in the web rules (1 = none, 21 = black on white).</summary>
        public static float Contrast(float r1, float g1, float b1, float r2, float g2, float b2)
        {
            double a = Luminance(r1, g1, b1), b = Luminance(r2, g2, b2);
            return (float)((Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05));
        }

        public static double Luminance(float r, float g, float b) => 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);

        static double Linear(float v) => v <= 0.03928f ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }
}
