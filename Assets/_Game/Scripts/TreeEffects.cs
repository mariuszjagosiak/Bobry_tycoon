using UnityEngine;

namespace BeaverTown
{
    /// <summary>The tree shakes when the axe hits it, and a few leaves fall. Still otherwise.</summary>
    public class TreeEffects : MonoBehaviour
    {
        const int Order = 4; // over the tree

        class Leaf
        {
            public SpriteRenderer Picture;
            public Vector3 Start;
            public float Age, Phase, Turn, Angle;
            public bool Alive;
        }

        TreeEffectSettings settings;
        Transform picture;
        Sprite[] sprites;
        Leaf[] leaves;
        Bounds crown; // of the tree picture, around its foot
        float sinceHit = 1000f;

        public void Init(TreeEffectSettings effectSettings, SpriteRenderer tree, Sprite[] leafSprites)
        {
            settings = effectSettings;
            picture = tree.transform;
            crown = tree.sprite.bounds;
            sprites = leafSprites;
            leaves = new Leaf[Mathf.Max(0, settings.maxActiveLeaves)];
            for (int i = 0; i < leaves.Length && sprites != null; i++)
            {
                leaves[i] = new Leaf
                {
                    Picture = ShapeFactory.Create("Leaf", transform, sprites[0], Color.white, Vector2.zero, Vector2.one, Order)
                };
                leaves[i].Picture.enabled = false;
            }
        }

        /// <summary>The axe hits the tree.</summary>
        public void Hit()
        {
            sinceHit = 0f;
            if (sprites == null) return;

            int active = 0;
            foreach (Leaf leaf in leaves) if (leaf.Alive) active++;
            int count = EffectsMath.LeavesPerHit(settings, Random.value, active);
            foreach (Leaf leaf in leaves)
            {
                if (count <= 0) break;
                if (leaf.Alive) continue;
                count--;
                leaf.Alive = true;
                leaf.Age = 0f;
                leaf.Phase = Random.value * Mathf.PI * 2f;
                leaf.Turn = Random.Range(-1f, 1f) * settings.leafSpin;
                leaf.Angle = Random.Range(-40f, 40f);
                // The lower part of the crown.
                leaf.Start = new Vector3(Mathf.Lerp(crown.min.x, crown.max.x, Random.Range(0.18f, 0.82f)),
                                         Mathf.Lerp(crown.min.y, crown.max.y, Random.Range(0.45f, 0.62f)), 0f);
                leaf.Picture.sprite = sprites[Random.Range(0, sprites.Length)];
                leaf.Picture.transform.localScale = new Vector3(settings.leafSize, settings.leafSize, 1f);
                leaf.Picture.enabled = true;
                Draw(leaf);
            }
        }

        void Update()
        {
            if (picture == null) return;
            float dt = Time.deltaTime;

            if (sinceHit < settings.shakeSeconds + 1f) sinceHit += dt;
            float scale = EffectsMath.ShakeScale(settings, sinceHit);
            picture.localRotation = Quaternion.Euler(0f, 0f, EffectsMath.ShakeAngle(settings, sinceHit));
            picture.localScale = new Vector3(scale, scale, 1f);

            foreach (Leaf leaf in leaves)
            {
                if (leaf == null || !leaf.Alive) continue;
                leaf.Age += dt / Mathf.Max(0.1f, settings.leafSeconds);
                if (leaf.Age >= 1f)
                {
                    leaf.Alive = false;
                    leaf.Picture.enabled = false;
                    continue;
                }
                Draw(leaf);
            }
        }

        void Draw(Leaf leaf)
        {
            EffectsMath.LeafOffset(settings, leaf.Age, leaf.Phase, out float x, out float y);
            leaf.Picture.transform.localPosition = leaf.Start + new Vector3(x, y, 0f);
            leaf.Picture.transform.localRotation = Quaternion.Euler(0f, 0f, leaf.Angle + leaf.Turn * leaf.Age);
            leaf.Picture.color = new Color(1f, 1f, 1f, EffectsMath.LeafAlpha(leaf.Age));
        }
    }
}
