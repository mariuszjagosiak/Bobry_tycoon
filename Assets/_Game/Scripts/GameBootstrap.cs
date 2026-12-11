using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Builds the first playable scene when the game starts: meadow and river (colored shapes),
    /// one pixel art tree, one pixel art beaver, progress bar and the wood counter.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] GameBalanceData balance;

        [Header("Pixel art (optional: colored shapes are used if empty)")]
        [SerializeField] Sprite treeSprite = null;
        [SerializeField] Sprite beaverSprite = null;

        // Both sprites are 48x48 pixels with 48 pixels per unit (1 unit), so one scale fits both.
        // 4 means each sprite is drawn 4 world units tall (9 screen pixels per art pixel at 1080p).
        const float SpriteScale = 4f;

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
            Renderer[] treeParts = BuildTree(world, treeSprite, out Vector2 treeBase);
            BeaverAnimator beaver = BuildBeaver(world, beaverSprite);
            beaver.Init(balance);
            ProgressBar bar = ProgressBar.Create(world, new Vector2(treeBase.x, treeBase.y - 0.5f),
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

        // Returns the parts that can be tapped. Uses the pixel art sprite if there is one,
        // otherwise falls back to the simple colored shapes.
        static Renderer[] BuildTree(Transform parent, Sprite sprite, out Vector2 treeBase)
        {
            treeBase = sprite != null ? new Vector2(-2.2f, -1.4f) : new Vector2(-1.8f, -1.6f);
            var tree = new GameObject("Tree").transform;
            tree.SetParent(parent, false);
            tree.localPosition = treeBase;

            if (sprite != null)
            {
                // The sprite pivot is at the bottom center, so the tree stands on the base point.
                SpriteRenderer art = ShapeFactory.Create("TreeSprite", tree, sprite, Color.white,
                    Vector2.zero, new Vector2(SpriteScale, SpriteScale), 3);
                return new Renderer[] { art };
            }

            SpriteRenderer trunk = ShapeFactory.Create("Trunk", tree, ShapeFactory.Square, TrunkBrown,
                new Vector2(0f, 1.2f), new Vector2(0.9f, 2.4f), 3);
            SpriteRenderer crown = ShapeFactory.Create("Crown", tree, ShapeFactory.Circle, LeafGreen,
                new Vector2(0f, 3.3f), new Vector2(3.4f, 3.4f), 4);
            return new Renderer[] { trunk, crown };
        }

        static BeaverAnimator BuildBeaver(Transform parent, Sprite sprite)
        {
            // The beaver's origin is at its feet, so it rocks around the ground point.
            var beaver = new GameObject("Beaver");
            beaver.transform.SetParent(parent, false);
            Transform t = beaver.transform;

            if (sprite != null)
            {
                // Drawn in front of the tree (higher sorting order than the tree's 3).
                t.localPosition = new Vector3(0.4f, -1.9f, 0f);
                ShapeFactory.Create("BeaverSprite", t, sprite, Color.white,
                    Vector2.zero, new Vector2(SpriteScale, SpriteScale), 7);
                return beaver.AddComponent<BeaverAnimator>();
            }

            t.localPosition = new Vector3(-0.3f, -1.95f, 0f);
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
