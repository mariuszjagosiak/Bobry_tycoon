using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Keeps all pictures of one object at the drawing order of its feet (DepthOrder). Pictures made later
    /// (leaves, smoke, animals, dust) are included. A picture's own small order 0..9 is its place in the object.
    /// </summary>
    public class DepthSorted : MonoBehaviour
    {
        readonly List<SpriteRenderer> pictures = new List<SpriteRenderer>();

        /// <summary>The feet relative to the position of the object (world units).</summary>
        public float FeetOffset;

        public float FeetY => transform.position.y + FeetOffset;

        public static DepthSorted Add(GameObject target, float feetOffset = 0f)
        {
            var sorted = target.GetComponent<DepthSorted>();
            if (sorted == null) sorted = target.AddComponent<DepthSorted>();
            sorted.FeetOffset = feetOffset;
            sorted.Apply();
            return sorted;
        }

        void LateUpdate()
        {
            Apply();
        }

        void Apply()
        {
            GetComponentsInChildren(true, pictures);
            float feet = FeetY;
            foreach (SpriteRenderer picture in pictures)
            {
                int rank = DepthOrder.RankOf(picture.sortingOrder);
                if (rank < 0) continue;
                int order = DepthOrder.Of(feet, rank);
                if (picture.sortingOrder != order) picture.sortingOrder = order;
            }
        }
    }
}
