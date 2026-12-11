using UnityEngine;

namespace BeaverTown
{
    /// <summary>Starts chopping when the player taps the tree.</summary>
    public class TreeTapInput : MonoBehaviour
    {
        Camera gameCamera;
        TreeChopper chopper;

        public void Init(Camera camera, TreeChopper treeChopper)
        {
            gameCamera = camera;
            chopper = treeChopper;
        }

        void Update()
        {
            if (TapInput.TryGetTap(gameCamera, out Vector2 point) && chopper.Contains(point))
                chopper.StartChop();
        }
    }
}
