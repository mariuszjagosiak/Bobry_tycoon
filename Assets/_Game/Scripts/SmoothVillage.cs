using UnityEngine;
using UnityEngine.UI;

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
            Vector3 feet = world.HousePosition;
            TreeChopper tree = SwapTree(config, out float treeLeft, out float treeWidth);
            float houseHalf = HouseHalfWidth(houseHeight);
            if (tree != null && houseHalf > 0f)
                feet.x = VillageLayout.HouseX(feet.x, houseHalf, tree.transform.position.x, treeLeft, treeWidth, config.minTreeHouseGap);
            BeaverHouse house = BeaverHouse.Build(world.World, feet, houseHeight, config.house);
            if (house != null) DepthSorted.Add(house.gameObject);
        }

        // Half of the width of the house this high (0 without the picture).
        static float HouseHalfWidth(float height)
        {
            Texture2D texture = SmoothSprites.Load("house_closed");
            byte[] alpha = SmoothSprites.Alpha(texture);
            if (alpha == null || !SpriteCuts.TryBox(alpha, texture.width, texture.height, 0, texture.width, 40, out PixelBox box)) return 0f;
            return height * box.Width / box.Height * 0.5f;
        }

        // The new tree picture. Also gives how far it reaches left of its foot and how wide it is (world units);
        // null if the old picture stays.
        TreeChopper SwapTree(WorldConfig config, out float left, out float width)
        {
            left = width = 0f;
            TreeChopper tree = FindAnyObjectByType<TreeChopper>();
            SpriteRenderer picture = tree != null ? tree.GetComponentInChildren<SpriteRenderer>() : null;
            Texture2D texture = SmoothSprites.Load("tree");
            byte[] alpha = SmoothSprites.Alpha(texture);
            if (picture == null || alpha == null) return null;
            if (!SpriteCuts.TryBox(alpha, texture.width, texture.height, 0, texture.width, 40, out PixelBox box)) return null;

            // The pivot is the foot of the trunk.
            float baseX = SpriteCuts.BaseX(alpha, texture.width, box, 128, 0.05f);
            var pivot = new Vector2((baseX - box.X) / box.Width, 0f);
            float height = Mathf.Max(0.1f, config.treeHeight);
            picture.sprite = SmoothSprites.Cut(texture, new Rect(box.X, box.Y, box.Width, box.Height), pivot, box.Height / height);
            picture.color = Color.white;
            picture.sortingOrder = 2; // its rank inside the tree (DepthSorted)
            width = height * box.Width / box.Height;
            left = width * pivot.x;
            // The offset in the scene was made for the old picture: the new one stands on the tree's own point.
            picture.transform.localPosition = Vector3.zero;

            // The trip list goes above the new crown, all its lines over the leaves' highest point.
            ChopTimerText lines = tree.GetComponentInChildren<ChopTimerText>(true);
            if (lines != null)
            {
                lines.transform.localPosition = new Vector3(0f, height + 0.06f + 2f * ChopTimerText.LineSpacing, 0f);
                Text first = lines.GetComponent<Text>();
                if (first != null) WorldText.Strengthen(first);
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
            return tree;
        }
    }
}
