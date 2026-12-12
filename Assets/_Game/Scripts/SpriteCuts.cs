using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>
    /// Cutting pictures by their transparency (no Unity code). alpha has one value per pixel, row by row,
    /// the bottom row first (as Unity reads textures).
    /// </summary>
    public static class SpriteCuts
    {
        static bool ColumnUsed(byte[] alpha, int width, int height, int x, int threshold)
        {
            for (int y = 0; y < height; y++)
            {
                if (alpha[y * width + x] > threshold) return true;
            }
            return false;
        }

        /// <summary>The box of the visible pixels between the columns x0 (included) and x1 (excluded).</summary>
        public static bool TryBox(byte[] alpha, int width, int height, int x0, int x1, int threshold, out PixelBox box)
        {
            int minX = x1, maxX = -1, minY = height, maxY = -1;
            for (int y = 0; y < height; y++)
            {
                for (int x = Math.Max(0, x0); x < Math.Min(width, x1); x++)
                {
                    if (alpha[y * width + x] <= threshold) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    maxY = y;
                }
            }
            box = maxX < 0 ? default : new PixelBox { X = minX, Y = minY, Width = maxX - minX + 1, Height = maxY - minY + 1 };
            return maxX >= 0;
        }

        /// <summary>
        /// One box for all cells of a sheet of equal cells (measured inside a cell): every frame is cut the same way,
        /// so the figure does not jump between them.
        /// </summary>
        public static bool TryCommonBox(byte[] alpha, int width, int height, int count, int threshold, out PixelBox common)
        {
            common = default;
            int cell = width / Math.Max(1, count);
            int minX = int.MaxValue, minY = int.MaxValue, maxX = 0, maxY = 0;
            for (int i = 0; i < count; i++)
            {
                if (!TryBox(alpha, width, height, i * cell, (i + 1) * cell, threshold, out PixelBox box)) continue;
                minX = Math.Min(minX, box.X - i * cell);
                maxX = Math.Max(maxX, box.X - i * cell + box.Width);
                minY = Math.Min(minY, box.Y);
                maxY = Math.Max(maxY, box.Y + box.Height);
            }
            if (maxX <= 0) return false;
            common = new PixelBox { X = minX, Y = minY, Width = maxX - minX, Height = maxY - minY };
            return true;
        }

        /// <summary>
        /// The count+1 borders of a sheet of equal parts. A border that runs through a figure moves to the nearest
        /// empty column (at most snap pixels), so no part of the neighbour is cut in.
        /// </summary>
        public static int[] Borders(byte[] alpha, int width, int height, int count, int threshold, int snap)
        {
            var borders = new int[count + 1];
            borders[count] = width;
            for (int i = 1; i < count; i++)
            {
                int x = i * width / count;
                borders[i] = x;
                for (int d = 0; d <= snap; d++)
                {
                    if (x - d > 0 && !ColumnUsed(alpha, width, height, x - d, threshold)) { borders[i] = x - d; break; }
                    if (x + d < width && !ColumnUsed(alpha, width, height, x + d, threshold)) { borders[i] = x + d; break; }
                }
            }
            return borders;
        }

        /// <summary>The boxes of the figures that are separated by empty columns, left to right; thinner specks are left out.</summary>
        public static List<PixelBox> Figures(byte[] alpha, int width, int height, int threshold, int minWidth)
        {
            var boxes = new List<PixelBox>();
            int start = -1;
            for (int x = 0; x <= width; x++)
            {
                bool used = x < width && ColumnUsed(alpha, width, height, x, threshold);
                if (used && start < 0) start = x;
                if (used || start < 0) continue;
                if (x - start >= minWidth && TryBox(alpha, width, height, start, x, threshold, out PixelBox box)) boxes.Add(box);
                start = -1;
            }
            return boxes;
        }

        /// <summary>The middle of the foot of a tree: the average middle of the lowest rows (a part of the box height).</summary>
        public static float BaseX(byte[] alpha, int width, PixelBox box, int threshold, float part)
        {
            int rows = Math.Max(1, (int)(box.Height * part));
            double sum = 0;
            int counted = 0;
            for (int y = box.Y; y < box.Y + rows; y++)
            {
                int first = -1, last = -1;
                for (int x = box.X; x < box.X + box.Width; x++)
                {
                    if (alpha[y * width + x] <= threshold) continue;
                    if (first < 0) first = x;
                    last = x;
                }
                if (first < 0) continue;
                sum += (first + last + 1) * 0.5;
                counted++;
            }
            return counted == 0 ? box.X + box.Width * 0.5f : (float)(sum / counted);
        }
    }
}
