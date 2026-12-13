using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The base of every building and bridge in the game. Ask IsUsable before anything is done with a building;
    /// window buttons of a building are set with ShowOn.
    /// </summary>
    public abstract class BuildingManager : MonoBehaviour
    {
        /// <summary>The saved state of this building.</summary>
        public abstract BuildingData Building { get; }

        public BuildingState State => Building.State;
        public bool IsUsable => Building.IsUsable;

        /// <summary>Called after a task was started or taken away.</summary>
        protected abstract void Save();

        /// <summary>
        /// A research, training or production button. While the building is built or upgraded it is gray and says
        /// so; else it has its own text and canPress decides.
        /// </summary>
        public void ShowOn(Button button, TMP_Text label, string text, bool canPress)
        {
            string blocked = Building.BlockedKey;
            label.text = blocked == null ? text : Texts.Get(blocked);
            button.interactable = IsUsable && canPress;
        }

        /// <summary>The limits of the times (set by the manager).</summary>
        protected virtual double MaxTaskSeconds => double.MaxValue;
        protected virtual double LongTaskSeconds => double.MaxValue;

        public bool TryStartTask(string id, long seconds)
        {
            if (seconds > MaxTaskSeconds) return false;
            if (!Building.TryStartTask(id, seconds, TripManager.NowSeconds())) return false;
            Save();
            return true;
        }

        public List<BuildingTask> TakeFinishedTasks()
        {
            List<BuildingTask> done = Building.TakeFinishedTasks(TripManager.NowSeconds(), GameClock.Confirmed, LongTaskSeconds);
            if (done.Count > 0) Save();
            return done;
        }
    }
}
