using System;

namespace BeaverTown
{
    /// <summary>One cell of a sprite sheet in pixels. y = 0 is the bottom of the picture (as in Unity).</summary>
    public struct SheetCell
    {
        public int X, Y, Width, Height;
    }

    /// <summary>Cutting and sizing of the sprite sheets (no Unity code, testable outside Unity).</summary>
    public static class SpriteSheetMath
    {
        public const int BeaverCells = 6;
        /// <summary>The cell with the standing pose: its feet line and height are used for the whole sheet.</summary>
        public const int StandCell = 1;
        /// <summary>Height of the standing beaver in world units (the old pixel beaver: 47 of 48 pixels).</summary>
        public const double BeaverHeight = 47.0 / 48.0;

        // The old pixel art screen: the camera keeps showing the same area without the Pixel Perfect Camera.
        const int ReferenceWidth = 480;
        const int ReferenceHeight = 270;
        const int PixelsPerUnit = 48;

        /// <summary>Cell number index (0 = left) of a sheet with count equal cells in one row.</summary>
        public static SheetCell Cell(int textureWidth, int textureHeight, int index, int count)
        {
            if (count < 1 || index < 0 || index >= count) throw new ArgumentOutOfRangeException("index");
            int width = textureWidth / count;
            return new SheetCell { X = index * width, Y = 0, Width = width, Height = textureHeight };
        }

        /// <summary>
        /// The lowest and highest visible rows of a cell, counted from the bottom of the cell (top is the row
        /// ABOVE the highest one, so top - bottom = height). alpha has one value per pixel, the bottom row first.
        /// False if the cell is empty.
        /// </summary>
        public static bool TryMeasure(byte[] alpha, int textureWidth, SheetCell cell, int threshold, out int bottom, out int top)
        {
            bottom = -1;
            top = -1;
            for (int y = 0; y < cell.Height; y++)
            {
                int row = (cell.Y + y) * textureWidth + cell.X;
                for (int x = 0; x < cell.Width; x++)
                {
                    if (alpha[row + x] <= threshold) continue;
                    if (bottom < 0) bottom = y;
                    top = y + 1;
                    break;
                }
            }
            return bottom >= 0;
        }

        /// <summary>The sprite pivot (0..1 of the cell height) that puts the object's position on the feet line.</summary>
        public static float PivotY(int feetRow, int cellHeight)
        {
            return cellHeight <= 0 ? 0f : (float)feetRow / cellHeight;
        }

        /// <summary>How many picture pixels make one world unit, so that the standing pose gets this height.</summary>
        public static float PixelsPerUnitFor(int standBottom, int standTop, double heightInUnits)
        {
            return standTop <= standBottom || heightInUnits <= 0.0 ? 100f : (float)((standTop - standBottom) / heightInUnits);
        }

        /// <summary>
        /// Half of the visible height in world units for this screen: the same view as the Pixel Perfect Camera
        /// had (whole-number zoom of 480x270 at 48 pixels per unit), so everything keeps its size.
        /// </summary>
        public static float OrthographicSize(int screenWidth, int screenHeight)
        {
            int zoom = Math.Max(1, Math.Min(screenWidth / ReferenceWidth, screenHeight / ReferenceHeight));
            return Math.Max(1, screenHeight) / (2f * PixelsPerUnit * zoom);
        }
    }
}
