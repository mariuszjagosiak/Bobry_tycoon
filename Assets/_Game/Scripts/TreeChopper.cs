using UnityEngine;

namespace BeaverTown
{
    /// <summary>The chopping logic: starts on tap, counts down, then gives wood.</summary>
    public class TreeChopper : MonoBehaviour
    {
        GameBalanceData data;
        WoodWallet wallet;
        BeaverAnimator beaver;
        Renderer[] tapRenderers;

        bool chopping;
        float progress; // 0 = just started, 1 = done

        public void Init(GameBalanceData balance, WoodWallet woodWallet, BeaverAnimator beaverAnimator,
                         Renderer[] tapArea)
        {
            data = balance;
            wallet = woodWallet;
            beaver = beaverAnimator;
            tapRenderers = tapArea;
        }

        /// <summary>True while a chop is running.</summary>
        public bool IsChopping => chopping;

        /// <summary>Seconds left until the wood is added (0 when not chopping).</summary>
        public float RemainingSeconds => chopping ? (1f - progress) * Mathf.Max(0.01f, data.chopDurationSeconds) : 0f;

        /// <summary>Top center of the tree in world space (used to place the timer text).</summary>
        public Vector3 TopCenter
        {
            get
            {
                Bounds area = GetArea();
                return new Vector3(area.center.x, area.max.y, area.center.z);
            }
        }

        /// <summary>True if the world point is on the tree (a bit of extra room makes tapping easier).</summary>
        public bool Contains(Vector2 worldPoint)
        {
            if (tapRenderers == null || tapRenderers.Length == 0) return false;
            Bounds area = GetArea();
            area.Expand(0.2f);
            return area.Contains(new Vector3(worldPoint.x, worldPoint.y, area.center.z));
        }

        Bounds GetArea()
        {
            Bounds area = tapRenderers[0].bounds;
            for (int i = 1; i < tapRenderers.Length; i++) area.Encapsulate(tapRenderers[i].bounds);
            return area;
        }

        /// <summary>Starts one chop. Ignored if the beaver is already chopping.</summary>
        public void StartChop()
        {
            if (chopping) return;
            chopping = true;
            progress = 0f;
            beaver.SetChopping(true);
        }

        void Update()
        {
            if (!chopping) return;

            // The duration is read every frame, so you can tweak it live in the asset.
            progress += Time.deltaTime / Mathf.Max(0.01f, data.chopDurationSeconds);

            if (progress >= 1f) FinishChop();
        }

        void FinishChop()
        {
            chopping = false;
            progress = 0f;
            beaver.SetChopping(false);
            wallet.Add(data.woodPerChop);
        }
    }
}
