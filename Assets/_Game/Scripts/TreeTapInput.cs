using UnityEngine;

namespace BeaverTown
{
    /// <summary>Starts chopping when the player taps the tree.</summary>
    public class TreeTapInput : MonoBehaviour
    {
        [Tooltip("Leave empty to use the camera tagged MainCamera.")]
        [SerializeField] Camera gameCamera;
        [SerializeField] TreeChopper chopper;

        public void Init(Camera camera, TreeChopper treeChopper)
        {
            gameCamera = camera;
            chopper = treeChopper;
        }

        void Update()
        {
            if (chopper == null) return;
            Camera cam = gameCamera != null ? gameCamera : Camera.main;
            if (TapInput.TryGetTap(cam, out Vector2 point) && chopper.Contains(point))
                chopper.StartChop();
        }
    }
}
