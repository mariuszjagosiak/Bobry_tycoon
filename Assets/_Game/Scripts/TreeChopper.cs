using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// The forest tap area (the tree). It does not chop any more: a tap on it opens the window for
    /// sending beavers. The class name and the fields stay as they are, so the baked Main scene still
    /// works (the scene file must not be edited by hand).
    /// </summary>
    public class TreeChopper : MonoBehaviour
    {
        // Kept so the baked scene keeps its references. Not used by the trip system.
        [SerializeField] GameBalanceData balance;
        [SerializeField] WoodWallet wallet;
        [SerializeField] BeaverAnimator beaver;

        [Tooltip("The parts of the tree that react to a tap.")]
        [SerializeField] Renderer[] tapRenderers;

        public void Init(GameBalanceData balanceData, WoodWallet woodWallet, BeaverAnimator beaverAnimator,
                         Renderer[] tapArea)
        {
            balance = balanceData;
            wallet = woodWallet;
            beaver = beaverAnimator;
            tapRenderers = tapArea;
        }

        /// <summary>True if the world point is on the tree (a bit of extra room makes tapping easier).</summary>
        public bool Contains(Vector2 worldPoint)
        {
            if (tapRenderers == null || tapRenderers.Length == 0 || tapRenderers[0] == null) return false;
            Bounds area = tapRenderers[0].bounds;
            for (int i = 1; i < tapRenderers.Length; i++)
            {
                if (tapRenderers[i] != null) area.Encapsulate(tapRenderers[i].bounds);
            }
            area.Expand(0.2f);
            return area.Contains(new Vector3(worldPoint.x, worldPoint.y, area.center.z));
        }
    }
}
