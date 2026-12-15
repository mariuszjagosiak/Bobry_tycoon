using UnityEngine;

namespace BeaverTown
{
    /// <summary>A text in the world that stays the same size on the screen, however far the camera is zoomed.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class KeepScreenSize : MonoBehaviour
    {
        /// <summary>1 / zoom, set by the camera.</summary>
        public static float Factor = 1f;

        /// <summary>The zoom of the camera now.</summary>
        public static float Zoom => Factor > 0f ? 1f / Factor : 1f;

        Vector3 normal;
        float used;

        void Awake()
        {
            normal = transform.localScale;
            used = 1f;
        }

        void LateUpdate()
        {
            if (used == Factor) return;
            used = Factor;
            transform.localScale = new Vector3(normal.x * used, normal.y * used, normal.z);
        }
    }
}
