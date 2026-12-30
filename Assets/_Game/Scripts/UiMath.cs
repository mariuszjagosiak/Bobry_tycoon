using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>The size of a text that must stay inside a box (no Unity code).</summary>
    public static class TextFit
    {
        /// <summary>
        /// The text is width x height at font size size. Returns the font size at which it fills the box as much
        /// as it can without leaving it, but not outside min..max.
        /// </summary>
        public static float Size(float size, float width, float height, float boxWidth, float boxHeight, float min, float max)
        {
            if (width <= 0f || height <= 0f) return max;
            float fit = size * Math.Min(boxWidth / width, boxHeight / height);
            return Math.Max(min, Math.Min(max, fit));
        }
    }

    /// <summary>
    /// The level panel at the top left (canvas units of 1920x1080, y down from its top, no Unity code). The paper inside the wooden frame begins PaperSide from the left, the right
    /// and the bottom edge and PaperTop from the top (measured on the picture, as in WindowGaps); the letters and the bar keep about 12 from it on every side.
    /// </summary>
    public static class LevelPanel
    {
        public const float Width = 356f, Height = 180f, Margin = 16f, Border = 36f;
        public const float PaperSide = 0.711f * Border, PaperTop = 0.75f * Border;
        public const float BarWidth = 280f, BarHeight = BarWidth * 308f / 2058f, BarX = (Width - BarWidth) * 0.5f, BarY = 71f;
        /// <summary>The boxes of the texts (the letters begin about 2 further right, 10 and 8 further down).</summary>
        public const float TextX = 36f, TextWidth = Width - 2f * TextX, LevelY = 29f, LevelHeight = 40f, SlotsY = 118f, SlotsHeight = 30f;
        /// <summary>The space between the letters and the paper edge: at least, and at most where it should look even.</summary>
        public const float MinGap = 8f, MaxGap = 17f;
    }

    /// <summary>The column of the HUD buttons at the left edge, under the level panel (canvas units of 1920x1080, no Unity code).</summary>
    public static class HudColumn
    {
        /// <summary>The top of button index (0 = the highest), measured down from the top of the safe area. panelBottom: where the level panel ends.</summary>
        public static float Top(int index, float panelBottom, float height, float gap) => panelBottom + gap + index * (height + gap);

        /// <summary>The bottom of the whole column, measured down from the top of the safe area.</summary>
        public static float Bottom(int count, float panelBottom, float height, float gap) => count <= 0 ? panelBottom : Top(count - 1, panelBottom, height, gap) + height;
    }

    /// <summary>One item of the resource counter: its row and the position of its middle.</summary>
    public struct RowPlace
    {
        public int Row;
        public float X;
    }

    public static class HudRows
    {
        /// <summary>Puts items of these widths side by side, centred around 0; a full row goes on below.</summary>
        public static RowPlace[] Layout(IList<float> widths, float maxWidth, float gap)
        {
            var places = new RowPlace[widths.Count];
            int start = 0, row = 0;
            while (start < widths.Count)
            {
                float total = widths[start];
                int end = start + 1;
                while (end < widths.Count && total + gap + widths[end] <= maxWidth) total += gap + widths[end++];

                float left = -total * 0.5f;
                for (int i = start; i < end; i++)
                {
                    places[i] = new RowPlace { Row = row, X = left + widths[i] * 0.5f };
                    left += widths[i] + gap;
                }
                start = end;
                row++;
            }
            return places;
        }
    }
}
