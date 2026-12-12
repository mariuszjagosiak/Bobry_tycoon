using System;

namespace BeaverTown
{
    /// <summary>The tree that shakes under the axe and drops leaves (edit in Resources/WorldConfig).</summary>
    [Serializable]
    public class TreeEffectSettings
    {
        /// <summary>The shake: seconds, degrees to each side, swings per second and how much the tree swells.</summary>
        public float shakeSeconds = 0.3f;
        public float shakeAngle = 2f;
        public float shakeFrequency = 9f;
        public float shakeScale = 0.015f;
        /// <summary>Leaves per hit (random between the two) and the most at once.</summary>
        public int minLeaves = 2;
        public int maxLeaves = 3;
        public int maxActiveLeaves = 6;
        public float leafSize = 0.25f;
        /// <summary>How far a leaf falls (units) and how long it takes.</summary>
        public float leafFall = 1.2f;
        public float leafSeconds = 1.2f;
        /// <summary>Sideways rocking (units) and turning (degrees) of a falling leaf.</summary>
        public float leafSway = 0.12f;
        public float leafSpin = 140f;
    }

    /// <summary>The door and the chimney smoke of the house (edit in Resources/WorldConfig).</summary>
    [Serializable]
    public class HouseSettings
    {
        /// <summary>Seconds the door stays open when a beaver goes in or out.</summary>
        public float doorSeconds = 0.8f;
        /// <summary>The chimney mouth on the house picture: parts of its width (from the left) and height (from the bottom).</summary>
        public float chimneyX = 0.70f;
        public float chimneyY = 0.89f;
        /// <summary>The door on the picture, the same way (beavers leave and arrive in front of it).</summary>
        public float doorX = 0.355f;
        public float smokePerSecond = 0.6f;
        public int maxSmoke = 8;
        public float smokeSeconds = 3f;
        /// <summary>Units per second up and to the right (wind).</summary>
        public float smokeRise = 0.3f;
        public float smokeWind = 0.25f;
        /// <summary>Size of the smoke picture at the start and at the end.</summary>
        public float smokeStartSize = 0.55f;
        public float smokeEndSize = 0.9f;
        public float smokeAlpha = 0.85f;
    }

    /// <summary>Is the door open? (No Unity code; time in seconds.)</summary>
    public class DoorState
    {
        float openUntil = float.NegativeInfinity;

        /// <summary>A beaver goes in or out now. Another one while open keeps it open longer.</summary>
        public void Pass(float now, float seconds)
        {
            openUntil = Math.Max(openUntil, now + Math.Max(0f, seconds));
        }

        public bool IsOpen(float now) => now < openUntil;
    }

    /// <summary>The curves of the tree and smoke effects (no Unity code).</summary>
    public static class EffectsMath
    {
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        /// <summary>The tilt of the tree this many seconds after a hit: a swing that dies down to zero.</summary>
        public static float ShakeAngle(TreeEffectSettings s, float t)
        {
            float left = ShakeLeft(s, t);
            return left <= 0f ? 0f : s.shakeAngle * left * (float)Math.Sin(2.0 * Math.PI * s.shakeFrequency * t);
        }

        /// <summary>The scale of the tree after a hit (1 = normal).</summary>
        public static float ShakeScale(TreeEffectSettings s, float t)
        {
            float left = ShakeLeft(s, t);
            return left <= 0f ? 1f : 1f + s.shakeScale * left * (float)Math.Sin(Math.PI * t / s.shakeSeconds);
        }

        static float ShakeLeft(TreeEffectSettings s, float t)
        {
            if (!(t >= 0f) || s.shakeSeconds <= 0f || t >= s.shakeSeconds) return 0f;
            return 1f - t / s.shakeSeconds;
        }

        /// <summary>Where a leaf is, from where it started. age 0..1, phase = its own start of the rocking (radians).</summary>
        public static void LeafOffset(TreeEffectSettings s, float age, float phase, out float x, out float y)
        {
            float a = Clamp01(age);
            x = s.leafSway * ((float)Math.Sin(phase + a * 2.0 * Math.PI * 1.5) - (float)Math.Sin(phase));
            y = -s.leafFall * a * (0.4f + 0.6f * a); // starts slowly
        }

        public static float LeafAlpha(float age) => age < 0f || age >= 1f ? 0f : Math.Min(1f, (1f - age) / 0.3f);

        /// <summary>How many leaves a hit drops: random01 picks between the two settings, never over the free places.</summary>
        public static int LeavesPerHit(TreeEffectSettings s, float random01, int active)
        {
            int low = Math.Max(0, s.minLeaves), high = Math.Max(low, s.maxLeaves);
            int count = low + Math.Min(high - low, (int)(Clamp01(random01) * (high - low + 1)));
            return Math.Max(0, Math.Min(count, s.maxActiveLeaves - active));
        }

        /// <summary>Where a puff of smoke is after this many seconds, from the chimney.</summary>
        public static void SmokeOffset(HouseSettings s, float seconds, out float x, out float y)
        {
            float t = Math.Max(0f, seconds);
            x = s.smokeWind * t;
            y = s.smokeRise * t;
        }

        /// <summary>Which of the puff pictures (small to big) at this age 0..1.</summary>
        public static int SmokeFrame(float age, int frames) => frames <= 0 ? 0 : Math.Min(frames - 1, (int)(Clamp01(age) * frames));

        public static float SmokeSize(HouseSettings s, float age) => s.smokeStartSize + (s.smokeEndSize - s.smokeStartSize) * Clamp01(age);

        public static float SmokeAlpha(HouseSettings s, float age)
        {
            if (age < 0f || age >= 1f) return 0f;
            return s.smokeAlpha * Math.Min(1f, age / 0.12f) * Math.Min(1f, (1f - age) / 0.45f);
        }

        /// <summary>True if a new puff may start: the time has come and there is a free place.</summary>
        public static bool SmokeDue(HouseSettings s, ref float waiting, float dt, int active)
        {
            waiting += Math.Max(0f, dt) * Math.Max(0f, s.smokePerSecond);
            if (waiting < 1f) return false;
            waiting = Math.Min(1f, waiting - 1f); // no crowd of puffs after a pause
            return active < s.maxSmoke;
        }
    }
}
