using TMPro;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// At Play: the smooth tree and house instead of the pixel tree and the placeholder house. The scene file is
    /// not changed. Runs after SmoothWorld (which moved the village) and before the trips are shown.
    /// </summary>
    public class SmoothVillage : MonoBehaviour
    {
        public void Build()
        {
            SmoothWorld world = SmoothWorld.Instance;
            if (world == null) return;
            WorldConfig config = world.Config;

            float houseHeight = (float)(config.houseHeightInBeavers * SpriteSheetMath.BeaverHeight);
            SwapTree(config);
            PlantMountains(config, world);
            BeaverHouse house = BeaverHouse.Build(world.World, world.HousePosition, houseHeight, config.house);
            if (house != null)
            {
                DepthSorted.Add(house.gameObject);
                // The name of the first house stands over it, as the name of the Great Lodge does.
                SpriteRenderer picture = house.GetComponentInChildren<SpriteRenderer>();
                if (picture != null)
                {
                    TMP_Text name = WorldText.Create(world.World, "BeaverHomeName", Vector2.zero, new Vector2(300f, 40f),
                        new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 16, Texts.Get("building.beaver_home"), false);
                    name.transform.position = house.transform.position + new Vector3(0f, picture.bounds.size.y + 0.05f, 0f);
                }
            }
        }

        // The new picture of the working tree, and the other trees of the forest around it.
        void SwapTree(WorldConfig config)
        {
            ForestTapArea tree = FindAnyObjectByType<ForestTapArea>();
            SpriteRenderer picture = tree != null ? tree.GetComponentInChildren<SpriteRenderer>() : null;
            Texture2D texture = SmoothSprites.Load("tree");
            byte[] alpha = SmoothSprites.Alpha(texture);
            if (picture == null || alpha == null) return;
            if (!SpriteCuts.TryBox(alpha, texture.width, texture.height, 0, texture.width, 40, out PixelBox box)) return;

            // The pivot is the foot of the trunk.
            float baseX = SpriteCuts.BaseX(alpha, texture.width, box, 128, 0.05f);
            var pivot = new Vector2((baseX - box.X) / box.Width, 0f);
            float height = Mathf.Max(0.1f, config.treeHeight);
            picture.sprite = SmoothSprites.Cut(texture, new Rect(box.X, box.Y, box.Width, box.Height), pivot, box.Height / height);
            picture.color = Color.white;
            picture.sortingOrder = 2; // its rank inside the tree (DepthSorted)
            // The offset in the scene was made for the old picture: the new one stands on the tree's own point.
            picture.transform.localPosition = Vector3.zero;

            // The trip list goes above the new crown, all its lines over the leaves' highest point.
            TripListText lines = tree.GetComponentInChildren<TripListText>(true);
            if (lines != null)
            {
                lines.transform.localPosition = new Vector3(0f, height + 0.06f + 2f * TripListText.LineSpacing, 0f);
            }

            // The trip list is a text: it must not be hidden behind nearer objects.
            if (lines != null) lines.transform.SetParent(tree.transform.parent, true);
            DepthSorted.Add(tree.gameObject);
            TappableTree.Add(tree.gameObject, picture, alpha);

            var effects = tree.gameObject.AddComponent<TreeEffects>();
            effects.Init(config.tree, picture, SmoothSprites.Row("leaves", 4));

            BeaverAnimator beaver = FindAnyObjectByType<BeaverAnimator>();
            if (beaver != null) DepthSorted.Add(beaver.gameObject);
            BeaverSpriteAnimator axe = beaver != null ? beaver.GetComponentInChildren<BeaverSpriteAnimator>(true) : null;
            if (axe != null) axe.AxeHit += effects.Hit;
            PlantDecorTrees(config, tree.transform.parent, picture.sprite, alpha);
        }

        /// <summary>The copies of the flint mountains that were made (the dev checks and the scenarios look at them).</summary>
        public static readonly System.Collections.Generic.List<SpriteRenderer> MountainPictures = new System.Collections.Generic.List<SpriteRenderer>();

        // The flint mountains: one picture, many copies (size, mirroring, place from WorldConfig.mountains). Sorted by the feet like every object of the map; no tap, no work yet.
        static void PlantMountains(WorldConfig config, SmoothWorld world)
        {
            MountainPictures.Clear();
            Texture2D texture = SmoothSprites.Load("flint_mountains");
            byte[] alpha = SmoothSprites.Alpha(texture);
            if (alpha == null || world.Mountains.Count == 0) return;
            // The picture is already cut to what is drawn (its aspect is MountainMath.Aspect); the middle of its bottom is the foot.
            Sprite sprite = SmoothSprites.Cut(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0f), texture.width / Mathf.Max(0.5f, config.mountainWidth));
            var parent = new GameObject("FlintMountains").transform;
            parent.SetParent(world.World, false);
            for (int i = 0; i < world.Mountains.Count; i++)
            {
                MountainPlace m = world.Mountains[i];
                var go = new GameObject(m.Flint ? "FlintMountainSource" : "FlintMountain" + i);
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(m.X, m.Y, 0f);
                SpriteRenderer picture = ShapeFactory.Create("MountainSprite", go.transform, sprite, Color.white, Vector2.zero, new Vector2(m.Scale, m.Scale), 2);
                picture.flipX = m.Flip;
                MountainPictures.Add(picture);
                DepthSorted.Add(go);
            }
        }

        // The other trees of the forest: the same picture, each a bit different. A tap on any of them opens the same window.
        static void PlantDecorTrees(WorldConfig config, Transform parent, Sprite sprite, byte[] alpha)
        {
            SmoothWorld world = SmoothWorld.Instance;
            for (int i = 0; i < world.Forest.Count; i++)
            {
                if (i == world.WorkTree) continue;
                ForestSpot spot = world.Forest[i];
                var go = new GameObject("ForestTree" + i);
                go.transform.SetParent(parent, false);
                go.transform.position = world.WorldPoint(spot.X, spot.Row);
                SpriteRenderer picture = ShapeFactory.Create("TreeSprite", go.transform, sprite,
                    new Color(spot.Red, spot.Green, spot.Blue, 1f), Vector2.zero, new Vector2(spot.Scale, spot.Scale), 2);
                picture.flipX = spot.Flip;
                DepthSorted.Add(go);
                TappableTree.Add(go, picture, alpha);
            }
        }
    }
}
