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
        /// <summary>The base width of all bridges (pixels); a bridge is this picture size times its scale.</summary>
        public float BaseWidth;
        /// <summary>Average difference (pixels) between how far it reaches onto the two banks.</summary>
        public float Uneven;

        public float Width => Right - Left;
        public float Scale => Width / BaseWidth;
    }

    /// <summary>
    /// Puts the bridges over the river (no Unity code). A bridge is as wide as the water of its row plus the same
    /// part onto each bank, and it is scaled as a whole (width and height by the same factor, so the picture is
    /// never deformed). The factor is counted from one base size shared by all bridges and stays within limits.
    /// </summary>
    public static class BridgeRows
    {
        /// <summary>Where the ends of the bridge touch the ground: this far under its middle, as a part of its height.</summary>
        public const float Ground = 0.25f;

        /// <summary>The scale of a bridge picture: the same for both axes.</summary>
        public static float PictureScale(float bridgeWidth, float pictureWidth) => bridgeWidth / pictureWidth;

        /// <summary>
        /// The bridge with its middle at this row, at the size its river asks for: margin = part of the water width
        /// on each bank, at least minReach pixels. The banks are read where the ends touch the ground.
        /// aspect = height / width of the bridge picture.
        /// </summary>
        public static BridgePlace At(RiverBanks banks, int row, float margin, float minReach, float maxTilt, float aspect)
        {
            float wanted = Wanted(banks, row, margin, minReach, maxTilt, aspect);
            return Place(banks, row, wanted, wanted, maxTilt, aspect);
        }

        /// <summary>
        /// All bridges, one for each row. The base width is the average of what their rivers ask for; each bridge
        /// takes its own wanted width, held between scaleMin and scaleMax of the base (but never reaching less
        /// than minReach onto a bank).
        /// </summary>
        public static BridgePlace[] Fit(RiverBanks banks, IList<int> rows, float margin, float minReach, float scaleMin,
                                        float scaleMax, float maxTilt, float aspect)
        {
            var wanted = new float[rows.Count];
            float sum = 0f;
            for (int i = 0; i < rows.Count; i++) sum += wanted[i] = Wanted(banks, rows[i], margin, minReach, maxTilt, aspect);
            float common = rows.Count == 0 ? 0f : sum / rows.Count;

            var places = new BridgePlace[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                float width = Clamp(wanted[i], common * scaleMin, common * scaleMax);
                BridgePlace place = Place(banks, rows[i], width, common, maxTilt, aspect);
                float reach = Math.Min(banks.BankX(false, GroundRow(rows[i], width, aspect)) - place.Left,
                                       place.Right - banks.BankX(true, GroundRow(rows[i], width, aspect)));
                if (reach < minReach - 0.01f) place = Place(banks, rows[i], width + 2f * (minReach - reach), common, maxTilt, aspect);
                places[i] = place;
            }
            return places;
        }

        /// <summary>
        /// Null if the rows are well chosen: the widths differ by at most tolerance (part of the narrower one) and
        /// the middles of neighbouring bridges are at least minSpacing rows apart. Otherwise what is wrong.
        /// </summary>
        public static string Trouble(IList<BridgePlace> places, float tolerance, float minSpacing)
        {
            for (int i = 0; i < places.Count; i++)
            {
                for (int k = i + 1; k < places.Count; k++)
                {
                    float narrow = Math.Min(places[i].Width, places[k].Width), wide = Math.Max(places[i].Width, places[k].Width);
                    if (wide - narrow > narrow * tolerance) return "bridges " + (i + 1) + " and " + (k + 1) + " differ in width";
                    if (Math.Abs(places[i].Row - places[k].Row) < minSpacing) return "bridges " + (i + 1) + " and " + (k + 1) + " are too close";
                }
            }
            return null;
        }

        static float Tilt(RiverBanks banks, int row, float maxTilt)
        {
            // Across the river: the river runs at an angle, the bridge follows it, but only a little (0 = flat).
            float tilt = (float)(Math.Atan(banks.Slope(row)) * 180.0 / Math.PI);
            return Math.Max(-maxTilt, Math.Min(maxTilt, tilt));
        }

        static int GroundRow(int row, float width, float aspect) => row + (int)Math.Round(width * aspect * Ground);

        static float Wanted(RiverBanks banks, int row, float margin, float minReach, float maxTilt, float aspect)
        {
            float width = (banks.BankX(true, row) - banks.BankX(false, row)) * (1f + 2f * margin);
            // The ends are lower than the middle: read the water there (the width decides how much lower).
            for (int i = 0; i < 2; i++)
            {
                int ground = GroundRow(row, width, aspect);
                float water = banks.BankX(true, ground) - banks.BankX(false, ground);
                width = water + 2f * Math.Max(water * margin, minReach);
            }
            return width;
        }

        // A bridge of this width, centred over the water, so it reaches equally far onto both banks.
        static BridgePlace Place(RiverBanks banks, int row, float width, float baseWidth, float maxTilt, float aspect)
        {
            float tilt = Tilt(banks, row, maxTilt);
            double tan = Math.Tan(tilt * Math.PI / 180.0);
            int rise = (int)Math.Round(tan * width * 0.5); // rows: the right end higher, the left end lower
            int ground = GroundRow(row, width, aspect);
            float center = (banks.BankX(false, ground + rise) + banks.BankX(true, ground - rise)) * 0.5f;
            var place = new BridgePlace
            {
                Row = row, Tilt = tilt, BaseWidth = baseWidth, Left = center - width * 0.5f, Right = center + width * 0.5f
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

    /// <summary>A rectangle on the map (pixels from the top left corner; Bottom is below Top).</summary>
    public struct MapRect
    {
        public float Left, Top, Right, Bottom;

        public MapRect(float left, float top, float right, float bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        public float Width => Right - Left;
        public float Height => Bottom - Top;

        /// <summary>True if the two are closer than gap (they touch or cover each other with gap = 0).</summary>
        public bool Near(MapRect other, float gap) =>
            Left < other.Right + gap && other.Left < Right + gap && Top < other.Bottom + gap && other.Top < Bottom + gap;
    }

    /// <summary>Where the house and the signs of the bridges stand on the left bank (no Unity code).</summary>
    public static class BankLayout
    {
        /// <summary>A sign keeps this far from the house, as a part of its own width.</summary>
        public const float SignGap = 0.15f;
        // The visible part of house_closed.png.
        public const float HouseAspect = 948f / 860f;

        /// <summary>
        /// The row of the feet of the house: shiftUp higher than wanted, but the roof does not pass the safe top
        /// (viewTop + safeTop). A house that is already higher than that stays where it is.
        /// </summary>
        public static float HouseRow(float wanted, float shiftUp, float viewTop, float safeTop, float houseHeight) =>
            Math.Max(wanted - Math.Max(0f, shiftUp), Math.Min(wanted, viewTop + safeTop + houseHeight));

        public static MapRect House(float x, float row, float height)
        {
            float half = height * HouseAspect * 0.5f;
            return new MapRect(x - half, row - height, x + half, row);
        }

        /// <summary>
        /// The sign of a bridge that is not built yet, beside the place where its left ramp will land: the post
        /// stands at the ground line of the ramp, bridgeGap left of the bridge and at least waterMargin from the
        /// water. Where that would meet the house it goes under the house. landX(from, to) = the column up to
        /// which these rows are dry. The bottom middle of the result is the foot of the post.
        /// </summary>
        public static MapRect Sign(Func<int, int, float> landX, MapRect bridge, MapRect house, float width, float height,
                                   float waterMargin, float bridgeGap)
        {
            Func<float, MapRect> at = top =>
            {
                float right = Math.Min(bridge.Left - bridgeGap,
                                       landX((int)Math.Floor(top), (int)Math.Ceiling(top + height)) - waterMargin);
                return new MapRect(right - width, top, right, top + height);
            };
            float foot = (bridge.Top + bridge.Bottom) * 0.5f + bridge.Height * BridgeRows.Ground;
            MapRect sign = at(foot - height);
            float gap = width * SignGap;
            return sign.Near(house, gap) ? at(house.Bottom + gap) : sign;
        }

        /// <summary>The signs of all bridges, in the order of the bridges.</summary>
        public static List<MapRect> Signs(Func<int, int, float> landX, IList<MapRect> bridges, MapRect house,
                                          float width, float height, float waterMargin, float bridgeGap)
        {
            var signs = new List<MapRect>();
            foreach (MapRect bridge in bridges) signs.Add(Sign(landX, bridge, house, width, height, waterMargin, bridgeGap));
            return signs;
        }
    }

    /// <summary>The ramps at the two ends of one bridge level (edit in Resources/WorldConfig).</summary>
    [Serializable]
    public class BridgeRamp
    {
        /// <summary>Length of each ramp, as a part of the bridge width.</summary>
        public float rampLength = 0.15f;

        public BridgeRamp() { }

        public BridgeRamp(float length) => rampLength = length;
    }

    /// <summary>
    /// Where the walkers are on a bridge and how its picture lies on the banks (no Unity code). "Above" and
    /// "below" are picture pixels over or under the ground line: the row where the ramps meet the land.
    /// </summary>
    public static class BridgeDeck
    {
        /// <summary>Height / width of the strip a bridge takes on the map (banks, signs, ways), whatever its picture.</summary>
        public const float LayoutAspect = 240f / 1441f;
        /// <summary>How far from each end the picture goes under the ground, as a part of its width.</summary>
        public const float Buried = 0.06f;
        const float TipFade = 0.006f;
        const float Soft = 4f;

        /// <summary>0 at the ends of the bridge (on land) .. 1 on the flat deck. u: 0 = left end, 1 = right end.</summary>
        public static float Rise(BridgeRamp ramp, float u)
        {
            float fromEnd = Math.Max(0f, Math.Min(u, 1f - u));
            if (ramp == null || ramp.rampLength <= 0f) return 1f;
            return Math.Min(1f, fromEnd / ramp.rampLength);
        }

        /// <summary>The walking surface over the ground line at u.</summary>
        public static float Above(float deckHeight, BridgeRamp ramp, float u) => deckHeight * Rise(ramp, u);

        /// <summary>
        /// How much of a pixel of the picture is seen: near the ends the bank lies over what is under the ground.
        /// groundLine = the ground line over the bottom of the picture; above = the pixel over the ground line.
        /// </summary>
        public static float Cover(float u, float above, float groundLine)
        {
            float fromEnd = Math.Max(0f, Math.Min(u, 1f - u));
            if (fromEnd >= Buried) return 1f;
            float part = fromEnd / Buried;
            part = part * part * (3f - 2f * part);
            float cut = -(groundLine + Soft) * part + (float)Math.Sin(u * 900f) * 2f * (1f - part); // a ragged edge
            return Clamp01((above - cut) / Soft + 0.5f) * Clamp01(fromEnd / TipFade);
        }

        /// <summary>
        /// How much of a pixel is drawn once more over the walkers: the front rail or wall of the flat deck, up to
        /// frontHeight over the ground line (0 = the level has none).
        /// </summary>
        public static float Front(float u, BridgeRamp ramp, float above, float frontHeight)
        {
            if (frontHeight <= 0f || Rise(ramp, u) < 1f) return 0f;
            return Clamp01(frontHeight - above + 0.5f);
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }

    /// <summary>The ramps of the bridge levels (no Unity code).</summary>
    public static class DeckProfile
    {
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
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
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
        public static double Shown(ResourceType type, double stored) => Math.Max(0.0, Math.Round(stored - held[(int)type], 6));

        static void Move(double[] amounts, double sign)
        {
            if (amounts == null) return;
            for (int i = 0; i < held.Length && i < amounts.Length; i++) held[i] = Math.Max(0.0, held[i] + sign * amounts[i]);
            Changed?.Invoke();
        }
    }
}
