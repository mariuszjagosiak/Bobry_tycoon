using UnityEngine;

namespace BeaverTown
{
    /// <summary>The chopping logic: starts on tap, counts down, then gives wood.</summary>
    public class TreeChopper : MonoBehaviour
    {
        [SerializeField] GameBalanceData balance;
        [SerializeField] WoodWallet wallet;
        [SerializeField] BeaverAnimator beaver;
        [Tooltip("The parts of the tree that react to a tap.")]
        [SerializeField] Renderer[] tapRenderers;

        bool chopping;
        float progress; // 0 = just started, 1 = done

        public void Init(GameBalanceData balanceData, WoodWallet woodWallet, BeaverAnimator beaverAnimator,
                         Renderer[] tapArea)
        {
            balance = balanceData;
            wallet = woodWallet;
            beaver = beaverAnimator;
            tapRenderers = tapArea;
        }

        /// <summary>True while a chop is running.</summary>
        public bool IsChopping => chopping;

        /// <summary>Seconds left until the wood is added (0 when not chopping).</summary>
        public float RemainingSeconds => chopping ? (1f - progress) * Mathf.Max(0.01f, balance.chopDurationSeconds) : 0f;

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

        /// <summary>Starts one chop. Ignored if the beaver is already chopping.</summary>
        public void StartChop()
        {
            if (chopping || balance == null) return;
            chopping = true;
            progress = 0f;
            if (beaver != null) beaver.SetChopping(true);
        }

        void Update()
        {
            if (!chopping) return;

            // The duration is read every frame, so you can tweak it live in the asset.
            progress += Time.deltaTime / Mathf.Max(0.01f, balance.chopDurationSeconds);

            if (progress >= 1f) FinishChop();
        }

        void FinishChop()
        {
            chopping = false;
            progress = 0f;
            if (beaver != null) beaver.SetChopping(false);
            if (wallet != null) wallet.Add(balance.woodPerChop);
        }
    }
}
