using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// Builds the whole first scene (meadow, river, tree, beaver, texts, logic) under one "World" object.
    /// Used by GameBootstrap (when the scene is empty) and by the "Tools/Bake Main Scene" editor command.
    /// </summary>
    public static class SceneBuilder
    {
        public const string WorldName = "World";

        // Pixel art grid: 48 art pixels = 1 world unit, the screen is 480x270 art pixels.
        // All sprites are drawn at scale 1, so one art pixel is one grid pixel.
        const int PixelsPerUnit = 48;
        const int ReferenceWidth = 480;
        const int ReferenceHeight = 270;

        // Layout in world units. The view is 10 x 5.625 units: x from -5 to 5, y from -2.8125 to 2.8125.
        static readonly Vector2 TreePosition = new Vector2(-0.8f, -1.0f);          // tree feet
        static readonly Vector2 BeaverOffsetFromTree = new Vector2(0.45f, -0.15f); // right of trunk, a bit lower = in front
        static readonly Vector2 WoodTextPosition = new Vector2(0f, 2.7f);          // top center

        // Colors of the placeholder art.
        static readonly Color MeadowGreen = new Color(0.36f, 0.68f, 0.31f);
        static readonly Color RiverBlue = new Color(0.25f, 0.55f, 0.85f);
        static readonly Color BankSand = new Color(0.85f, 0.78f, 0.5f);
        static readonly Color TrunkBrown = new Color(0.4f, 0.25f, 0.12f);
        static readonly Color LeafGreen = new Color(0.15f, 0.5f, 0.2f);
        static readonly Color BeaverBrown = new Color(0.58f, 0.37f, 0.18f);
        static readonly Color BeaverDark = new Color(0.33f, 0.2f, 0.1f);

        /// <summary>Builds everything and returns the "World" object. Sprites may be null (colored shapes are used then).</summary>
        public static GameObject Build(GameBalanceData balance, Sprite treeSprite, Sprite beaverSprite, Camera camera)
        {
            Camera gameCamera = SetupCamera(camera);

            var world = new GameObject(WorldName).transform;
            BuildBackground(world);

            // Wood wallet (the amount of wood).
            var wallet = new GameObject("WoodWallet").AddComponent<WoodWallet>();
            wallet.transform.SetParent(world, false);

            // Beaver.
            BeaverAnimator beaver = BuildBeaver(world, beaverSprite, TreePosition + BeaverOffsetFromTree);
            beaver.Init(balance);

            // Tree = the forest tap area, with the list of trips above its crown.
            Transform tree = BuildTree(world, treeSprite, out Renderer[] treeParts, out Vector2 crownTop);
            var forestArea = tree.gameObject.AddComponent<ForestTapArea>();
            forestArea.Init(balance, wallet, beaver, treeParts);

            var tapInput = tree.gameObject.AddComponent<WorldTapInput>();
            tapInput.Init(gameCamera, forestArea);

            // Trip list: the first line sits just above the highest point of the crown (more lines go below it). You can move it in the Scene view.
            Text timerText = WorldText.CreateLegacy(tree, "TripListText", crownTop + new Vector2(0f, 0.06f),
                new Vector2(64f, 14f), new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "3 beavers 4:12");
            timerText.gameObject.AddComponent<TripListText>().Init(forestArea, timerText);

            // Wood counter: top center of the view, same font, outline and color as the trip list.
            Text woodText = WorldText.CreateLegacy(world, "WoodText", WoodTextPosition,
                new Vector2(200f, 20f), new Vector2(0.5f, 1f), TextAnchor.UpperCenter, 16, "Wood: 0");
            woodText.gameObject.AddComponent<WoodCounterUI>().Init(wallet, woodText);

            return world.gameObject;
        }

        /// <summary>Makes sure the camera is orthographic and has the Pixel Perfect Camera (URP 2D).</summary>
        public static Camera SetupCamera(Camera cam)
        {
            if (cam == null)
            {
                var camObject = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camObject.AddComponent<Camera>();
                camObject.transform.position = new Vector3(0f, 0f, -10f);
            }
            cam.orthographic = true;
            // Half of the reference height in world units (the Pixel Perfect Camera sets this too).
            cam.orthographicSize = ReferenceHeight / (2f * PixelsPerUnit);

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

        // Returns the Tree object. treeParts = what reacts to taps, crownTop = highest point of the tree (local).
        static Transform BuildTree(Transform parent, Sprite sprite, out Renderer[] treeParts, out Vector2 crownTop)
        {
            var tree = new GameObject("Tree").transform;
            tree.SetParent(parent, false);
            tree.localPosition = TreePosition;

            if (sprite != null)
            {
                // The sprite pivot is at the bottom center, so the tree stands on its base point.
                SpriteRenderer art = ShapeFactory.Create("TreeSprite", tree, sprite, Color.white,
                    Vector2.zero, Vector2.one, 3);
                treeParts = new Renderer[] { art };
                Bounds b = sprite.bounds; // local bounds around the pivot, only the visible pixels
                crownTop = new Vector2(b.center.x, b.max.y);
                return tree;
            }

            SpriteRenderer trunk = ShapeFactory.Create("Trunk", tree, ShapeFactory.Square, TrunkBrown,
                new Vector2(0f, 0.45f), new Vector2(0.35f, 0.9f), 3);
            SpriteRenderer crown = ShapeFactory.Create("Crown", tree, ShapeFactory.Circle, LeafGreen,
                new Vector2(0f, 1.3f), new Vector2(1.4f, 1.4f), 4);
            treeParts = new Renderer[] { trunk, crown };
            crownTop = new Vector2(0f, 2.0f);
            return tree;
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
