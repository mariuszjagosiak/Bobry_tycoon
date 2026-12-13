using System;
using System.Collections.Generic;

namespace BeaverTown
{
    public enum BuildingState { NotBuilt = 0, Building = 1, Upgrading = 2, Ready = 3 }

    /// <summary>
    /// One research, training or production of a building. It runs in real UTC time and stands still while the
    /// building is being upgraded.
    /// </summary>
    [Serializable]
    public class BuildingTask
    {
        public string id = "";
        /// <summary>When the task was started (UTC seconds).</summary>
        public long startUtc;
        /// <summary>When it ends (only while it is not paused).</summary>
        public long endUtc;
        public long totalSeconds;
        public bool paused;
        /// <summary>The time left (only while it is paused).</summary>
        public long remainingSeconds;

        /// <summary>Seconds left (0..total, so a clock set back cannot make it longer).</summary>
        public double Remaining(double nowUtc)
        {
            double left = paused ? remainingSeconds : endUtc - nowUtc;
            return Math.Max(0.0, Math.Min(left, totalSeconds));
        }

        public BuildingTask Copy()
        {
            return (BuildingTask)MemberwiseClone();
        }
    }

    /// <summary>
    /// The state every building and bridge has (no Unity code, testable outside Unity). While it is being built
    /// or upgraded it cannot be used, and its tasks are paused.
    /// </summary>
    [Serializable]
    public class BuildingData
    {
        /// <summary>The finished level (0 = not built).</summary>
        public int level;
        /// <summary>The level being built (above level while building, else 0).</summary>
        public int targetLevel;
        public List<BuildingTask> tasks = new List<BuildingTask>();

        public BuildingState State => targetLevel > level ? (level > 0 ? BuildingState.Upgrading : BuildingState.Building)
                                      : level > 0 ? BuildingState.Ready : BuildingState.NotBuilt;

        public bool IsUsable => State == BuildingState.Ready;

        /// <summary>The text key that says why the building cannot be used now, or null.</summary>
        public string BlockedKey => State == BuildingState.Building ? "building.underConstruction"
                                    : State == BuildingState.Upgrading ? "building.upgrading" : null;

        public BuildingTask FindTask(string id)
        {
            return tasks.Find(t => t.id == id);
        }

        /// <summary>Starts a task. False if the building cannot be used or the task already runs.</summary>
        public bool TryStartTask(string id, long seconds, double nowUtc)
        {
            if (!IsUsable || string.IsNullOrEmpty(id) || seconds <= 0 || FindTask(id) != null) return false;
            long start = (long)Math.Floor(nowUtc);
            tasks.Add(new BuildingTask { id = id, totalSeconds = seconds, startUtc = start, endUtc = start + seconds });
            return true;
        }

        /// <summary>Stops the clock of the tasks. A task that is already over stays finished.</summary>
        public void PauseTasks(double atUtc)
        {
            foreach (BuildingTask t in tasks)
            {
                if (t.paused || t.endUtc <= atUtc) continue;
                t.remainingSeconds = (long)Math.Ceiling(t.Remaining(atUtc));
                t.paused = true;
                t.endUtc = 0;
            }
        }

        /// <summary>The paused tasks go on: the time left counts from atUtc (the end of the construction).</summary>
        public void ResumeTasks(double atUtc)
        {
            foreach (BuildingTask t in tasks)
            {
                if (!t.paused) continue;
                t.endUtc = (long)Math.Floor(atUtc) + t.remainingSeconds;
                t.remainingSeconds = 0;
                t.paused = false;
            }
        }

        /// <summary>Takes away and returns the tasks that are over.</summary>
        /// <summary>A task of longThreshold seconds or more waits until the time is confirmed.</summary>
        public List<BuildingTask> TakeFinishedTasks(double nowUtc, bool confirmed = true, double longThreshold = double.MaxValue)
        {
            List<BuildingTask> done = tasks.FindAll(t => !t.paused && t.endUtc <= nowUtc && TimeRules.MayCollect(t.totalSeconds, longThreshold, confirmed));
            tasks.RemoveAll(done.Contains);
            return done;
        }

        /// <summary>Fixes ends that are too far in the future (clock set back). True if something changed.</summary>
        public bool NormalizeTasks(double nowUtc)
        {
            bool changed = false;
            foreach (BuildingTask t in tasks)
            {
                if (t.paused || t.endUtc - nowUtc <= t.totalSeconds) continue;
                t.endUtc = (long)Math.Ceiling(nowUtc + t.totalSeconds);
                changed = true;
            }
            return changed;
        }

        protected void CopyTasks()
        {
            tasks = tasks == null ? new List<BuildingTask>() : tasks.ConvertAll(t => t.Copy());
        }
    }
}
