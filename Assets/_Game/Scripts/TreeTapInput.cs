using System.Collections.Generic;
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

        readonly List<TapCandidate> candidates = new List<TapCandidate>();

        void AddTrees(Vector2 point, float reach)
        {
            if (TappableTree.All.Count == 0) // the old scene tree
            {
                candidates.Add(new TapCandidate(0, chopper.Contains(point), chopper));
                return;
            }
            foreach (TappableTree tree in TappableTree.All)
                candidates.Add(new TapCandidate(tree.Order, tree.Hits(point, reach), chopper));
        }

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

            // The trip lines are texts over everything, so they come first.
            ChopTimerText lines = ChopTimerText.Instance;
            if (lines != null && lines.TryGetTripAt(point, out Trip trip))
            {
                windows.ShowBoost(trip);
                return;
            }

            // Then the objects, the one drawn highest first.
            float reach = SmoothWorld.Instance != null ? SmoothWorld.Instance.Config.tapReach : 0.1f;
            candidates.Clear();
            BridgeVisuals.AddTapCandidates(point, reach, candidates);
            AddTrees(point, reach);
            object top = TapPick.Top(candidates);
            if (top is BridgeManager bridge) windows.ShowBridge(bridge);
            else if (top != null) windows.ShowSend();
        }
    }
}
