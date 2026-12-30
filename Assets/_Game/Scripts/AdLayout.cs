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
    /// <summary>One window (units of the 1920x1080 canvas, measured from the middle of the window, y grows upwards).</summary>
    public class WindowSpec
    {
        public string Name;               // the name of the picture of the frame
        public float Width, Height;
        /// <summary>How far the paper begins from the bottom edge, the top edge and the side edges (the wooden bars).</summary>
        public float BottomInset, TopInset, SideInset;
        public float ButtonHeight, ButtonY;
        /// <summary>The buttons at the bottom: middle x and width.</summary>
        public float[][] Buttons;
        /// <summary>The lowest thing above the buttons (text, row, card).</summary>
        public float ContentBottom;
        /// <summary>The least gap between that content and the buttons, as a part of the height (the market window is tight).</summary>
        public float ContentGapShare = WindowGaps.Share;
        /// <summary>The title text of the window (0 height = the title is on a ribbon of the picture).</summary>
        public float TitleY, TitleHeight;

        public float ButtonBottom => ButtonY - ButtonHeight * 0.5f;
        public float ButtonTop => ButtonY + ButtonHeight * 0.5f;
        /// <summary>The paper ends here: under it is the bottom bar of the frame.</summary>
        public float PaperBottom => -Height * 0.5f + BottomInset;
        public float PaperTop => Height * 0.5f - TopInset;
        /// <summary>Distance, as a part of the height of the window, from the buttons to the bottom bar.</summary>
        public float GapToBar => (ButtonBottom - PaperBottom) / Height;
        /// <summary>Distance, as a part of the height of the window, from the content above to the buttons.</summary>
        public float GapToContent => (ContentBottom - ButtonTop) / Height;
        /// <summary>Distance, as a part of the height of the window, from the title to the top bar (1 if there is no title).</summary>
        public float TitleGap => TitleHeight <= 0f ? 1f : (PaperTop - (TitleY + TitleHeight * 0.5f)) / Height;
    }

    /// <summary>
    /// The one rule of the windows: the buttons at the bottom stand wholly inside the frame, at least 3 percent of the height
    /// of the window above the bottom bar and the same distance under the content above them (as everywhere), and a title keeps 3 percent from the top bar. The layouts use a little more
    /// (3.5 percent). The bars were measured on the pictures: the paper of the plain window begins 0.711 (bottom) and 0.75 (top)
    /// of the shown border from the edge, the paper of the market window 13.28 percent of its height from the bottom.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class WindowGaps
    {
        public const float Share = 0.03f, Comfort = 0.035f;
        public const float PlainInsetOfBorder = 0.711f, PlainTopOfBorder = 0.75f, ArtBottomShare = 0.1328f, ArtSideShare = 0.088f;

        public static float Gap(float windowHeight, float contentBottom, float buttonY, float buttonHeight) =>
            (contentBottom - (buttonY + buttonHeight * 0.5f)) / windowHeight;

        static float ButtonY(float height, float inset, float buttonHeight, float comfort = Comfort) => -height * 0.5f + inset + comfort * height + buttonHeight * 0.5f;

        static WindowSpec Plain(string name, float width, float height, float border, float buttonHeight, float contentBottom, float titleY, float titleHeight, params float[][] buttons)
        {
            float inset = PlainInsetOfBorder * border;
            return new WindowSpec { Name = name, Width = width, Height = height, BottomInset = inset, TopInset = PlainTopOfBorder * border, SideInset = inset, ButtonHeight = buttonHeight,
                                    ButtonY = ButtonY(height, inset, buttonHeight), ContentBottom = contentBottom, TitleY = titleY, TitleHeight = titleHeight, Buttons = buttons };
        }

        // Orders: the cards end 3.5 percent over the Close button.
        public const float CardY = -6f, CardHeight = 560f, OrdersTitleY = 345f, OrdersTitleHeight = 90f;
        public static readonly WindowSpec Orders = Plain("OrdersPanel", 1240f, 1000f, 90f, 80f, CardY - CardHeight * 0.5f, OrdersTitleY, OrdersTitleHeight, new[] { 0f, 300f });

        // Orders with no orders yet (no bridge): one sentence, so a small window that fits it, with the title, the text and the Close button.
        public const float EmptyOrdersWidth = 900f, EmptyOrdersHeight = 520f, EmptyTitleY = 125f, EmptyTitleHeight = 70f, EmptyTextY = -5f, EmptyTextWidth = 760f, EmptyTextHeight = 130f;
        public static readonly WindowSpec OrdersEmpty = Plain("OrdersPanel", EmptyOrdersWidth, EmptyOrdersHeight, 90f, 80f, EmptyTextY - EmptyTextHeight * 0.5f, EmptyTitleY, EmptyTitleHeight, new[] { 0f, 300f });

        // Market and Storage use the picture of the market window (the bar is 13.28 percent of the height).
        // The market keeps 3.1 percent from the bar and 3 percent from the slider row. The slider row is 72 high
        // (a finger), the track is 858 wide (74 percent of the paper). The preview of the trade stands in the lower part of the two panels, one line in each,
        // left and right of the wooden bar (the first line of the text on the left, what you have on the right).
        public const float MarketRowY = -222f, MarketRowHeight = 72f, MarketPreviewY = -168f, MarketPreviewHeight = 34f, MarketPreviewWidth = 520f, MarketPreviewX = 292f, MarketHandle = 72f;
        // The wooden bar between the two panels of the window picture (the middle of the window, over the whole height of the panels), half its width.
        public const float MarketDividerHalf = 10f, MarketDividerTop = 280f, MarketDividerBottom = -208f;
        public const float MarketSliderX = -60f, MarketSliderWidth = 858f, MarketMinusX = -535f, MarketPlusX = 415f, MarketMaxX = 516f, MarketMaxWidth = 110f;
        public const float StorageHintY = -221f, StorageHintHeight = 44f, ArtComfort = 0.031f;
        static WindowSpec Art(string name, float contentBottom, float contentGap, params float[][] buttons)
        {
            const float height = 1000f, width = 1410f, buttonHeight = 48f;
            float inset = ArtBottomShare * height;
            return new WindowSpec { Name = name, Width = width, Height = height, BottomInset = inset, TopInset = 0f, SideInset = ArtSideShare * width, ButtonHeight = buttonHeight,
                                    ButtonY = ButtonY(height, inset, buttonHeight, ArtComfort), ContentBottom = contentBottom, ContentGapShare = contentGap, Buttons = buttons };
        }
        public static readonly WindowSpec Market = Art("MarketPanel", MarketRowY - MarketRowHeight * 0.5f, Share, new[] { -170f, 300f }, new[] { 170f, 300f });
        public static readonly WindowSpec Storage = Art("StoragePanel", StorageHintY - StorageHintHeight * 0.5f, Share, new[] { 0f, 300f });

        // Discard (over the storage): the title, how much, the slider row (as in the market), the warning, two buttons.
        public const float DiscardWidth = 980f, DiscardHeight = 600f, DiscardTitleY = 185f, DiscardTitleHeight = 70f, DiscardAmountY = 112f, DiscardRowY = 28f, DiscardWarningY = -78f, DiscardWarningHeight = 84f;
        public const float DiscardMinusX = -372f, DiscardSliderX = -80f, DiscardSliderWidth = 480f, DiscardPlusX = 212f, DiscardAllX = 338f, DiscardAllWidth = 140f;
        public static readonly WindowSpec Discard = Plain("DiscardPanel", DiscardWidth, DiscardHeight, 80f, 80f, DiscardWarningY - DiscardWarningHeight * 0.5f, DiscardTitleY, DiscardTitleHeight, new[] { -190f, 340f }, new[] { 190f, 340f });

        // The window of a plot: the status line is the lowest content. Up to seven lines, one every 54; the last ends over the status.
        public const float PlotStatusY = -214f, PlotStatusHeight = 50f, PlotTitleY = 316f, PlotTitleHeight = 70f;
        public const float PlotRowFirst = 170f, PlotRowPitch = 54f, PlotRowHeight = 50f, PlotRows = 7f;
        public static readonly WindowSpec Plot = Plain("PlotPanel", 1100f, 880f, 80f, 80f, PlotStatusY - PlotStatusHeight * 0.5f, PlotTitleY, PlotTitleHeight, new[] { -190f, 340f }, new[] { 190f, 340f });

        // The window of the Forester's Nursery: the rows and the status of the window of a plot, three buttons (build or upgrade, send beavers, close).
        public static readonly WindowSpec Forester = Plain("ForesterPanel", 1100f, 880f, 80f, 80f, PlotStatusY - PlotStatusHeight * 0.5f, PlotTitleY, PlotTitleHeight,
            new[] { -305f, 290f }, new[] { 0f, 290f }, new[] { 305f, 290f });

        // Quests: eight rows, one every 70 units: the title line 32 high over the line of the requirements 30 high.
        // The window leaves room for the Level panel (to x = 336 and y = 170) and for the Dev buttons (down to y = 66).
        public const float QuestFirstRow = 272f, QuestRowPitch = 70f, QuestRows = 8f, QuestTitleHeight = 32f, QuestDetailHeight = 30f, QuestTitleY = 338f, QuestHeadHeight = 64f;
        public static readonly WindowSpec Quests = Plain("QuestPanel", 1200f, 920f, 80f, 70f, QuestFirstRow - (QuestRows - 1f) * QuestRowPitch - QuestDetailHeight, QuestTitleY, QuestHeadHeight, new[] { 0f, 300f });
        /// <summary>The colours of a quest that is not open yet: dark letters on a light ground (red, green, blue).</summary>
        public static readonly float[] QuestLockedInk = { 0.20f, 0.10f, 0.03f }, QuestLockedBack = { 1f, 0.94f, 0.80f };

        // The small window of a source that is not open yet: the text ends at 50 - 90.
        public static readonly WindowSpec Source = Plain("SourcePanel", 760f, 440f, 80f, 70f, -40f, 0f, 0f, new[] { 0f, 300f });

        // A building of the Great Lodge that is not ready yet: one sentence, as the window of a source.
        // The screen of the Great Lodge: all of the reference canvas, no title measured (it is checked as a rectangle).
        public static readonly WindowSpec LodgeInside = Plain("LodgeScreen", 1920f, 1080f, 0f, 130f, -300f, 0f, 0f, new[] { 0f, 300f });

        public static readonly WindowSpec Construction = Plain("ConstructionPanel", 760f, 440f, 80f, 70f, -40f, 0f, 0f, new[] { 0f, 300f });

        // The window of a trip: the row with "-", the number and "+" is the lowest content; the buttons are 100 high.
        public static readonly WindowSpec Trip = Plain("Panel", 1180f, 720f, 85f, 100f, -85f - 55f, 220f, 90f, new[] { -225f, 420f }, new[] { 225f, 420f });

        // The window of a problem with the save: the text ends at 80 - 130; the buttons are 110 high at -150 (as before).
        public static readonly WindowSpec SaveProblem = new WindowSpec
        {
            Name = "Panel", Width = 1180f, Height = 620f, BottomInset = PlainInsetOfBorder * 85f, TopInset = PlainTopOfBorder * 85f, SideInset = PlainInsetOfBorder * 85f,
            ButtonHeight = 110f, ButtonY = -150f, ContentBottom = 80f - 130f, Buttons = new[] { new[] { -235f, 440f }, new[] { 235f, 440f } }
        };

        public static readonly WindowSpec[] All = { Orders, OrdersEmpty, Market, Storage, Discard, Plot, Forester, Quests, Construction, LodgeInside, Source, Trip, SaveProblem };

        /// <summary>The window of this picture (windows with the name "Panel" differ in height).</summary>
        public static WindowSpec Find(string name, float height)
        {
            foreach (WindowSpec w in All)
                if (w.Name == name && Math.Abs(w.Height - height) < 1f) return w;
            return null;
        }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class OrderLayout
    {
        public const float PanelWidth = 1240f, PanelHeight = 1000f, CardGap = 20f, MaxCardWidth = 352f, CardsWidth = 1096f;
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
        public static ScreenBox Place(ScreenBox safe, float screenRight, float rightTaken, out float scale, float panelWidth = PanelWidth, float panelHeight = PanelHeight)
        {
            float right = Math.Min(safe.XMax, screenRight - rightTaken);
            float width = Math.Max(1f, right - safe.X);
            scale = Math.Min(1f, Math.Min(width / panelWidth, safe.Height / panelHeight));
            float w = panelWidth * scale, h = panelHeight * scale;
            var middle = new ScreenBox(-w * 0.5f, -h * 0.5f, w, h);
            return middle.MovedInto(new ScreenBox(safe.X, safe.Y, width, safe.Height));
        }
    }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
    /// <summary>Development tools only: is the panel folded away (remembered between runs; open at first).</summary>
    public static class DevFold
    {
        public const string Key = "dev.panelFolded";
        /// <summary>The panel is this wide with the room beside it (canvas units).</summary>
        public const float Width = 320f;

        public static bool IsOpen(int stored) => stored != 1;
        public static int Toggle(int stored) => IsOpen(stored) ? 1 : 0;
        /// <summary>The room beside the panel (canvas units); the panel is Room narrower than the width it takes.</summary>
        public const float Room = 20f;
        public static float Taken(int stored) => IsOpen(stored) ? Width : 0f;
        /// <summary>The width the panel takes when it is panelWidth wide (the panel has two or more columns).</summary>
        public static float Taken(int stored, float width) => IsOpen(stored) ? width : 0f;
    }
#endif
}
