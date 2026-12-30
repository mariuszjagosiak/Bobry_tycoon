using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace BeaverTown
{
    /// <summary>
    /// Reads taps in the forest. A tap on a trip line opens the boost window,
    /// a tap on a bridge or its sign opens the window of that bridge, a tap on the tree opens the window for sending beavers. A tap speeds up nothing.
    /// </summary>
    public class WorldTapInput : MonoBehaviour
    {
        [Tooltip("Leave empty to use the camera tagged MainCamera.")]
        [SerializeField] Camera gameCamera;
        [SerializeField, FormerlySerializedAs("chopper")] ForestTapArea forestArea;

        readonly List<TapCandidate> candidates = new List<TapCandidate>();

        VillageUI villageUi;

        VillageUI Village()
        {
            if (villageUi == null) villageUi = FindAnyObjectByType<VillageUI>();
            return villageUi;
        }

        void AddTrees(Vector2 point, float reach)
        {
            if (TappableTree.All.Count == 0) // the old scene tree
            {
                candidates.Add(new TapCandidate(0, forestArea.Contains(point), forestArea));
                return;
            }
            foreach (TappableTree tree in TappableTree.All)
                candidates.Add(new TapCandidate(tree.Order, tree.Hits(point, reach), forestArea));
        }

        public void Init(Camera camera, ForestTapArea tapArea)
        {
            gameCamera = camera;
            forestArea = tapArea;
        }

        void Update()
        {
            if (forestArea == null) return;
            if (Blocked) return;

            Camera cam = gameCamera != null ? gameCamera : Camera.main;
            if (!TapInput.TryGetTap(cam, out Vector2 point)) return;

            TripWindows windows = TripWindows.Instance;
            if (windows == null) return; // the game is not ready yet

            // The trip lines are texts over everything, so they come first.
            TripListText lines = TripListText.Instance;
            if (lines != null && lines.TryGetTripAt(point, out Trip trip))
            {
                windows.ShowBoost(trip);
                return;
            }

            // Then the objects, the one drawn highest first.
            float reach = SmoothWorld.Instance != null ? SmoothWorld.Instance.Config.tapReach : 0.1f;
            candidates.Clear();
            BridgeVisuals.AddTapCandidates(point, reach, candidates);
            VillageVisuals.AddTapCandidates(point, reach, candidates);
            AddTrees(point, reach);
            object top = TapPick.Top(candidates);
            Open(top);
        }

        /// <summary>While a window is open, taps do not reach the map.</summary>
        public static bool Blocked =>
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            DevView.UiHidden || // no window may open unseen
#endif
            TripWindows.IsOpen || ProgressUI.IsOpen || MarketUI.IsOpen || StorageUI.IsOpen || VillageUI.IsOpen;

        /// <summary>What a tap on this object opens (a tap on the map itself, null, opens nothing). The scenarios use it too.</summary>
        public static void Open(object top)
        {
            if (top == null || Blocked) return;
            TripWindows windows = TripWindows.Instance;
            if (windows == null) return; // the game is not ready yet
            VillageUI village = FindAnyObjectByType<VillageUI>();
            if (top is BridgeManager bridge) windows.ShowBridge(bridge);
            else if (top is VillageVisuals.PlotSpot plot) village?.ShowPlot(plot.def);
            else if (top is VillageVisuals.LodgeSpot) village?.ShowLodge();
            else if (top is VillageVisuals.SourceSpot nursery && nursery.def.id == ForesterManager.PlaceId) village?.ShowForester();
            else if (top is VillageVisuals.SourceSpot source)
            {
                if (VillageVisuals.Fetches(source.def)) windows.ShowSend(source.def.goods);
                else village?.ShowSource(source.def);
            }
            else windows.ShowSend(ResourceType.Wood); // the forest
        }
    }
}
