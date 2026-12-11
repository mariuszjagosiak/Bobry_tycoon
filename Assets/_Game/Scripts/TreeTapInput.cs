using UnityEngine;

namespace BeaverTown
{
    /// <summary>Speeds up the chopping when the player taps the tree.</summary>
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
            // While the welcome window is open, taps do not reach the tree.
            if (OfflineWelcomePopup.IsOpen) return;

            Camera cam = gameCamera != null ? gameCamera : Camera.main;
            if (TapInput.TryGetTap(cam, out Vector2 point) && chopper.Contains(point))
                chopper.Tap();
        }
    }
}
