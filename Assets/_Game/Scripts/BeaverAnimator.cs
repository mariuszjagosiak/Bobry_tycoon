using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// The beaver at the tree (and at a bridge). It is only visible while it works; then it chops with the smooth
    /// pictures, or rocks left and right with the old picture.
    /// (The script keeps running while the beaver is hidden, only the pictures are switched off.)
    /// </summary>
    public class BeaverAnimator : MonoBehaviour
    {
        [SerializeField] GameBalanceData balance;

        bool chopping;
        SpriteRenderer[] renderers;
        float time;
        float angle;
        BeaverSpriteAnimator smooth;
        Vector2 facing = Vector2.left;

        public void Init(GameBalanceData balanceData)
        {
            balance = balanceData;
        }

        /// <summary>Uses the smooth pictures; direction = where the work is.</summary>
        public void UseSmooth(BeaverSpriteAnimator animator, Vector2 direction)
        {
            smooth = animator;
            facing = direction;
            transform.localRotation = Quaternion.identity;
        }

        public void SetChopping(bool value)
        {
            chopping = value;
            if (value) time = 0f;
            if (smooth != null) smooth.Play(value ? BeaverState.Chop : BeaverState.Idle, facing);
        }

        /// <summary>True while the beaver is shown (and rocking).</summary>
        public bool IsWorking => chopping;

        /// <summary>The top of the beaver picture in world units above its feet (for a text over its head).</summary>
        public float HeadHeight
        {
            get
            {
                if (smooth != null) return smooth.HeadHeight;
                float top = 0f;
                if (renderers == null) renderers = GetComponentsInChildren<SpriteRenderer>(true);
                foreach (SpriteRenderer r in renderers)
                {
                    if (r != null && r.sprite != null) top = Mathf.Max(top, r.sprite.bounds.max.y);
                }
                return top > 0f ? top : 0.9f; // 0.9 = a guess when there is no picture
            }
        }

        /// <summary>Shows the beaver and makes it rock (true), or hides it (false).</summary>
        public void SetWorking(bool working)
        {
            if (renderers == null) renderers = GetComponentsInChildren<SpriteRenderer>(true);
            foreach (SpriteRenderer r in renderers)
            {
                if (r != null) r.enabled = working;
            }
            SetChopping(working);
        }

        void Update()
        {
            if (balance == null || smooth != null) return; // the smooth beaver is animated by its frames

            float target = 0f;
            if (chopping)
            {
                time += Time.deltaTime;
                target = Mathf.Sin(time * balance.swaysPerSecond * Mathf.PI * 2f) * balance.swayAngleDegrees;
            }
            // Follow the target smoothly, so the beaver settles back when chopping ends.
            angle = Mathf.Lerp(angle, target, 1f - Mathf.Exp(-20f * Time.deltaTime));
            transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
