using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// The beaver chops all the time: when one chop is done, wood is added and the next chop starts.
    /// A tap on the tree makes the current chop shorter.
    /// </summary>
    public class TreeChopper : MonoBehaviour
    {
        [SerializeField] GameBalanceData balance;
        [SerializeField] WoodWallet wallet;
        [SerializeField] BeaverAnimator beaver;
        [Tooltip("The parts of the tree that react to a tap.")]
        [SerializeField] Renderer[] tapRenderers;

        bool chopping;
        float progress; // 0 = chop just started, 1 = chop done

        public void Init(GameBalanceData balanceData, WoodWallet woodWallet, BeaverAnimator beaverAnimator,
                         Renderer[] tapArea)
        {
            balance = balanceData;
            wallet = woodWallet;
            beaver = beaverAnimator;
            tapRenderers = tapArea;
        }

        /// <summary>True while the beaver is chopping (all the time after the game has started).</summary>
        public bool IsChopping => chopping;

        /// <summary>Seconds left until the current chop is done.</summary>
        public float RemainingSeconds =>
            chopping ? (1f - progress) * Mathf.Max(0.01f, balance.chopDurationSeconds) : 0f;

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

        // Start runs after GameBootstrap.Awake, so the save is already loaded when chopping begins.
        void Start()
        {
            StartChopping();
        }

        /// <summary>Starts the endless chopping. Does nothing if it already runs.</summary>
        public void StartChopping()
        {
            if (chopping || balance == null) return;
            chopping = true;
            progress = 0f;
            if (beaver != null) beaver.SetChopping(true);
        }

        /// <summary>A tap on the tree: takes tapReductionSeconds off the current chop.</summary>
        public void Tap()
        {
            if (!chopping) return;
            Advance(balance.tapReductionSeconds);
        }

        void Update()
        {
            if (!chopping) return;
            Advance(Time.deltaTime);
        }

        // Moves the current chop forward. Every finished chop gives wood and the next one starts at once.
        void Advance(float seconds)
        {
            // The duration is read every time, so you can tweak it live in the asset.
            progress += seconds / Mathf.Max(0.01f, balance.chopDurationSeconds);
            if (progress < 1f) return;

            int finished = Mathf.Min(Mathf.FloorToInt(progress), 100000);
            progress -= finished;
            if (progress < 0f) progress = 0f;
            if (wallet != null) wallet.Add(finished * balance.woodPerChop);
        }
    }
}
