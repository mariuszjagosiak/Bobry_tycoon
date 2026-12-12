using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>
    /// The drawing order of the world (no Unity code). An object whose feet are lower on the screen is nearer to
    /// the viewer and drawn over the others. Inside one object small ranks 0..9 keep its parts in order
    /// (the picture, the animals on a bridge, leaves, smoke, dust).
    /// </summary>
    public static class DepthOrder
    {
        public const int Ranks = 10;
        const int Zero = 10000; // the order of feet at height 0
        public const int Lowest = 100, Highest = 27999;
        /// <summary>Above every world object: icons that float up, texts.</summary>
        public const int Floating = 29000;
        public const int Texts = 30000;

        public static int Of(float feetY, int rank)
        {
            int order = Zero - (int)Math.Round(feetY * 100f) * Ranks;
            order = Math.Max(Lowest, Math.Min(Highest - Ranks, order));
            return order + Math.Max(0, Math.Min(Ranks - 1, rank));
        }

        /// <summary>The rank of an order: a new part (0..9) or one that was sorted before. -1 = leave it alone.</summary>
        public static int RankOf(int order)
        {
            if (order >= 0 && order < Ranks) return order;
            return order >= Lowest && order <= Highest ? order % Ranks : -1;
        }
    }

    /// <summary>Something that can be tapped: how high it is drawn and whether the tap hit it.</summary>
    public struct TapCandidate
    {
        public int Order;
        public bool Hit;
        public object Target;

        public TapCandidate(int order, bool hit, object target)
        {
            Order = order;
            Hit = hit;
            Target = target;
        }
    }

    /// <summary>Which object a tap opens, and hit tests on the visible shape of a picture (no Unity code).</summary>
    public static class TapPick
    {
        /// <summary>The hit object that is drawn highest, or null. Of equals the first one.</summary>
        public static object Top(IList<TapCandidate> candidates)
        {
            object best = null;
            int order = int.MinValue;
            foreach (TapCandidate c in candidates)
            {
                if (!c.Hit || c.Order <= order) continue;
                best = c.Target;
                order = c.Order;
            }
            return best;
        }

        /// <summary>
        /// True if there is something visible within reach pixels of (x, y) inside the box. alpha is bottom row
        /// first; x, y count from the bottom left corner of the box.
        /// </summary>
        public static bool OnPicture(byte[] alpha, int width, PixelBox box, float x, float y, float reach, int threshold = 40)
        {
            int x0 = Math.Max(0, (int)Math.Floor(x - reach)), x1 = Math.Min(box.Width - 1, (int)Math.Floor(x + reach));
            int y0 = Math.Max(0, (int)Math.Floor(y - reach)), y1 = Math.Min(box.Height - 1, (int)Math.Floor(y + reach));
            int step = Math.Max(1, (int)(reach / 4f));
            for (int py = y0; py <= y1; py += step)
            {
                for (int px = x0; px <= x1; px += step)
                {
                    if (alpha[(box.Y + py) * width + box.X + px] > threshold) return true;
                }
            }
            return false;
        }
    }

    /// <summary>Messages that show one at a time, each with a short fade in and out (no Unity code).</summary>
    public class MessageQueue
    {
        readonly Queue<string> waiting = new Queue<string>();
        readonly float seconds, fade;
        float since;

        public string Current { get; private set; }

        public MessageQueue(float showSeconds, float fadeSeconds)
        {
            seconds = Math.Max(0.1f, showSeconds);
            fade = Math.Max(0f, Math.Min(fadeSeconds, seconds * 0.5f));
        }

        public void Add(string text)
        {
            if (!string.IsNullOrEmpty(text)) waiting.Enqueue(text);
        }

        /// <summary>Lets time pass. Returns how visible the current message is (0 = none).</summary>
        public float Tick(float dt)
        {
            float time = seconds;
            if (Current != null)
            {
                since += Math.Max(0f, dt);
                if (waiting.Count > 0) time = seconds * 0.7f; // others wait: a bit quicker
                if (since >= time) Current = null;
            }
            if (Current == null)
            {
                if (waiting.Count == 0) return 0f;
                Current = waiting.Dequeue();
                since = 0f;
                time = waiting.Count > 0 ? seconds * 0.7f : seconds;
            }
            if (fade <= 0f) return 1f;
            return Math.Max(0f, Math.Min(1f, Math.Min((since + 0.02f) / fade, (time - since) / fade)));
        }
    }
}
