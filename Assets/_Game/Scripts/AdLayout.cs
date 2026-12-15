using System;

namespace BeaverTown
{
    /// <summary>
    /// Where an ad button and the text under it stand, so that the text stays inside the wooden frame
    /// (no Unity code). Canvas units; boxes are counted from the middle of the card or window, y grows upwards.
    /// </summary>
    public static class AdLayout
    {
        /// <summary>The free room between the wood and a text.</summary>
        public const float Margin = 8f;
        /// <summary>How thick the wood looks: on an order card and on a window.</summary>
        public const float CardFrame = 28f, WindowFrame = 62f;

        public const float CardHeight = 560f, CardButtonY = -100f, CardButtonHeight = 90f;
        public const int CardNoteSize = 24;

        public const float WindowWidth = 1180f, WindowHeight = 720f;
        /// <summary>The buttons of a window with an ad stand higher than usual: the text goes under them.</summary>
        public const float WindowButtonX = -225f, WindowButtonY = -165f, WindowButtonHeight = 110f, WindowNoteWidth = 460f;
        public const int WindowNoteSize = 28;

        static ScreenBox Centred(float x, float y, float width, float height) =>
            new ScreenBox(x - width * 0.5f, y - height * 0.5f, width, height);

        /// <summary>The part of a card inside the frame and the margin.</summary>
        public static ScreenBox CardInner(float cardWidth) =>
            Centred(0f, 0f, cardWidth - 2f * (CardFrame + Margin), CardHeight - 2f * (CardFrame + Margin));

        public static ScreenBox CardNote(float cardWidth)
        {
            ScreenBox inner = CardInner(cardWidth);
            float top = CardButtonY - CardButtonHeight * 0.5f - 3f;
            return new ScreenBox(inner.X, inner.Y, inner.Width, top - inner.Y);
        }

        public static ScreenBox WindowInner =>
            Centred(0f, 0f, WindowWidth - 2f * (WindowFrame + Margin), WindowHeight - 2f * (WindowFrame + Margin));

        public static ScreenBox WindowNote
        {
            get
            {
                float top = WindowButtonY - WindowButtonHeight * 0.5f - 4f, bottom = WindowInner.Y;
                return new ScreenBox(WindowButtonX - WindowNoteWidth * 0.5f, bottom, WindowNoteWidth, top - bottom);
            }
        }

        /// <summary>The number of lines of a text wrapped between words; 0 if a word is wider than the box.</summary>
        public static int Lines(string text, float width, float fontSize)
        {
            int room = (int)Math.Floor(width / (WorldLabel.Letter * fontSize));
            int lines = 1, used = 0;
            foreach (string word in text.Split(' '))
            {
                if (word.Length > room) return 0;
                if (used == 0) used = word.Length;
                else if (used + 1 + word.Length <= room) used += 1 + word.Length;
                else
                {
                    lines++;
                    used = word.Length;
                }
            }
            return lines;
        }

        /// <summary>The largest font size from max down to min at which the text fits the box; 0 if none does.</summary>
        public static int FitSize(string text, ScreenBox box, int max, int min)
        {
            for (int size = max; size >= min; size--)
            {
                int lines = Lines(text, box.Width, size);
                if (lines > 0 && lines * WorldLabel.Line * size <= box.Height) return size;
            }
            return 0;
        }
    }

    /// <summary>The size of the order window and where it stands, beside the panel of the development tools.</summary>
    /// <summary>
    /// The place of the Close button of the windows (units of the 1920x1080 canvas, from the middle of the window) and the
    /// lowest thing above it. The gap between them is at least 3 percent of the height of the window (tested).
    /// </summary>
    public static class WindowGaps
    {
        public const float CardY = -20f, CardHeight = 560f;
        public const float OrdersHeight = 920f, OrdersCloseY = -368f, OrdersCloseHeight = 80f;
        public const float MarketHeight = 940f, MarketPreviewBottom = -270f, MarketButtonsY = -345f, MarketButtonsHeight = 84f;
        public const float StorageHeight = 940f, StorageHintBottom = -227f, StorageCloseY = -309f, StorageCloseHeight = 84f;
        public const float PlotHeight = 880f, PlotStatusBottom = -290f, PlotButtonsY = -365f, PlotButtonsHeight = 90f;
        public const float QuestHeight = 1000f, QuestListBottom = -350f, QuestCloseY = -430f, QuestCloseHeight = 80f;
        public const float LodgeHeight = 940f, LodgeListBottom = -233f, LodgeCloseY = -375f, LodgeCloseHeight = 84f;

        public static float Gap(float windowHeight, float contentBottom, float buttonY, float buttonHeight) =>
            (contentBottom - (buttonY + buttonHeight * 0.5f)) / windowHeight;
    }

    public static class OrderLayout
    {
        public const float PanelWidth = 1240f, PanelHeight = 920f, CardGap = 20f, MaxCardWidth = 352f, CardsWidth = 1096f;
        /// <summary>The line "New order in" starts at this height on every card.</summary>
        public const float WaitTop = 70f, WaitHeight = 110f;

        /// <summary>Canvas units at the right edge taken by the development panel (0 in a released game).</summary>
        public static float RightTaken;

        public static float CardWidth(int count) => Math.Min(MaxCardWidth, (CardsWidth - (count - 1) * CardGap) / count);

        /// <summary>The middle of card i (counted from the middle of the window): equal gaps, the row centred.</summary>
        public static float CardX(int i, int count) => (i - (count - 1) * 0.5f) * (CardWidth(count) + CardGap);

        /// <summary>
        /// safe = the safe part of the screen in canvas units, counted from the middle of the screen. The window
        /// stays in the middle if it fits left of the taken strip, else it moves left, else it gets smaller.
        /// </summary>
        public static ScreenBox Place(ScreenBox safe, float screenRight, float rightTaken, out float scale)
        {
            float right = Math.Min(safe.XMax, screenRight - rightTaken);
            float width = Math.Max(1f, right - safe.X);
            scale = Math.Min(1f, Math.Min(width / PanelWidth, safe.Height / PanelHeight));
            float w = PanelWidth * scale, h = PanelHeight * scale;
            var middle = new ScreenBox(-w * 0.5f, -h * 0.5f, w, h);
            return middle.MovedInto(new ScreenBox(safe.X, safe.Y, width, safe.Height));
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>Development tools only: is the panel folded away (remembered between runs; open at first).</summary>
    public static class DevFold
    {
        public const string Key = "dev.panelFolded";
        /// <summary>The panel is this wide with the room beside it (canvas units).</summary>
        public const float Width = 320f;

        public static bool IsOpen(int stored) => stored != 1;
        public static int Toggle(int stored) => IsOpen(stored) ? 1 : 0;
        public static float Taken(int stored) => IsOpen(stored) ? Width : 0f;
    }
#endif
}
