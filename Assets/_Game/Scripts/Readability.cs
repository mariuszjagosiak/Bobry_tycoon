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

    /// <summary>The text of a sign: a name that is longer than a line takes two, split between words.</summary>
    public static class SignText
    {
        public const int MaxLine = 9;

        /// <summary>Text that wraps never leaves its last word alone: the last two words (and a number before them) are kept together.</summary>
        public static string NoWidow(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string[] words = text.Split(' ');
            if (words.Length < 3) return text;
            int from = words.Length - 2;
            if (from > 0 && words[from].Length > 0 && char.IsDigit(words[from][0])) from--; // "level 1 bridge" together
            return string.Join(" ", words, 0, from) + " <nobr>" + string.Join(" ", words, from, words.Length - from) + "</nobr>";
        }

        /// <summary>The second line of a source sign: what is dug, but only if the name does not say it already and has room (one line).</summary>
        public static string WithAbout(string name, string about)
        {
            if (string.IsNullOrEmpty(about) || name.Contains("\n")) return name;
            return name.IndexOf(about, StringComparison.OrdinalIgnoreCase) >= 0 ? name : name + "\n" + about;
        }

        /// <summary>"Forester's Lodge" becomes "Forester's\nLodge": a line longer than MaxLine is split between words, so that the longer part is the shortest.</summary>
        public static string Wrap(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length <= MaxLine) continue;
                int best = -1, longest = int.MaxValue;
                for (int at = line.IndexOf(' '); at >= 0; at = line.IndexOf(' ', at + 1))
                {
                    int worst = Math.Max(at, line.Length - at - 1);
                    if (worst <= longest) { longest = worst; best = at; }
                }
                if (best > 0) lines[i] = line.Substring(0, best) + "\n" + line.Substring(best + 1);
            }
            return string.Join("\n", lines);
        }
    }

    /// <summary>
    /// When the windows of the screen are measured (no Unity code): at once in every one of the first frames after a window opens,
    /// then every Interval seconds. Nothing is measured while no window is open.
    /// </summary>
    public sealed class WindowWatch
    {
        public const int QuickFrames = 15;
        public const float Interval = 0.2f;
        int quick;
        float next;
        bool wasOpen;

        /// <summary>True when the windows must be measured in this frame.</summary>
        public bool Scan(bool windowOpen, float now)
        {
            if (!windowOpen) { wasOpen = false; quick = 0; return false; }
            if (!wasOpen) { wasOpen = true; quick = QuickFrames; }
            if (quick > 0) { quick--; next = now + Interval; return true; }
            if (now < next) return false;
            next = now + Interval;
            return true;
        }
    }

    /// <summary>The paper of the windows (the pictures ui_window and ui_window_plain) is fully opaque: nothing of the map shows through it.</summary>
    public static class WindowPaper
    {
        /// <summary>From this alpha up a pixel of the picture is paper.</summary>
        public const byte Paper = 200;
        public static bool Is(string pictureName) => pictureName == "ui_window" || pictureName == "ui_window_plain";
        public static byte Alpha(byte alpha) => alpha >= Paper ? (byte)255 : alpha;

        // The seam of the top and the bottom bar of ui_window_plain: the bar is 15 to 20 percent darker in the 180 pixels of each end (the part that the
        // window never stretches) than right beside them, where the stretched middle begins. Measured on the picture, rows 70..125 from each edge.
        public const int PlainBorder = 180, BarFrom = 70, BarTo = 125, SeamLook = 40, SeamRamp = 260;
        public static bool HasSeam(string pictureName) => pictureName == "ui_window_plain";

        /// <summary>The gain for the first pixels of the stretched middle: as dark as the end beside it (never lighter).</summary>
        public static float SeamGain(float endLuminance, float middleLuminance) =>
            middleLuminance <= 0f ? 1f : Math.Max(0.5f, Math.Min(1f, endLuminance / middleLuminance));

        /// <summary>The gain at this distance (pixels) from the border: the seam gain at 0, growing to 1 over SeamRamp pixels.</summary>
        public static float GainAt(float seamGain, int distance) =>
            distance >= SeamRamp ? 1f : seamGain + (1f - seamGain) * Math.Max(0, distance) / SeamRamp;
    }

    /// <summary>Which texts of the map lie under a window (screen boxes): only these are hidden.</summary>
    public static class TextCover
    {
        /// <summary>
        /// A sign loses its writing when a window covers more than this part of it: that is, as soon as it covers any of it, so that a window
        /// never cuts the letters (they are all seen or all hidden). The number is also the mark of a sign (a name has 0).
        /// </summary>
        public const float SignShare = 0.001f;

        /// <summary>A text draws only when its object is active, its component is on, its letters are not clear, and nothing hides it.</summary>
        public static bool Draws(bool objectActive, bool componentOn, float alpha, bool hiddenByForce) => objectActive && componentOn && alpha > 0f && !hiddenByForce;

        /// <summary>The part of the text box (0..1) that the window box covers.</summary>
        public static float Covered(ScreenBox text, ScreenBox window)
        {
            float w = Math.Min(text.XMax, window.XMax) - Math.Max(text.X, window.X);
            float h = Math.Min(text.YMax, window.YMax) - Math.Max(text.Y, window.Y);
            if (w <= 0f || h <= 0f || text.Width <= 0f || text.Height <= 0f) return 0f;
            return w * h / (text.Width * text.Height);
        }

        /// <summary>The window box made bigger by the soft edges and the bar of the frame (margin on every side).</summary>
        public static ScreenBox WithEdge(ScreenBox window, float margin) =>
            new ScreenBox(window.X - margin, window.Y - margin, window.Width + 2f * margin, window.Height + 2f * margin);

        /// <summary>
        /// A text of the map (a name) is hidden by any window that touches it; a sign (share = SignShare) only by a window that covers
        /// more than that part of it, else it stays (the window is drawn over it).
        /// </summary>
        public static bool Hidden(ScreenBox text, System.Collections.Generic.IList<ScreenBox> windows, float share = 0f)
        {
            if (windows == null) return false;
            for (int i = 0; i < windows.Count; i++)
            {
                if (!text.Overlaps(windows[i])) continue;
                if (share <= 0f || Covered(text, windows[i]) > share) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Where the padlock of a locked sign hangs (no Unity code): on the top edge of the board, wholly above the writing field and the nails,
    /// so that it never touches a letter. Boxes in the space of the sign: x from the middle, y from the foot of the post, in sign heights.
    /// </summary>
    public static class SignLock
    {
        /// <summary>The middle of the writing field, and the height of the board, as a part of the height of the sign picture.</summary>
        public const float FieldMiddle = 0.651f, BoardHeight = 475f / 1100f;
        /// <summary>The padlock: its height as a part of the sign, and its width as a part of its height (the picture is 64 x 76).</summary>
        public const float Height = 0.24f, Aspect = 64f / 76f;
        /// <summary>The signs of the places that are not open yet (Great Willow Dam, Hedgehog House) are this much bigger, round the middle of the board.</summary>
        public const float ComingSoonGrow = 1.15f;

        public static ScreenBox Field(float signWidth, float signHeight)
        {
            float w = signWidth * Readability.SignFieldWidth * 1220f / 1230f, h = signHeight * Readability.SignFieldHeight * BoardHeight;
            return new ScreenBox(-w * 0.5f, signHeight * FieldMiddle - h * 0.5f, w, h);
        }

        /// <summary>The board of a sign (without the post) inside the box of its whole picture.</summary>
        public static ScreenBox Board(ScreenBox picture) =>
            new ScreenBox(picture.X, picture.Y + picture.Height * (FieldMiddle - BoardHeight * 0.5f), picture.Width, picture.Height * BoardHeight);

        public static ScreenBox Box(float signWidth, float signHeight)
        {
            float h = signHeight * Height, w = h * Aspect;
            float bottom = signHeight * (FieldMiddle + BoardHeight * 0.5f); // the top edge of the board
            return new ScreenBox(-w * 0.5f, bottom, w, h);
        }
    }

    /// <summary>The buttons of the HUD, from the top of the column at the left edge to its bottom: they are hidden while a window is open.</summary>
    public static class HudButtons
    {
        public static readonly string[] Names = { "OrdersButton", "MarketButton", "StorageButton", "QuestsButton" };
        public static bool Is(string name) => Array.IndexOf(Names, name) >= 0;
        public static bool Visible(bool windowOpen) => !windowOpen;
    }

    /// <summary>Where the list of trips stands so that all of it can be read.</summary>
    public static class ListPlacement
    {
        /// <summary>
        /// As above, and the list does not cover the boxes in avoid (the doors and the names of the buildings): over them, beside
        /// them, or at the side of the tree, whichever is free first. If nothing is free the usual place is kept.
        /// </summary>
        public static ScreenBox Place(ScreenBox above, ScreenBox side, ScreenBox safe, ScreenBox panel, System.Collections.Generic.IList<ScreenBox> avoid)
        {
            if (avoid == null || avoid.Count == 0) return Place(above, side, safe, panel);
            bool Free(ScreenBox b)
            {
                if (!b.Inside(safe) || b.Overlaps(panel)) return false;
                for (int i = 0; i < avoid.Count; i++) if (b.Overlaps(avoid[i])) return false;
                return true;
            }
            var tries = new System.Collections.Generic.List<ScreenBox> { above };
            foreach (ScreenBox a in avoid)
            {
                if (!above.Overlaps(a)) continue;
                tries.Add(new ScreenBox(above.X, a.YMax + 2f, above.Width, above.Height));
                tries.Add(new ScreenBox(a.XMax + 2f, above.Y, above.Width, above.Height));
                tries.Add(new ScreenBox(a.X - above.Width - 2f, above.Y, above.Width, above.Height));
            }
            tries.Add(side.MovedInto(safe));
            foreach (ScreenBox b in tries) if (Free(b)) return b;
            return Place(above, side, safe, panel);
        }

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
        public const float FogOutlineWidth = 0.12f;
        public const float SignLine = 0.9f, SignBlock = 2.75f;
        /// <summary>A sign with fewer lines than three has bigger letters, up to this many times those of three lines.</summary>
        public const float SignFewLines = 1.5f;

        /// <summary>The writing field of a sign: its share of the height and the width of the board picture (the nails are at the sides).</summary>
        public const float SignFieldHeight = 0.92f, SignFieldWidth = 0.76f;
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
            float block = Math.Max(1, lines) * SignLine + (SignBlock - 3f * SignLine); // the line spacing stays 0.9
            float size = lines >= 3 ? fieldHeight * 0.97f / block : Math.Min(fieldHeight * 0.97f / block, basic * SignFewLines);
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
        /// <summary>The names and amounts on the slots of the Market and the Storage are never pale, locked or not.</summary>
        public const float TileNameAlpha = 1f;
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
