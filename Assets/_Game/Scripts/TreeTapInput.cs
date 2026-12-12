using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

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

        // True if the pointer is on a clickable part of the screen interface.
        static bool IsOverButton()
        {
            EventSystem events = EventSystem.current;
            Pointer pointer = Pointer.current;
            if (events == null || pointer == null) return false;
            var data = new PointerEventData(events) { position = pointer.position.ReadValue() };
            var hits = new List<RaycastResult>();
            events.RaycastAll(data, hits);
            return hits.Count > 0;
        }

        void Update()
        {
            if (chopper == null) return;
            // While a window is open, taps do not reach the forest.
            if (TripWindows.IsOpen || ProgressUI.IsOpen || MarketUI.IsOpen) return;

            Camera cam = gameCamera != null ? gameCamera : Camera.main;
            if (!TapInput.TryGetTap(cam, out Vector2 point)) return;
            if (IsOverButton()) return; // "Orders" and "Market" lie over the dam area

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
