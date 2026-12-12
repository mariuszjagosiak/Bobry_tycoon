using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>
    /// Task slots (no Unity code, testable outside Unity). One slot = one running task
    /// (a forest trip or a dam construction). The number of slots comes from the player level.
    /// </summary>
    public static class TaskSlotLogic
    {
        public static readonly int[] DefaultUnlockLevels = { 1, 2, 4, 6, 8 };

        /// <summary>How many unlock levels the player has reached. Always at least 1 slot.</summary>
        public static int SlotsForLevel(int level, IList<int> unlockLevels)
        {
            if (unlockLevels == null || unlockLevels.Count == 0) unlockLevels = DefaultUnlockLevels;
            int slots = 0;
            foreach (int unlock in unlockLevels)
            {
                if (level >= unlock) slots++;
            }
            return slots < 1 ? 1 : slots;
        }

        /// <summary>Running tasks: trips plus the dam constructions.</summary>
        public static int Used(int runningTrips, int damsBuilding)
        {
            return (runningTrips < 0 ? 0 : runningTrips) + (damsBuilding < 0 ? 0 : damsBuilding);
        }

        /// <summary>True when the beaver windows must show only "All task slots are busy".</summary>
        public static bool SlotsFullMessage(int freeSlots)
        {
            return freeSlots < 1;
        }

        public static int Free(int total, int used)
        {
            return used >= total ? 0 : total - used;
        }

        /// <summary>The most beavers a task may take (limit 0 or less = no limit).</summary>
        public static int MaxBeavers(int freeBeavers, int limit)
        {
            return limit > 0 && limit < freeBeavers ? limit : freeBeavers;
        }
    }
}
