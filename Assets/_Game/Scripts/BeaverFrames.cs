using System;

namespace BeaverTown
{
    /// <summary>Hold = standing still with the logs.</summary>
    public enum BeaverState { Idle, Walk, Chop, Carry, Hold }

    /// <summary>The sheets: from the side (facing right), from the front and from the back.</summary>
    public enum BeaverSheet { Side = 0, Front = 1, Back = 2 }

    /// <summary>What to draw now.</summary>
    public struct BeaverFrame
    {
        public BeaverSheet Sheet;
        /// <summary>Mirrored (only the side sheet, for going left).</summary>
        public bool FlipX;
        /// <summary>Cell of the sheet, 0 = left. While carrying: of the sheet with the logs.</summary>
        public int Cell;
        /// <summary>Extra height in world units (the bobbing while carrying).</summary>
        public float Lift;
    }

    /// <summary>Chooses the beaver picture (no Unity code, testable outside Unity).</summary>
    public static class BeaverFrames
    {
        public const double WalkFps = 8.0;
        public const double ChopFps = 3.0;
        public const float CarryLift = 0.04f;
        /// <summary>The cell where the axe hits.</summary>
        public const int HitCell = 4;

        const int Stand = 1;
        const int AxeUp = 3;
        const int AxeDown = HitCell;
        /// <summary>The standing beaver with logs on the normal sheet (used only without the carry sheets).</summary>
        public const int LogsCell = 5;
        public const int CarryCells = 3;
        /// <summary>The cell of a carry sheet where the beaver stands on both feet.</summary>
        public const int CarryStandCell = 1;
        static readonly int[] WalkCells = { 0, 1, 2, 1 };

        /// <summary>
        /// Units per second of a walking beaver: the straight distance in straightSeconds, times multiplier
        /// (WorldConfig.walkSpeedMultiplier). The pictures of the walk change as fast as before.
        /// </summary>
        public static float WalkSpeed(float straightDistance, float straightSeconds, float multiplier) =>
            Math.Max(0.2f, straightDistance / straightSeconds) * Math.Max(0.1f, multiplier);

        /// <summary>
        /// state = what the beaver does; (x, y) = where it moves or looks (y up); time = seconds in this state.
        /// Mostly sideways (or exactly diagonal) = side sheet, mirrored to the left. Down the screen = front,
        /// up = back. No direction at all = front.
        /// </summary>
        public static BeaverFrame Choose(BeaverState state, float x, float y, double time, float carryLift = 0f)
        {
            var frame = new BeaverFrame { Sheet = BeaverSheet.Front };
            if (float.IsNaN(x)) x = 0f;
            if (float.IsNaN(y)) y = 0f;
            if ((x != 0f || y != 0f) && Math.Abs(x) >= Math.Abs(y))
            {
                frame.Sheet = BeaverSheet.Side;
                frame.FlipX = x < 0f;
            }
            else if (y > 0f) frame.Sheet = BeaverSheet.Back;

            if (double.IsNaN(time) || double.IsInfinity(time) || time < 0.0) time = 0.0;
            switch (state)
            {
                case BeaverState.Walk:
                    frame.Cell = WalkCells[Step(time, WalkFps, WalkCells.Length)];
                    break;
                case BeaverState.Chop:
                    frame.Cell = Step(time, ChopFps, 2) == 0 ? AxeUp : AxeDown;
                    break;
                case BeaverState.Carry:
                    frame.Cell = WalkCells[Step(time, WalkFps, WalkCells.Length)]; // step A, middle, step B, middle
                    frame.Lift = (float)Math.Abs(Math.Sin(time * Math.PI * 4.0)) * carryLift;
                    break;
                case BeaverState.Hold:
                    frame.Cell = CarryStandCell;
                    break;
                default:
                    frame.Cell = Stand;
                    break;
            }
            return frame;
        }

        static int Step(double time, double fps, int count)
        {
            return (int)(Math.Floor(time * fps) % count);
        }
    }
}
