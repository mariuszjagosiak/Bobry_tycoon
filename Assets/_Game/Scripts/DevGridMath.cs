#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System;

namespace BeaverTown
{
    /// <summary>
    /// The numbering of the dev grid (no Unity code). The lines lie at whole multiples of the cell, so the main
    /// lines have round coordinates. Columns are letters from the left, rows numbers from the top.
    /// </summary>
    public static class DevGridMath
    {
        /// <summary>The box a line of this thickness covers: along the line from..to, across it at +- thick / 2.</summary>
        public static ScreenBox LineBox(float at, float from, float to, float thick, bool vertical) =>
            vertical ? new ScreenBox(at - thick * 0.5f, from, thick, to - from) : new ScreenBox(from, at - thick * 0.5f, to - from, thick);

        /// <summary>Touching along an edge is not crossing: a line must enter the box by more than this (world units, a hundredth of a pixel).</summary>
        public const float Touch = 0.0005f;

        /// <summary>The one rule of the cutting and the counting: the line box enters the box avoid by more than Touch on both axes.</summary>
        public static bool Crosses(ScreenBox line, ScreenBox avoid) =>
            line.X < avoid.XMax - Touch && avoid.X < line.XMax - Touch && line.Y < avoid.YMax - Touch && avoid.Y < line.YMax - Touch;

        /// <summary>
        /// The pieces of a line (from..to along it) that do not cross the box avoid, as pairs (from, to). The thickness of the line counts
        /// (a thick line that enters the box at its edge is cut too), a line that only touches the edge is not cut. The cutting and the counting use Crosses.
        /// </summary>
        public static System.Collections.Generic.List<float[]> Pieces(float at, float from, float to, float thick, bool vertical, ScreenBox? avoid)
        {
            var pieces = new System.Collections.Generic.List<float[]>();
            if (avoid.HasValue && Crosses(LineBox(at, from, to, thick, vertical), avoid.Value))
            {
                ScreenBox a = avoid.Value;
                float cut0 = vertical ? a.Y : a.X, cut1 = vertical ? a.YMax : a.XMax;
                if (cut0 > from) pieces.Add(new[] { from, cut0 });
                if (cut1 < to) pieces.Add(new[] { cut1, to });
                return pieces;
            }
            pieces.Add(new[] { from, to });
            return pieces;
        }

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
