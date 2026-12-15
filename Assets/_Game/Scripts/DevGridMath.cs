#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;

namespace BeaverTown
{
    /// <summary>
    /// The numbering of the dev grid (no Unity code). The lines lie at whole multiples of the cell, so the main
    /// lines have round coordinates. Columns are letters from the left, rows numbers from the top.
    /// </summary>
    public static class DevGridMath
    {
        /// <summary>The line at or left of (under) this coordinate.</summary>
        public static int First(float min, float cell) => (int)Math.Floor(min / cell + 1e-4f);

        /// <summary>The line at or right of (over) this coordinate.</summary>
        public static int Last(float max, float cell) => (int)Math.Ceiling(max / cell - 1e-4f);

        /// <summary>One character of a label, a line of it, in world units at scale 1 (16 point letters, 48 pixels to a unit).</summary>
        public const float CharUnits = 11f / 48f, LineUnits = 22f / 48f;

        /// <summary>How much the labels are enlarged when the camera is far out (1 = as usual, 2 at most).</summary>
        public static float LabelScale(float zoom) => Math.Max(1f, Math.Min(1.5f, 0.3f / Math.Max(0.05f, zoom)));

        public static float LabelWidth(int chars, float scale) => (chars * CharUnits + 8f / 48f) * scale;

        public static float LabelHeight(float scale) => LineUnits * scale;

        public static bool Major(int line, int every) => every > 0 && line % every == 0;

        /// <summary>A, B .. Z, AA, AB ..</summary>
        public static string Column(int index)
        {
            string name = "";
            for (int i = Math.Max(0, index); i >= 0; i = i / 26 - 1) name = (char)('A' + i % 26) + name;
            return name;
        }

        public static string Cell(int column, int row) => Column(column) + (row + 1);
    }
}
#endif
