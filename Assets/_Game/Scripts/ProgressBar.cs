using UnityEngine;

namespace BeaverTown
{
    /// <summary>A simple bar made of two rectangles. SetFill(0..1) changes how full it is.</summary>
    public class ProgressBar : MonoBehaviour
    {
        const float Border = 0.05f;

        SpriteRenderer fill;
        float innerWidth;

        public static ProgressBar Create(Transform parent, Vector2 position, Vector2 size, int sortingOrder)
        {
            var go = new GameObject("ProgressBar");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;

            var bar = go.AddComponent<ProgressBar>();
            bar.innerWidth = size.x - Border * 2f;

            ShapeFactory.Create("Background", go.transform, ShapeFactory.Square,
                new Color(0.15f, 0.1f, 0.05f, 0.9f), Vector2.zero, size, sortingOrder);
            bar.fill = ShapeFactory.Create("Fill", go.transform, ShapeFactory.Square,
                new Color(1f, 0.8f, 0.2f), Vector2.zero, new Vector2(0f, size.y - Border * 2f), sortingOrder + 1);
            bar.SetFill(0f);
            return bar;
        }

        /// <summary>Sets how full the bar is (0 = empty, 1 = full).</summary>
        public void SetFill(float amount)
        {
            amount = Mathf.Clamp01(amount);
            fill.enabled = amount > 0f;
            Vector3 scale = fill.transform.localScale;
            scale.x = innerWidth * amount;
            fill.transform.localScale = scale;
            // Keep the left edge fixed while the bar grows to the right.
            fill.transform.localPosition = new Vector3(-innerWidth * 0.5f + scale.x * 0.5f, 0f, 0f);
        }
    }
}
