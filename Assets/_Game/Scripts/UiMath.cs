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
