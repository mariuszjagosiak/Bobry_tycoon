#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System;
using System.Collections.Generic;
using System.Globalization;

namespace BeaverTown
{
    /// <summary>The rules of the development checks (no Unity code). Each returns null when all is well.</summary>
    public static class DevChecks
    {
        static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        static bool InWater(float x, float leftBank, float rightBank, float tolerance) => x > leftBank + tolerance && x < rightBank - tolerance;

        /// <summary>An animal may appear, fade or vanish only where the camera does not see it.</summary>
        public static string AnimalInView(ScreenBox picture, ScreenBox screen, string what) =>
            picture.Width > 0f && picture.Overlaps(screen) ? "animal " + what + " inside the view" : null;

        /// <summary>a) An animal: on the bridge its feet are on the deck or ramp, elsewhere not in the water.</summary>
        public static string AnimalFeet(float x, float y, float bridgeLeft, float bridgeRight, float surfaceY, bool pictureUnder,
                                        float leftBank, float rightBank, float tolerance)
        {
            bool water = InWater(x, leftBank, rightBank, 0f);
            if (x >= bridgeLeft && x <= bridgeRight)
            {
                if (y > surfaceY + tolerance) return "in the air, " + F(y - surfaceY) + " above the deck";
                if (y < surfaceY - tolerance) return (water ? "in the water, " : "under the deck, ") + F(surfaceY - y) + " below the deck";
                return water && !pictureUnder ? "in the air, no bridge picture under its feet" : null;
            }
            return water ? "in the water, off the bridge" : null;
        }

        /// <summary>b) A beaver that walks or builds: its feet are on land.</summary>
        public static string BeaverFeet(float x, float leftBank, float rightBank, float tolerance)
        {
            return InWater(x, leftBank, rightBank, tolerance) ? "feet in the water" : null;
        }

        /// <summary>c) Feet (or the visible height) that move between two pictures of the same direction.</summary>
        public static string FrameJump(float feetBefore, float feetNow, float heightBefore, float heightNow,
                                       float feetThreshold, float heightThreshold)
        {
            float feet = feetNow - feetBefore, height = heightNow - heightBefore;
            if (Math.Abs(feet) > feetThreshold) return "feet jump by " + F(feet);
            if (heightThreshold > 0f && Math.Abs(height) > heightThreshold) return "height changes by " + F(height);
            return null;
        }

        /// <summary>d) A bridge: level, and reaching equally far onto both banks.</summary>
        public static string Bridge(float left, float right, float leftBank, float rightBank, float tiltDegrees,
                                    float unevenThreshold, float tiltThreshold)
        {
            float onLeft = leftBank - left, onRight = right - rightBank;
            float tilt = tiltDegrees > 180f ? tiltDegrees - 360f : tiltDegrees;
            if (Math.Abs(tilt) > tiltThreshold) return "not level, tilted " + F(tilt) + " degrees";
            if (onLeft < 0f || onRight < 0f) return "does not reach a bank (left " + F(onLeft) + ", right " + F(onRight) + ")";
            if (Math.Abs(onLeft - onRight) > unevenThreshold) return "uneven on the banks (left " + F(onLeft) + ", right " + F(onRight) + ")";
            return null;
        }

        /// <summary>d) A bridge on the screen under the resource counter or the level panel.</summary>
        public static string Covers(ScreenBox bridge, ScreenBox counter, ScreenBox panel)
        {
            if (bridge.Overlaps(counter)) return "covers the resource counter";
            return bridge.Overlaps(panel) ? "covers the level panel" : null;
        }

        /// <summary>e) A tree of the forest: the trunk away from the water.</summary>
        public static string Trunk(float trunkX, float leftBank, float margin)
        {
            float gap = leftBank - trunkX;
            return gap < margin - 0.02f ? "trunk " + F(gap) + " from the water, less than " + F(margin) : null;
        }

        /// <summary>e) A tree over the house by more than the allowed part in both directions.</summary>
        public static string TreeOnHouse(ScreenBox tree, ScreenBox house, float allowed)
        {
            float w = Math.Min(tree.XMax, house.XMax) - Math.Max(tree.X, house.X);
            float h = Math.Min(tree.YMax, house.YMax) - Math.Max(tree.Y, house.Y);
            return w > allowed && h > allowed ? "tree over the house by " + F(w) + " x " + F(h) : null;
        }

        /// <summary>The smallest letters on this screen: minPixels is given for a 2688x1242 screen.</summary>
        public static float MinPixels(float minPixels, int screenWidth, int screenHeight)
        {
            float scale = Readability.UiScale(screenWidth, screenHeight);
            return minPixels * scale / Readability.UiScale(Readability.ScreenWidth, Readability.ScreenHeight);
        }

        /// <summary>The same for a text in the world (it grows with the view of the camera, not with the interface).</summary>
        public static float MinWorldPixels(float minPixels, int screenWidth, int screenHeight)
        {
            return minPixels * Readability.PixelsPerUnit(screenWidth, screenHeight, 1f)
                   / Readability.PixelsPerUnit(Readability.ScreenWidth, Readability.ScreenHeight, 1f);
        }

