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

            SwapTree(config);
            BeaverHouse.Build(world.World, world.HousePosition,
                              (float)(config.houseHeightInBeavers * SpriteSheetMath.BeaverHeight), config.house);
        }

        void SwapTree(WorldConfig config)
        {
            TreeChopper tree = FindAnyObjectByType<TreeChopper>();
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

            var effects = tree.gameObject.AddComponent<TreeEffects>();
            effects.Init(config.tree, picture, SmoothSprites.Row("leaves", 4));

            BeaverAnimator beaver = FindAnyObjectByType<BeaverAnimator>();
            BeaverSpriteAnimator axe = beaver != null ? beaver.GetComponentInChildren<BeaverSpriteAnimator>(true) : null;
            if (axe != null) axe.AxeHit += effects.Hit;
        }
    }
}
