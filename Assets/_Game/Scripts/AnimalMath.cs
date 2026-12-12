using System;

namespace BeaverTown
{
    public enum AnimalKind { Mouse = 0, Squirrel = 1, Hedgehog = 2, Hare = 3 }

    /// <summary>The animals that pay on the bridges (edit in Resources/WorldConfig).</summary>
    [Serializable]
    public class AnimalSettings
    {
        /// <summary>Heights of the standing animals, as a part of the standing beaver.</summary>
        public float mouse = 0.35f;
        public float squirrel = 0.55f;
        public float hedgehog = 0.5f;
        public float hare = 0.85f;
        /// <summary>Units per second on the bridge.</summary>
        public float walkSpeed = 1.5f;
        /// <summary>Seconds it stands in the middle and pays.</summary>
        public float paySeconds = 0.8f;
        /// <summary>The feet stand this far under the walking line, so they overlap the front rail a little.</summary>
        public float feetDrop = 0.04f;
        /// <summary>Size of the resource icon and seconds it floats.</summary>
        public float iconSize = 0.35f;
        public float iconSeconds = 1f;
        public float iconRise = 0.4f;
    }

    /// <summary>Where one animal is on its way over a bridge.</summary>
    public struct AnimalStep
    {
        /// <summary>From the middle of the bridge (units, right is positive).</summary>
        public float X;
        /// <summary>Cell of the sheet: 0 walk A, 1 stand, 2 walk B, 3 pay.</summary>
        public int Cell;
        public float Alpha;
        public bool Paying;
        public bool Done;
    }

    /// <summary>The walk of a paying animal (no Unity code).</summary>
    public static class AnimalMath
    {
        public const int Cells = 4;
        public const int StandCell = 1;
        public const int PayCell = 3;
        public const int MaxPerBridge = 3;
        public const float WalkFps = 8f;
        const float FadeDistance = 0.3f;
        static readonly int[] WalkCells = { 0, 1, 2, 1 };

        /// <summary>The animal of a toll guest; a new kind of guest looks like a squirrel.</summary>
        public static AnimalKind KindFor(string guest)
        {
            switch (guest)
            {
                case "mouse": return AnimalKind.Mouse;
                case "hedgehog": return AnimalKind.Hedgehog;
                case "hare": return AnimalKind.Hare;
                default: return AnimalKind.Squirrel;
            }
        }

        public static float HeightInBeavers(AnimalSettings s, AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Mouse: return s.mouse;
                case AnimalKind.Hedgehog: return s.hedgehog;
                case AnimalKind.Hare: return s.hare;
                default: return s.squirrel;
            }
        }

        public static bool MayAppear(int onBridge) => onBridge < MaxPerBridge;

        /// <summary>
        /// From the right end (+half) to the middle, a stop to pay, then on to the left end (-half), where it fades out.
        /// </summary>
        public static AnimalStep At(AnimalSettings s, float half, float time)
        {
            float speed = Math.Max(0.05f, s.walkSpeed);
            float toMiddle = half / speed;
            float t = Math.Max(0f, time);
            var step = new AnimalStep { Alpha = 1f };

            if (t < toMiddle)
            {
                step.X = half - t * speed;
                step.Cell = Walk(t);
            }
            else if (t < toMiddle + s.paySeconds)
            {
                step.Cell = PayCell;
                step.Paying = true;
            }
            else
            {
                float after = t - toMiddle - s.paySeconds;
                step.X = -after * speed;
                step.Cell = Walk(after);
                if (step.X <= -half)
                {
                    step.X = -half;
                    step.Done = true;
                }
            }
            step.Alpha = Math.Max(0f, Math.Min(1f, (half - Math.Abs(step.X)) / FadeDistance));
            if (step.Done) step.Alpha = 0f;
            return step;
        }

        static int Walk(float t) => WalkCells[(int)(Math.Floor(t * WalkFps) % WalkCells.Length)];
    }
}
