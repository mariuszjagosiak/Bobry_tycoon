using System;

namespace BeaverTown
{
    /// <summary>The numbers of the dust effect over a bridge that is built (edit them in Resources/WorldConfig).</summary>
    [Serializable]
    public class DustSettings
    {
        /// <summary>The most puffs at once over one bridge.</summary>
        public int maxPuffs = 24;
        /// <summary>New puffs per second at the start and at the end of the construction.</summary>
        public float startRate = 4f;
        public float endRate = 16f;
        /// <summary>Opacity of the puffs at the start and at the end.</summary>
        public float startAlpha = 0.55f;
        public float endAlpha = 1f;
        /// <summary>Size of a puff picture in world units at the start and at the end.</summary>
        public float startSize = 0.8f;
        public float endSize = 1.6f;
        /// <summary>Seconds one puff lives.</summary>
        public float lifetime = 1.5f;
        /// <summary>How fast a puff rises (units per second).</summary>
        public float riseSpeed = 0.2f;
        /// <summary>After the construction: seconds until the dust is gone, and how fast it sinks.</summary>
        public float settleSeconds = 1.5f;
        public float fallSpeed = 0.35f;
    }

    /// <summary>The curves of the dust (no Unity code).</summary>
    public static class DustMath
    {
        static float Curve(float from, float to, float progress)
        {
            float p = float.IsNaN(progress) ? 0f : Math.Max(0f, Math.Min(1f, progress));
            return from + (to - from) * p * (float)Math.Sqrt(p); // thickens faster near the end
        }

        /// <summary>New puffs per second; none when nothing is built.</summary>
        public static float Rate(DustSettings s, float progress, bool building) => building ? Curve(s.startRate, s.endRate, progress) : 0f;

        public static float Alpha(DustSettings s, float progress) => Curve(s.startAlpha, s.endAlpha, progress);

        public static float Size(DustSettings s, float progress) => Curve(s.startSize, s.endSize, progress);

        /// <summary>A puff fades in quickly and out at the end of its life (age 0..1).</summary>
        public static float LifeAlpha(float age)
        {
            if (age < 0f || age >= 1f) return 0f;
            return Math.Min(1f, 0.3f + age / 0.15f * 0.7f) * Math.Min(1f, (1f - age) / 0.35f);
        }

        /// <summary>A puff grows while it lives.</summary>
        public static float LifeScale(float age) => 0.65f + 0.5f * Math.Max(0f, Math.Min(1f, age));

        /// <summary>After the construction: how much of the opacity is left after this many seconds.</summary>
        public static float SettleFade(float seconds, float settleSeconds)
        {
            if (settleSeconds <= 0f) return 0f;
            return Math.Max(0f, Math.Min(1f, 1f - seconds / settleSeconds));
        }
    }
}
