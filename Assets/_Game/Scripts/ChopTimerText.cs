using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>Shows the remaining chop time. Hidden when nothing is being chopped.</summary>
    public class ChopTimerText : MonoBehaviour
    {
        [SerializeField] TreeChopper chopper;
        [SerializeField] Text label;

        public void Init(TreeChopper treeChopper, Text text)
        {
            chopper = treeChopper;
            label = text;
        }

        void Start()
        {
            // In the editor the text is visible (so you can move it); in the game it starts hidden.
            if (label != null) label.enabled = false;
        }

        void Update()
        {
            if (chopper == null || label == null) return;

            bool show = chopper.IsChopping;
            if (label.enabled != show) label.enabled = show;
            if (show) label.text = TimeFormatter.Format(chopper.RemainingSeconds);
        }
    }
}
