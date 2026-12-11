using System;

namespace BeaverTown
{
    /// <summary>
    /// Progress of any construction (no Unity code, not tied to the dam, so other buildings can use it).
    /// </summary>
    public static class ConstructionMath
    {
        /// <summary>0..1 = 1 - remaining / total. A construction without a total counts as finished.</summary>
        public static double Progress(double remainingSeconds, double totalSeconds)
        {
            if (double.IsNaN(remainingSeconds) || double.IsNaN(totalSeconds) || totalSeconds <= 0.0) return 1.0;
            double progress = 1.0 - remainingSeconds / totalSeconds;
            if (progress < 0.0) return 0.0;
            if (progress > 1.0) return 1.0;
            return progress;
        }

        /// <summary>How many of the stages are done (0..stages): floor(progress * stages). All of them when finished.</summary>
        public static int Stage(double progress, int stages, bool finished = false)
        {
            if (stages <= 0) return 0;
            if (finished) return stages;
            if (double.IsNaN(progress)) return 0;
            // The tiny extra keeps exact steps exact (for example 50% of 6 stages = 3).
            int stage = (int)Math.Floor(progress * stages + 1e-9);
            return Math.Max(0, Math.Min(stages, stage));
        }
    }
}
