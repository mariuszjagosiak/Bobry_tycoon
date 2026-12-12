using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Reads taps in the forest. A tap on a trip line opens the boost window,
    /// a tap on a bridge or its sign opens the window of that bridge, a tap on the tree opens the window for sending beavers. A tap speeds up nothing.
    /// </summary>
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
            // While a window is open, taps do not reach the forest.
            if (TripWindows.IsOpen || ProgressUI.IsOpen || MarketUI.IsOpen) return;

            Camera cam = gameCamera != null ? gameCamera : Camera.main;
            if (!TapInput.TryGetTap(cam, out Vector2 point)) return;

            TripWindows windows = TripWindows.Instance;
            if (windows == null) return; // the game is not ready yet

            // The trip lines are drawn over the tree, so they come first.
            ChopTimerText lines = ChopTimerText.Instance;
            if (lines != null && lines.TryGetTripAt(point, out Trip trip))
                windows.ShowBoost(trip);
            else if (BridgeVisuals.BridgeAt(point) is BridgeManager bridge && bridge != null)
                windows.ShowBridge(bridge);
            else if (chopper.Contains(point))
                windows.ShowSend();
        }
    }
}
