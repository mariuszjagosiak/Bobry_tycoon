using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>
    /// The two lines of the river banks (no Unity code): for every row the map column where the water begins
    /// (left bank) and where the land begins again (right bank). Rows are map pixels from the top; rows of the
    /// lower, mirrored copy of the map work too.
    /// </summary>
    public class RiverBanks
    {
        const int Smooth = 6; // reeds and stones make notches: the middle value of this many rows on each side
        const int SlopeSpan = 60;

        readonly float[] left, right;
        readonly int height;

        RiverBanks(float[] leftBank, float[] rightBank)
        {
            left = leftBank;
            right = rightBank;
            height = leftBank.Length;
        }

        /// <summary>Reads the banks from the map. Null if no row has a river.</summary>
        public static RiverBanks Find(Func<int, int, bool> isWater, int mapWidth, int mapHeight)
        {
            var rawLeft = new float[mapHeight];
            var rawRight = new float[mapHeight];
            var found = new bool[mapHeight];
            bool any = false;
            for (int y = 0; y < mapHeight; y++)
            {
                if (!WorldMapMath.TryWidestRun(isWater, mapWidth, y, out int a, out int b)) continue;
                rawLeft[y] = a;
                rawRight[y] = b + 1;
                found[y] = any = true;
            }
            if (!any) return null;

            // A row without water takes the nearest row that has some.
            for (int y = 0; y < mapHeight; y++)
            {
                if (found[y]) continue;
                for (int d = 1; d < mapHeight; d++)
                {
                    int other = y - d >= 0 && found[y - d] ? y - d : y + d < mapHeight && found[y + d] ? y + d : -1;
                    if (other < 0) continue;
                    rawLeft[y] = rawLeft[other];
                    rawRight[y] = rawRight[other];
                    break;
                }
            }
            return new RiverBanks(Median(rawLeft), Median(rawRight));
        }

        static float[] Median(float[] values)
        {
            var result = new float[values.Length];
            var window = new List<float>();
            for (int y = 0; y < values.Length; y++)
            {
                window.Clear();
                for (int k = Math.Max(0, y - Smooth); k <= Math.Min(values.Length - 1, y + Smooth); k++) window.Add(values[k]);
                window.Sort();
                result[y] = window[window.Count / 2];
            }
            return result;
        }

        /// <summary>The bank line bankX(y): map column of the water edge at this row.</summary>
        public float BankX(bool rightBank, int row) => (rightBank ? right : left)[WorldMapMath.SourceRow(row, height)];

        /// <summary>The column up to which there is dry land in all these rows (the water is beyond it).</summary>
        public float LandX(bool rightBank, int fromRow, int toRow)
        {
            float x = BankX(rightBank, fromRow);
            for (int row = fromRow + 1; row <= toRow; row++)
                x = rightBank ? Math.Max(x, BankX(true, row)) : Math.Min(x, BankX(false, row));
            return x;
        }

        /// <summary>How far the middle of the river moves to the right per row downwards.</summary>
        public float Slope(int row)
        {
            float above = BankX(false, row - SlopeSpan) + BankX(true, row - SlopeSpan);
            float below = BankX(false, row + SlopeSpan) + BankX(true, row + SlopeSpan);
            return (below - above) * 0.5f / (2 * SlopeSpan);
        }
    }

    /// <summary>Where a bridge lies in map pixels: its middle row, its ends and its tilt.</summary>
    public struct BridgePlace
    {
        public int Row;
        public float Left, Right;
        /// <summary>Degrees; positive = the right end is higher.</summary>
        public float Tilt;
        /// <summary>The width before stretching (pixels); the height of the picture follows it.</summary>
        public float BaseWidth;
        /// <summary>Average difference (pixels) between how far it reaches onto the two banks.</summary>
        public float Uneven;
    }

    /// <summary>
    /// Puts a bridge over the river so that it reaches equally far onto both banks (no Unity code). The bridge
    /// starts centred over the water of its row; then it is stretched sideways and moved a little, within limits,
    /// until both ends reach the same way onto the land.
    /// </summary>
    public static class BridgeRows
    {
        /// <summary>Where the ends of the bridge touch the ground: this far under its middle, as a part of its height.</summary>
        public const float Ground = 0.25f;

        /// <summary>
        /// The bridge with its middle at this row. margin = part of the water width on each bank; maxStretch and
        /// maxShift = parts of the unstretched width. If the ends still reach unevenly, the width may change by
        /// up to hardStretch. The banks are read where the ends touch the ground.
        /// </summary>
        public static BridgePlace At(RiverBanks banks, int row, float margin, float maxTilt, float aspect,
                                     float maxStretch = 0.12f, float maxShift = 0.04f, float hardStretch = 0.2f)
        {
            // Across the river: the river runs at an angle, the bridge follows it, but only a little (0 = flat).
            float tilt = (float)(Math.Atan(banks.Slope(row)) * 180.0 / Math.PI);
            tilt = Math.Max(-maxTilt, Math.Min(maxTilt, tilt));
            double tan = Math.Tan(tilt * Math.PI / 180.0);

            float width = (banks.BankX(true, row) - banks.BankX(false, row)) * (1f + 2f * margin);
            float middle = (banks.BankX(false, row) + banks.BankX(true, row)) * 0.5f;
            int rise = (int)Math.Round(tan * width * 0.5); // rows: the right end higher, the left end lower
            int ground = (int)Math.Round(width * aspect * Ground);
            float leftBank = banks.BankX(false, row + rise + ground);
            float rightBank = banks.BankX(true, row - rise + ground);
            float water = rightBank - leftBank;
            float wantedLeft = leftBank - water * margin, wantedRight = rightBank + water * margin;
            float wantedWidth = wantedRight - wantedLeft, wantedCenter = (wantedLeft + wantedRight) * 0.5f;

            // Stretching one end moves the middle by half of it, so that much more than maxShift is allowed.
            float stretched = 0f, center = 0f;
            foreach (float stretch in new[] { maxStretch, Math.Max(maxStretch, hardStretch) })
            {
                stretched = Clamp(wantedWidth, width * (1f - stretch), width * (1f + stretch));
                float reach = width * maxShift + Math.Abs(stretched - width) * 0.5f;
                center = Clamp(wantedCenter, middle - reach, middle + reach);
                if (Math.Abs(center - wantedCenter) < 0.5f) break;
            }
            var place = new BridgePlace
            {
                Row = row, Tilt = tilt, BaseWidth = width, Left = center - stretched * 0.5f, Right = center + stretched * 0.5f
            };

            // How equal the two sides are over the whole thickness of the deck.
            int half = Math.Max(1, (int)(width * aspect * 0.5f));
            float sum = 0f;
            int count = 0;
            for (int d = -half; d <= half; d += 4)
            {
                float a = banks.BankX(false, row + rise + d) - place.Left;
                float b = place.Right - banks.BankX(true, row - rise + d);
                sum += Math.Abs(a - b);
                count++;
            }
            place.Uneven = sum / count;
            return place;
        }

        static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;

        /// <summary>The most even row within search rows of the base row; of equals the nearest one.</summary>
        public static BridgePlace Best(RiverBanks banks, int baseRow, int search, float margin, float maxTilt, float aspect,
                                       float maxStretch = 0.12f, float maxShift = 0.04f, float hardStretch = 0.2f)
        {
            BridgePlace best = At(banks, baseRow, margin, maxTilt, aspect, maxStretch, maxShift, hardStretch);
            for (int d = 1; d <= search; d++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    BridgePlace place = At(banks, baseRow + side * d, margin, maxTilt, aspect, maxStretch, maxShift, hardStretch);
                    if (place.Uneven < best.Uneven - 0.01f) best = place;
                }
            }
            return best;
        }
    }

    /// <summary>Keeps the crown of the tree clear of the house (no Unity code; any one unit).</summary>
    public static class VillageLayout
    {
        /// <summary>
        /// The middle of the house: where it is wanted, or farther left if the gap between its rightmost point and
        /// the leftmost point of the tree would be smaller than minGap tree widths.
        /// </summary>
        public static float HouseX(float wantedX, float houseRight, float treeX, float treeLeft, float treeWidth, float minGap)
        {
            return Math.Min(wantedX, treeX - treeLeft - Math.Max(0f, minGap) * treeWidth - houseRight);
        }
    }

    /// <summary>The ramps at the two ends of one bridge level (edit in Resources/WorldConfig).</summary>
    [Serializable]
    public class BridgeRamp
    {
        /// <summary>Length of each ramp, as a part of the bridge width.</summary>
        public float rampLength = 0.15f;
        /// <summary>How much lower the ramp ends, as a part of the bridge picture height.</summary>
        public float rampDrop = 0.3f;

        public BridgeRamp() { }

        public BridgeRamp(float length, float drop)
        {
            rampLength = length;
            rampDrop = drop;
        }
    }

    /// <summary>The height profile of the way over a bridge: ramp up, deck, ramp down (no Unity code).</summary>
    public static class DeckProfile
    {
        /// <summary>
        /// Height of the walking surface as a part of the picture height, at the place u (0 = left end, 1 = right end).
        /// Beyond the ends it stays at the foot of the ramp (the land).
        /// </summary>
        public static float Height(float walkLine, BridgeRamp ramp, float u)
        {
            if (ramp == null || ramp.rampLength <= 0f) return walkLine;
            float fromEnd = Math.Max(0f, Math.Min(u, 1f - u));
            float part = Math.Max(0f, 1f - fromEnd / ramp.rampLength);
            return walkLine - Math.Max(0f, ramp.rampDrop) * part;
        }

        /// <summary>The ramp of a bridge level (1 = first); higher levels use the last one. Null if there are none.</summary>
        public static BridgeRamp ForLevel(BridgeRamp[] ramps, int level)
        {
            if (ramps == null || ramps.Length == 0) return null;
            return ramps[Math.Max(0, Math.Min(ramps.Length, level) - 1)];
        }
    }

    /// <summary>
    /// Tolls that are already in the store but whose animal has not paid on screen yet: the counter at the top
    /// shows them only when it does. Only the look changes, the store is not touched.
    /// </summary>
    public static class TollDisplay
    {
        static readonly double[] held = new double[ResourceWallet.TypeCount];

        public static event Action Changed;

        public static void Hold(double[] amounts) => Move(amounts, 1.0);

        public static void Release(double[] amounts) => Move(amounts, -1.0);

        public static void Clear()
        {
            Array.Clear(held, 0, held.Length);
            Changed?.Invoke();
        }

        /// <summary>What the counter shows for this amount in the store.</summary>
        public static double Shown(ResourceType type, double stored) => Math.Max(0.0, stored - held[(int)type]);

        static void Move(double[] amounts, double sign)
        {
            if (amounts == null) return;
            for (int i = 0; i < held.Length && i < amounts.Length; i++) held[i] = Math.Max(0.0, held[i] + sign * amounts[i]);
            Changed?.Invoke();
        }
    }
}
