using System;
using System.Collections.Generic;

namespace BeaverTown
{
    public enum WorldPieceKind { Map, GrassLeft, GrassRight, BlendLeft, BlendRight }

    /// <summary>One picture of the background: center and size in world units, mirrored or not.</summary>
    public struct WorldPiece
    {
        public WorldPieceKind Kind;
        public float X, Y, Width, Height;
        public bool FlipX, FlipY;
    }

    /// <summary>A rectangle of pixels.</summary>
    public struct PixelBox
    {
        public int X, Y, Width, Height;
    }

    /// <summary>Where a bridge lies (world units).</summary>
    public struct BridgeSpot
    {
        public float CenterX, CenterY, Width;
        /// <summary>Degrees; positive = the right end is higher.</summary>
        public float Tilt;
        /// <summary>Width before stretching; the height of the picture follows it.</summary>
        public float BaseWidth;
        public float Left => CenterX - Width * 0.5f;
        public float Right => CenterX + Width * 0.5f;
    }

    /// <summary>
    /// The layout of the big world (no Unity code, testable outside Unity). The main map is centered on the
    /// world origin, copies lie below it (every second one mirrored), and grass fills the sides.
    /// "Map pixels" count from the top left corner of the main map.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class WorldMapMath
    {
        /// <summary>How many maps there are on top of each other (WorldConfig.worldRows).</summary>
        public static int Rows = 3;
        /// <summary>The width of the world in map widths: the map in the middle, grass beside it (WorldConfig.worldColumns).</summary>
        public static float Columns = 4.5f;

        public static void SetSize(int rows, float columns)
        {
            Rows = Math.Max(1, rows);
            Columns = Math.Max(1f, columns);
        }

        public static float WorldX(double pixelX, int mapWidth, float ppu) => (float)((pixelX - mapWidth * 0.5) / ppu);
        public static float WorldY(double pixelY, int mapHeight, float ppu) => (float)((mapHeight * 0.5 - pixelY) / ppu);

        /// <summary>The borders of the world: Columns map widths, Rows map heights; the top stays at the top of the map.</summary>
        public static void Bounds(int mapWidth, int mapHeight, float ppu, out float minX, out float maxX, out float minY, out float maxY)
        {
            float w = mapWidth / ppu, h = mapHeight / ppu;
            minX = -0.5f * Columns * w;
            maxX = 0.5f * Columns * w;
            maxY = 0.5f * h;
            minY = maxY - Rows * h;
        }

        /// <summary>
        /// All background pictures. Grass tiles are square, mirrored in turns (so their edges always match),
        /// start at the edge of the map and may stick out past the outer border of the world.
        /// </summary>
        public static List<WorldPiece> Layout(int mapWidth, int mapHeight, int tileSize, int blendPixels, float ppu)
        {
            var pieces = new List<WorldPiece>();
            float w = mapWidth / ppu, h = mapHeight / ppu, t = tileSize / ppu;
            float blend = Math.Max(0, Math.Min(blendPixels, Math.Min(tileSize, mapWidth / 2))) / ppu;

            for (int row = 0; row < Rows; row++)
                pieces.Add(new WorldPiece { Kind = WorldPieceKind.Map, X = 0f, Y = -row * h, Width = w, Height = h, FlipY = row % 2 == 1 });

            int columns = (int)Math.Ceiling((Columns - 1f) * 0.5f * w / t - 1e-4); // on each side
            int tileRows = (int)Math.Ceiling(Rows * h / t - 1e-4);
            for (int row = 0; row < tileRows; row++)
            {
                float y = 0.5f * h - (row + 0.5f) * t;
                for (int column = 0; column < columns; column++)
                {
                    float x = 0.5f * w + (column + 0.5f) * t;
                    bool flipX = column % 2 == 1, flipY = row % 2 == 1;
                    pieces.Add(new WorldPiece { Kind = WorldPieceKind.GrassLeft, X = -x, Y = y, Width = t, Height = t, FlipX = flipX, FlipY = flipY });
                    pieces.Add(new WorldPiece { Kind = WorldPieceKind.GrassRight, X = x, Y = y, Width = t, Height = t, FlipX = flipX, FlipY = flipY });
                }
            }

            // The soft edge: grass fading out over the first pixels of the map.
            if (blend > 0f)
            {
                for (int row = 0; row < Rows; row++)
                {
                    float x = 0.5f * w - 0.5f * blend;
                    pieces.Add(new WorldPiece { Kind = WorldPieceKind.BlendLeft, X = -x, Y = -row * h, Width = blend, Height = h, FlipY = row % 2 == 1 });
                    pieces.Add(new WorldPiece { Kind = WorldPieceKind.BlendRight, X = x, Y = -row * h, Width = blend, Height = h, FlipY = row % 2 == 1 });
                }
            }
            return pieces;
        }

        /// <summary>How opaque the grass is, this many pixels inside the map (1 at the edge, 0 after the soft edge).</summary>
        public static float BlendAlpha(int distance, int blendPixels)
        {
            if (blendPixels <= 0) return 0f;
            float t = Math.Max(0f, Math.Min(1f, (distance + 0.5f) / blendPixels));
            return 1f - t * t * (3f - 2f * t);
        }

        /// <summary>The colour factor that turns the average of the grass tile into the average of the map edge.</summary>
        public static float Tint(double edgeMean, double tileMean)
        {
            if (tileMean <= 0.0) return 1f;
            return (float)Math.Max(0.5, Math.Min(1.5, edgeMean / tileMean));
        }

        public static bool IsWater(int r, int g, int b) => b > r + 50 && b * 100 > g * 85;

        /// <summary>The row of the map picture that is seen at this height (the lower copy is mirrored).</summary>
        public static int SourceRow(int pixelY, int mapHeight)
        {
            int y = Math.Max(0, Math.Min(Rows * mapHeight - 1, pixelY));
            int row = y / mapHeight, inside = y % mapHeight;
            return row % 2 == 1 ? mapHeight - 1 - inside : inside;
        }

        /// <summary>
        /// The river at this height: the widest stretch of water (short gaps like sparkles and stones count as
        /// water), the middle value of the rows from row - halfBand to row + halfBand. right is included.
        /// </summary>
        public static bool TryFindRiver(Func<int, int, bool> isWater, int mapWidth, int mapHeight, int row, int halfBand,
                                        out int left, out int right)
        {
            var lefts = new List<int>();
            var rights = new List<int>();
            for (int offset = -halfBand; offset <= halfBand; offset += 8)
            {
                int y = SourceRow(row + offset, mapHeight);
                if (!TryWidestRun(isWater, mapWidth, y, out int a, out int b)) continue;
                lefts.Add(a);
                rights.Add(b);
            }
            left = right = 0;
            if (lefts.Count == 0) return false;
            lefts.Sort();
            rights.Sort();
            left = lefts[lefts.Count / 2];
            right = rights[rights.Count / 2];
            return true;
        }

        public static bool TryWidestRun(Func<int, int, bool> isWater, int width, int y, out int left, out int right)
        {
            const int MaxGap = 40, MinWidth = 64;
            left = right = 0;
            int best = 0, start = -1, last = -1;
            for (int x = 0; x <= width; x++)
            {
                bool water = x < width && isWater(x, y);
                if (water)
                {
                    if (start < 0) start = x;
                    last = x;
                }
                else if (start >= 0 && (x == width || x - last > MaxGap))
                {
                    int size = last - start + 1;
                    if (size > best && size >= MinWidth) { best = size; left = start; right = last; }
                    start = -1;
                }
            }
            return best > 0;
        }

        /// <summary>The bridge over this stretch of water, with a margin (part of the water width) on each side.</summary>
        public static BridgeSpot PlaceBridge(int waterLeft, int waterRight, int row, float margin, int mapWidth, int mapHeight, float ppu)
        {
            float water = (waterRight + 1 - waterLeft) / ppu;
            float width = water * (1f + 2f * Math.Max(0f, margin));
            return new BridgeSpot
            {
                CenterX = WorldX((waterLeft + waterRight + 1) * 0.5, mapWidth, ppu),
                CenterY = WorldY(row, mapHeight, ppu),
                Width = width,
                BaseWidth = width
            };
        }

        /// <summary>The map row of a bridge; bridges without a setting follow below the last one.</summary>
        public static int BridgeRow(int[] rows, int index, int mapHeight)
        {
            const int Step = 320;
            int row = rows == null || rows.Length == 0 ? 400 + index * Step
                    : index < rows.Length ? rows[index] : rows[rows.Length - 1] + (index - rows.Length + 1) * Step;
            return Math.Max(0, Math.Min(Rows * mapHeight - 1, row));
        }

        /// <summary>The box around all pixels with alpha above the threshold. alpha is row by row, any order.</summary>
        public static bool TryBoundingBox(byte[] alpha, int width, int height, int threshold, out PixelBox box)
        {
            int minX = width, minY = height, maxX = -1, maxY = -1;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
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
    }
}
