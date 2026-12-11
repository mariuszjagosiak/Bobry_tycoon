using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Builds the first playable scene from simple shapes when the game starts:
    /// meadow, river, one tree, one beaver, progress bar and the wood counter.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] GameBalanceData balance;

        // Colors of the placeholder art.
        static readonly Color MeadowGreen = new Color(0.36f, 0.68f, 0.31f);
        static readonly Color RiverBlue = new Color(0.25f, 0.55f, 0.85f);
        static readonly Color BankSand = new Color(0.85f, 0.78f, 0.5f);
        static readonly Color TrunkBrown = new Color(0.4f, 0.25f, 0.12f);
        static readonly Color LeafGreen = new Color(0.15f, 0.5f, 0.2f);
        static readonly Color BeaverBrown = new Color(0.58f, 0.37f, 0.18f);
        static readonly Color BeaverDark = new Color(0.33f, 0.2f, 0.1f);

        void Awake()
        {
            if (balance == null)
            {
                Debug.LogWarning("GameBootstrap: no balance asset assigned, using default numbers.");
                balance = ScriptableObject.CreateInstance<GameBalanceData>();
            }

            Camera gameCamera = SetupCamera();
            var wallet = new WoodWallet();

            var world = new GameObject("World").transform;
            BuildBackground(world);
            Renderer[] treeParts = BuildTree(world, out Vector2 treeBase);
            BeaverAnimator beaver = BuildBeaver(world);
            beaver.Init(balance);
            ProgressBar bar = ProgressBar.Create(world, new Vector2(treeBase.x, treeBase.y - 0.7f),
                                                 new Vector2(2.6f, 0.35f), 20);

            var chopper = gameObject.AddComponent<TreeChopper>();
            chopper.Init(balance, wallet, beaver, bar, treeParts);

            var tapInput = gameObject.AddComponent<TreeTapInput>();
            tapInput.Init(gameCamera, chopper);

            var counter = gameObject.AddComponent<WoodCounterUI>();
            counter.Init(wallet);
        }

        static Camera SetupCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camObject = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camObject.AddComponent<Camera>();
                camObject.transform.position = new Vector3(0f, 0f, -10f);
            }
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            return cam;
        }

        static void BuildBackground(Transform parent)
        {
            // Meadow fills the whole screen, then the sand bank and the river lie over its lower part.
            ShapeFactory.Create("Meadow", parent, ShapeFactory.Square, MeadowGreen,
                Vector2.zero, new Vector2(60f, 30f), 0);
            ShapeFactory.Create("RiverBank", parent, ShapeFactory.Square, BankSand,
                new Vector2(0f, -3.0f), new Vector2(60f, 0.5f), 1);
            ShapeFactory.Create("River", parent, ShapeFactory.Square, RiverBlue,
                new Vector2(0f, -4.2f), new Vector2(60f, 2.0f), 2);
        }

        // Returns the parts that can be tapped (trunk and crown).
        static Renderer[] BuildTree(Transform parent, out Vector2 treeBase)
        {
            treeBase = new Vector2(-1.8f, -1.6f);
            var tree = new GameObject("Tree").transform;
            tree.SetParent(parent, false);
            tree.localPosition = treeBase;

            SpriteRenderer trunk = ShapeFactory.Create("Trunk", tree, ShapeFactory.Square, TrunkBrown,
                new Vector2(0f, 1.2f), new Vector2(0.9f, 2.4f), 3);
            SpriteRenderer crown = ShapeFactory.Create("Crown", tree, ShapeFactory.Circle, LeafGreen,
                new Vector2(0f, 3.3f), new Vector2(3.4f, 3.4f), 4);
            return new Renderer[] { trunk, crown };
        }

        static BeaverAnimator BuildBeaver(Transform parent)
        {
            // The beaver's origin is at its feet, so it rocks around the ground point.
            var beaver = new GameObject("Beaver");
            beaver.transform.SetParent(parent, false);
            beaver.transform.localPosition = new Vector3(-0.3f, -1.95f, 0f);

            Transform t = beaver.transform;
            ShapeFactory.Create("Tail", t, ShapeFactory.Circle, BeaverDark,
                new Vector2(0.95f, 0.25f), new Vector2(0.9f, 0.35f), 6);
            ShapeFactory.Create("Body", t, ShapeFactory.Circle, BeaverBrown,
                new Vector2(0f, 0.5f), new Vector2(1.5f, 1.0f), 7);
            ShapeFactory.Create("Head", t, ShapeFactory.Circle, BeaverBrown,
                new Vector2(-0.55f, 0.85f), new Vector2(0.7f, 0.65f), 8);
            ShapeFactory.Create("Eye", t, ShapeFactory.Circle, Color.black,
                new Vector2(-0.7f, 0.95f), new Vector2(0.13f, 0.13f), 9);

            return beaver.AddComponent<BeaverAnimator>();
        }
    }
}
