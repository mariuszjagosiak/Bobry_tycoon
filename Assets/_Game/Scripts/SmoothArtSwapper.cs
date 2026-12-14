using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BeaverTown
{
    /// <summary>
    /// At Play: switches the baked pixel art scene to the smooth style. It turns off the Pixel Perfect Camera
    /// (keeping the same view), sharpens the world texts and gives the beaver of the scene the new pictures.
    /// Nothing is changed in the scene file. The tree stays as it is until there is a new tree picture.
    /// </summary>
    public class SmoothArtSwapper : MonoBehaviour
    {
        Camera view;
        int width, height;

        public void Apply()
        {
            if (!SmoothBeaverArt.TryLoad()) return; // no new art: stay with the pixel art

            view = Camera.main;
            if (view != null)
            {
                var pixelPerfect = view.GetComponent<PixelPerfectCamera>();
                if (pixelPerfect != null) pixelPerfect.enabled = false;
                Fit();
            }

            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
            {
                if (canvas.renderMode == RenderMode.WorldSpace) WorldText.Sharpen(canvas);
            }

            SwapSceneBeaver();
        }

        // The only beaver in the scene at this moment is the one at the tree ("Beaver" with "BeaverSprite").
        void SwapSceneBeaver()
        {
            BeaverAnimator beaver = FindAnyObjectByType<BeaverAnimator>();
            if (beaver == null) return;
            BeaverSpriteAnimator smooth = BeaverSpriteAnimator.Attach(beaver.GetComponentInChildren<SpriteRenderer>(true));
            if (smooth == null) return;

            ForestTapArea tree = FindAnyObjectByType<ForestTapArea>();
            Vector2 toTree = tree != null ? (Vector2)(tree.transform.position - beaver.transform.position) : Vector2.left;
            beaver.UseSmooth(smooth, toTree);
        }

        void LateUpdate()
        {
            if (GetComponent<CameraPanner>() != null) return; // it sets the size itself (with the zoom)
            if (view != null && (view.pixelWidth != width || view.pixelHeight != height)) Fit();
        }

        void Fit()
        {
            width = view.pixelWidth;
            height = view.pixelHeight;
            view.orthographicSize = SpriteSheetMath.OrthographicSize(width, height);
        }
    }
}
