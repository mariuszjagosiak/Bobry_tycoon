using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>A tree that opens the trip window when its visible part (crown or trunk) is tapped.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class TappableTree : MonoBehaviour
    {
        public static readonly List<TappableTree> All = new List<TappableTree>();

        SpriteRenderer picture;
        byte[] alpha;

        public static void Add(GameObject target, SpriteRenderer picture, byte[] alpha)
        {
            var tree = target.AddComponent<TappableTree>();
            tree.picture = picture;
            tree.alpha = alpha;
        }

        public int Order => picture != null ? picture.sortingOrder : 0;

        public bool Hits(Vector2 point, float reach)
        {
            if (picture == null || picture.sprite == null || alpha == null) return false;
            Sprite sprite = picture.sprite;
            Vector3 local = picture.transform.InverseTransformPoint(new Vector3(point.x, point.y, picture.transform.position.z));
            float ppu = sprite.pixelsPerUnit;
            float x = local.x * ppu * (picture.flipX ? -1f : 1f) + sprite.pivot.x;
            float y = local.y * ppu + sprite.pivot.y;
            var box = new PixelBox
            {
                X = (int)sprite.rect.x, Y = (int)sprite.rect.y, Width = (int)sprite.rect.width, Height = (int)sprite.rect.height
            };
            float scale = Mathf.Max(0.01f, Mathf.Abs(picture.transform.lossyScale.x));
            return TapPick.OnPicture(alpha, sprite.texture.width, box, x, y, reach / scale * ppu);
        }

        void OnEnable()
        {
            All.Add(this);
        }

        void OnDisable()
        {
            All.Remove(this);
        }
    }
}
