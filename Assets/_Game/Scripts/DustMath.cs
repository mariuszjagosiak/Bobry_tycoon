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
        public float riseSpeed = 0.45f;
        /// <summary>After the construction: seconds until the dust is gone, and how much of the rising is taken back.</summary>
        public float settleSeconds = 1.5f;
        public float fallSpeed;
        /// <summary>The wind: how fast a puff drifts to the right (units per second), like chimney smoke.</summary>
        public float driftSpeed = 0.2f;
        /// <summary>More dust: this many times more puffs, and each of them less see-through.</summary>
        public float dustDensityMultiplier = 1.8f;
        /// <summary>The puffs are this many times bigger.</summary>
        public float dustSizeMultiplier = 1.2f;
    }

    /// <summary>
    /// When there is dust (no Unity code): only while a builder is at the construction, and only from the first
    /// hit of its axe on. Gone when the last builder has left.
    /// </summary>
    public class DustGate
    {
        bool atSite;

        public bool On { get; private set; }

        /// <summary>Whether any builder is at the construction.</summary>
        public void Builders(bool anyAtSite)
        {
            atSite = anyAtSite;
            if (!anyAtSite) On = false;
        }

        /// <summary>The axe of a builder comes down.</summary>
        public void Hit()
        {
            if (atSite) On = true;
        }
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
        public static float Rate(DustSettings s, float progress, bool building) =>
            building ? Curve(s.startRate, s.endRate, progress) * Math.Max(0f, s.dustDensityMultiplier) : 0f;

        /// <summary>The most puffs at once over one bridge.</summary>
        public static int MaxPuffs(DustSettings s) => (int)Math.Ceiling(Math.Max(0f, s.maxPuffs * s.dustDensityMultiplier) - 0.001f);

        /// <summary>As if dustDensityMultiplier layers lay over each other, so it never goes over 1.</summary>
        public static float Alpha(DustSettings s, float progress)
        {
            double through = 1.0 - Math.Max(0f, Math.Min(1f, Curve(s.startAlpha, s.endAlpha, progress)));
            return (float)(1.0 - Math.Pow(through, Math.Max(0f, s.dustDensityMultiplier)));
        }

        public static float Size(DustSettings s, float progress) => Curve(s.startSize, s.endSize, progress) * s.dustSizeMultiplier;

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