        /// <summary>f) A text: big enough, wholly on the screen, not under the level panel.</summary>
        public static string Text(float pixels, float minPixels, ScreenBox box, ScreenBox screen, ScreenBox panel, bool belowPanel)
        {
            if (!box.Overlaps(screen)) return null; // not on the screen at all: nobody reads it
            if (pixels < minPixels - 0.5f) return "too small, " + F(pixels) + " px (at least " + F(minPixels) + ")";
            if (!box.Inside(screen)) return "goes out of the screen";
            return belowPanel && box.Overlaps(panel) ? "under the level panel" : null;
        }
    }

    /// <summary>How often the same problem is written again, and how many were written lately.</summary>
    public class ViolationLog
    {
        public const double Window = 60.0;
        readonly Dictionary<string, double> last = new Dictionary<string, double>();
        readonly Queue<double> times = new Queue<double>();

        /// <summary>True if this problem (key) is to be written now; interval 0 = every time.</summary>
        public bool Add(string key, double now, double interval)
        {
            if (interval > 0.0 && last.TryGetValue(key, out double before) && now - before < interval) return false;
            last[key] = now;
            times.Enqueue(now);
            return true;
        }

        public int Recent(double now)
        {
            while (times.Count > 0 && now - times.Peek() > Window) times.Dequeue();
            return times.Count;
        }
    }

    /// <summary>The contact sheets of the recordings. Pictures are RGBA bytes, the first row is the bottom one.</summary>
    public static class CaptureMath
    {
        public const int CropSize = 400;

        public static int Frames(float seconds, float fps) => Math.Max(0, (int)Math.Round(seconds * fps));

        public static int Sheets(int frames, int columns, int rows) => (frames + columns * rows - 1) / (columns * rows);

        /// <summary>The bottom left corner of the cell of this frame on its sheet (frames go left to right, top to bottom).</summary>
        public static void Cell(int frame, int columns, int rows, int cellWidth, int cellHeight, out int sheet, out int x, out int y)
        {
            int perSheet = columns * rows, place = frame % perSheet;
            sheet = frame / perSheet;
            x = place % columns * cellWidth;
            y = (rows - 1 - place / columns) * cellHeight;
        }

        /// <summary>The biggest picture of this shape that fits into the cell.</summary>
        public static void Fit(int width, int height, int cellWidth, int cellHeight, out int fitWidth, out int fitHeight)
        {
            double scale = Math.Min((double)cellWidth / width, (double)cellHeight / height);
            fitWidth = Math.Max(1, (int)(width * scale));
            fitHeight = Math.Max(1, (int)(height * scale));
        }

        /// <summary>Where a cut of this size around the point starts (it stays on the screen).</summary>
        public static int CropStart(float centre, int size, int screen)
        {
            return Math.Max(0, Math.Min(screen - size, (int)Math.Round(centre - size * 0.5f)));
        }

        /// <summary>The point nearest to the middle of the screen (-1 = none).</summary>
        public static int Nearest(IList<float> xs, IList<float> ys, float centreX, float centreY)
        {
            int best = -1;
            double distance = double.MaxValue;
            for (int i = 0; i < xs.Count; i++)
            {
                double dx = xs[i] - centreX, dy = ys[i] - centreY;
                double d = dx * dx + dy * dy;
                if (d >= distance) continue;
                distance = d;
                best = i;
            }
            return best;
        }

        public static string Label(int frame, float time) => "#" + frame + " " + time.ToString("0.00", CultureInfo.InvariantCulture) + "s";

        public static void Paste(byte[] sheet, int sheetWidth, byte[] picture, int width, int height, int x, int y)
        {
            for (int row = 0; row < height; row++)
            {
                int to = ((y + row) * sheetWidth + x) * 4;
                Buffer.BlockCopy(picture, row * width * 4, sheet, to, width * 4);
                for (int i = 3; i < width * 4; i += 4) sheet[to + i] = 255;
            }
        }

        // 3 x 5 dots for each sign, the top row first.
        static readonly string Signs = "0123456789.s# ";
        static readonly string[] Dots =
        {
            "111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001",
            "111100111001111", "111100111101111", "111001001001001", "111101111101111", "111101111001111",
            "000000000000010", "000111110011110", "101111101111101", "000000000000000"
        };

        /// <summary>White letters on a black box; (x, top) is its top left corner.</summary>
        public static void DrawLabel(byte[] sheet, int sheetWidth, int x, int top, string text, int scale)
        {
            Fill(sheet, sheetWidth, x, top, (text.Length * 4 + 1) * scale, 7 * scale, 0);
            for (int i = 0; i < text.Length; i++)
            {
                int sign = Signs.IndexOf(text[i]);
                if (sign < 0) continue;
                for (int d = 0; d < 15; d++)
                {
                    if (Dots[sign][d] != '1') continue;
                    Fill(sheet, sheetWidth, x + (i * 4 + 1 + d % 3) * scale, top - (1 + d / 3) * scale, scale, scale, 255);
                }
            }
        }

        static void Fill(byte[] sheet, int sheetWidth, int x, int top, int width, int height, byte value)
        {
            for (int row = top - height; row < top; row++)
            {
                for (int column = x; column < x + width; column++)
                {
                    int i = (row * sheetWidth + column) * 4;
                    if (column < 0 || column >= sheetWidth || row < 0 || i + 3 >= sheet.Length) continue;
                    sheet[i] = sheet[i + 1] = sheet[i + 2] = value;
                    sheet[i + 3] = 255;
                }
            }
        }
    }
}
#endif
