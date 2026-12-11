using UnityEngine;

namespace BeaverTown
{
    /// <summary>Rocks the beaver left and right while it is chopping.</summary>
    public class BeaverAnimator : MonoBehaviour
    {
        [SerializeField] GameBalanceData balance;

        bool chopping;
        float time;
        float angle;

        public void Init(GameBalanceData balanceData)
        {
            balance = balanceData;
        }

        public void SetChopping(bool value)
        {
            chopping = value;
            if (value) time = 0f;
        }

        void Update()
        {
            if (balance == null) return;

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
