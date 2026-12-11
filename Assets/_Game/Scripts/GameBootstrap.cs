using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BeaverTown
{
    /// <summary>
    /// Builds the first playable scene when the game starts: meadow and river (colored shapes),
    /// one pixel art tree, one pixel art beaver, the chop timer and the wood counter.
    /// Also sets up the Pixel Perfect Camera.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] GameBalanceData balance;

        [Header("Pixel art (optional: colored shapes are used if empty)")]
        [SerializeField] Sprite treeSprite = null;
        [SerializeField] Sprite beaverSprite = null;

        [Header("Prepared for later, not used yet")]
        [SerializeField] Sprite treeSpriteB = null;

        /// <summary>The spare tree sprite (not drawn in the scene yet).</summary>
        public Sprite SpareTreeSprite => treeSpriteB;

        // Pixel art grid: 48 art pixels = 1 world unit, the screen is 480x270 art pixels.
        // All sprites are drawn at scale 1, so one art pixel is one grid pixel.
        const int PixelsPerUnit = 48;
        const int ReferenceWidth = 480;
        const int ReferenceHeight = 270;

        // Layout in world units. The view is 10 x 5.625 units: x from -5 to 5, y from -2.8125 to 2.8125.
        static readonly Vector2 TreeSpritePosition = new Vector2(-0.8f, -1.0f);  // tree feet
        static readonly Vector2 TreeShapesPosition = new Vector2(-0.8f, -1.0f);  // fallback shapes
        static readonly Vector2 BeaverOffsetFromTree = new Vector2(0.45f, -0.15f); // right of trunk, a bit lower = in front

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
            BeaverAnimator beaver = BuildBeaver(world, beaverSprite, treeBase + BeaverOffsetFromTree);
            beaver.Init(balance);

            var chopper = gameObject.AddComponent<TreeChopper>();
            chopper.Init(balance, wallet, beaver, treeParts);

            var tapInput = gameObject.AddComponent<TreeTapInput>();
            tapInput.Init(gameCamera, chopper);

            var timer = gameObject.AddComponent<ChopTimerText>();
            timer.Init(chopper, gameCamera);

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
            // Half of the reference height in world units (the Pixel Perfect Camera sets this too).
            cam.orthographicSize = ReferenceHeight / (2f * PixelsPerUnit);

            // Pixel Perfect Camera (URP 2D), added from code so the scene file stays simple.
            var pixelPerfect = cam.GetComponent<PixelPerfectCamera>();
            if (pixelPerfect == null) pixelPerfect = cam.gameObject.AddComponent<PixelPerfectCamera>();
            pixelPerfect.assetsPPU = PixelsPerUnit;
            pixelPerfect.refResolutionX = ReferenceWidth;
            pixelPerfect.refResolutionY = ReferenceHeight;
            pixelPerfect.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture; // "Upscale Render Texture" on
            pixelPerfect.cropFrame = PixelPerfectCamera.CropFrame.None;
            return cam;
        }

        static void BuildBackground(Transform parent)
        {
            // Meadow fills the whole screen. Below it: a thin sand bank and the river to the bottom edge.
            ShapeFactory.Create("Meadow", parent, ShapeFactory.Square, MeadowGreen,
                Vector2.zero, new Vector2(60f, 30f), 0);
            ShapeFactory.Create("RiverBank", parent, ShapeFactory.Square, BankSand,
                new Vector2(0f, -1.7f), new Vector2(60f, 0.2f), 1);   // y from -1.8 to -1.6
            ShapeFactory.Create("River", parent, ShapeFactory.Square, RiverBlue,
                new Vector2(0f, -2.9f), new Vector2(60f, 2.2f), 2);   // y from -4.0 to -1.8
        }

        // Returns the parts that can be tapped. Uses the pixel art sprite if there is one,
        // otherwise falls back to the simple colored shapes.
        static Renderer[] BuildTree(Transform parent, Sprite sprite, out Vector2 treeBase)
        {
            treeBase = sprite != null ? TreeSpritePosition : TreeShapesPosition;
            var tree = new GameObject("Tree").transform;
            tree.SetParent(parent, false);
            tree.localPosition = treeBase;

            if (sprite != null)
            {
                // The sprite pivot is at the bottom center, so the tree stands on the base point.
                SpriteRenderer art = ShapeFactory.Create("TreeSprite", tree, sprite, Color.white,
                    Vector2.zero, Vector2.one, 3);
                return new Renderer[] { art };
            }

            SpriteRenderer trunk = ShapeFactory.Create("Trunk", tree, ShapeFactory.Square, TrunkBrown,
                new Vector2(0f, 0.45f), new Vector2(0.35f, 0.9f), 3);
            SpriteRenderer crown = ShapeFactory.Create("Crown", tree, ShapeFactory.Circle, LeafGreen,
                new Vector2(0f, 1.3f), new Vector2(1.4f, 1.4f), 4);
            return new Renderer[] { trunk, crown };
        }

        static BeaverAnimator BuildBeaver(Transform parent, Sprite sprite, Vector2 position)
        {
            // The beaver's origin is at its feet, so it rocks around the ground point.
            var beaver = new GameObject("Beaver");
            beaver.transform.SetParent(parent, false);
            beaver.transform.localPosition = position;
            Transform t = beaver.transform;

            if (sprite != null)
            {
                // Drawn in front of the tree (higher sorting order than the tree's 3).
                ShapeFactory.Create("BeaverSprite", t, sprite, Color.white, Vector2.zero, Vector2.one, 7);
                return beaver.AddComponent<BeaverAnimator>();
            }

            ShapeFactory.Create("Tail", t, ShapeFactory.Circle, BeaverDark,
                new Vector2(0.4f, 0.1f), new Vector2(0.4f, 0.15f), 6);
            ShapeFactory.Create("Body", t, ShapeFactory.Circle, BeaverBrown,
                new Vector2(0f, 0.22f), new Vector2(0.7f, 0.45f), 7);
            ShapeFactory.Create("Head", t, ShapeFactory.Circle, BeaverBrown,
                new Vector2(-0.25f, 0.38f), new Vector2(0.32f, 0.3f), 8);
            ShapeFactory.Create("Eye", t, ShapeFactory.Circle, Color.black,
                new Vector2(-0.32f, 0.42f), new Vector2(0.06f, 0.06f), 9);

            return beaver.AddComponent<BeaverAnimator>();
        }
    }
}
