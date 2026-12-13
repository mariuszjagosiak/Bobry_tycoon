using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>One tree of the forest: feet on the map (pixels), size, mirroring and colour.</summary>
    public struct ForestSpot
    {
        public float X, Row, Scale, Red, Green, Blue;
        public bool Flip;
    }

    /// <summary>The forest and the zoom of the camera (no Unity code).</summary>
    public static class ForestMath
    {
        public const float MinScale = 0.85f;
        public const float MaxScale = 1.15f;

        /// <summary>The same small differences for tree number index every time the game starts.</summary>
        public static ForestSpot Variation(int index, float x, float row)
        {
            float a = Noise(index, 1), b = Noise(index, 2), c = Noise(index, 3);
            return new ForestSpot
            {
                X = x, Row = row,
                Scale = MinScale + (MaxScale - MinScale) * a,
                Flip = Noise(index, 4) > 0.5f,
                Red = 0.86f + 0.14f * b,
                Green = 0.92f + 0.08f * c,
                Blue = 0.86f + 0.14f * Noise(index, 5)
            };
        }

        static float Noise(int index, int salt)
        {
            double v = Math.Sin(index * 127.1 + salt * 311.7) * 43758.5453;
            return (float)(v - Math.Floor(v));
        }

        /// <summary>The foot of a tree, moved left if it is closer to the water (column bankX) than margin.</summary>
        public static float AwayFromWater(float x, float bankX, float margin) => Math.Min(x, bankX - Math.Max(0f, margin));

        /// <summary>The working tree: the one nearest to the house (-1 if there is none).</summary>
        public static int Nearest(IList<ForestSpot> trees, float x, float row)
        {
            int best = -1;
            double distance = double.MaxValue;
            for (int i = 0; i < trees.Count; i++)
            {
                double dx = trees[i].X - x, dy = trees[i].Row - row;
                double d = dx * dx + dy * dy;
                if (d >= distance) continue;
                distance = d;
                best = i;
            }
            return best;
        }
    }

    public static class ZoomMath
    {
        /// <summary>
        /// The smallest zoom at which the view is not larger than the world. halfWidth and halfHeight are half
        /// of the view at zoom 1, in world units.
        /// </summary>
        public static float Fit(float halfWidth, float halfHeight, float worldWidth, float worldHeight)
        {
            if (!(worldWidth > 0f) || !(worldHeight > 0f)) return 0f;
            return Math.Max(2f * halfWidth / worldWidth, 2f * halfHeight / worldHeight);
        }

        /// <summary>How far out the camera may go on this screen.</summary>
        public static float Smallest(float minZoom, float halfWidth, float halfHeight, float worldWidth, float worldHeight)
        {
            return Math.Max(minZoom, Fit(halfWidth, halfHeight, worldWidth, worldHeight));
        }

        /// <summary>
        /// A thing of the world that must stay readable: full size down to fullSizeZoom, farther out it grows so
        /// that it keeps the size it had on the screen there.
        /// </summary>
        public static float Grow(float zoom, float fullSizeZoom)
        {
            return zoom > 0f && zoom < fullSizeZoom ? fullSizeZoom / zoom : 1f;
        }

        public static float Clamp(float zoom, float min, float max)
        {
            if (float.IsNaN(zoom)) return min;
            return Math.Max(min, Math.Min(Math.Max(min, max), zoom));
        }

        /// <summary>
        /// The camera middle after zooming from one zoom to another, so that the world point under the fingers
        /// (focus) stays where it is on the screen. One axis.
        /// </summary>
        public static float Around(float camera, float focus, float oldZoom, float newZoom)
        {
            return newZoom <= 0f ? camera : focus + (camera - focus) * oldZoom / newZoom;
        }

        /// <summary>The zoom eases to its target (by ratio, so zooming in and out feel the same).</summary>
        public static float Ease(float zoom, float target, float speed, float dt)
        {
            if (zoom <= 0f || target <= 0f) return target;
            double part = 1.0 - Math.Exp(-Math.Max(0f, speed) * Math.Max(0f, dt));
            float next = (float)(zoom * Math.Pow(target / zoom, part));
            return Math.Abs(next - target) < 0.001f ? target : next;
        }
    }
}
