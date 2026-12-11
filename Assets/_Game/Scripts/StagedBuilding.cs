using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// A building that grows in stages. Each stage is one object (a group of shapes now, a picture later),
    /// in the order they appear. SetStage(k) shows the first k of them; a new one pops up with a short effect.
    /// Not tied to any building: another building only gives its own list of stage objects.
    /// </summary>
    public class StagedBuilding : MonoBehaviour
    {
        const float PopSeconds = 0.3f;

        readonly List<Transform> stages = new List<Transform>();
        readonly List<float> popStart = new List<float>();
        int shown;

        public int StageCount => stages.Count;
        public int ShownStages => shown;

        /// <summary>Gives the stage objects in building order. All start hidden.</summary>
        public void SetStages(IList<Transform> stageObjects)
        {
            stages.Clear();
            popStart.Clear();
            foreach (Transform t in stageObjects)
            {
                stages.Add(t);
                popStart.Add(-1f);
                t.gameObject.SetActive(false);
            }
            shown = 0;
        }

        /// <summary>Shows the first stage objects. animate = false jumps there at once (for example at the start of the game).</summary>
        public void SetStage(int stage, bool animate)
        {
            stage = Mathf.Clamp(stage, 0, stages.Count);
            for (int i = 0; i < stages.Count; i++)
            {
                bool on = i < stage;
                if (stages[i].gameObject.activeSelf == on) continue;

                stages[i].gameObject.SetActive(on);
                stages[i].localScale = Vector3.one;
                if (on && animate)
                {
                    popStart[i] = Time.time;
                    stages[i].localScale = Vector3.zero;
                }
            }
            shown = stage;
        }

        void Update()
        {
            for (int i = 0; i < stages.Count; i++)
            {
                if (popStart[i] < 0f) continue;

                float t = (Time.time - popStart[i]) / PopSeconds;
                if (t >= 1f)
                {
                    stages[i].localScale = Vector3.one;
                    popStart[i] = -1f;
                    continue;
                }
                // Grows a bit too big and settles ("pop").
                float overshoot = 1.70158f;
                float u = t - 1f;
                float scale = 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
                stages[i].localScale = new Vector3(scale, scale, 1f);
            }
        }
    }
}
