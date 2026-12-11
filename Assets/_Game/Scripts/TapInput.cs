using UnityEngine;
using UnityEngine.InputSystem;

namespace BeaverTown
{
    /// <summary>Reads a mouse click or a finger tap and gives its position in the game world.</summary>
    public static class TapInput
    {
        public static bool TryGetTap(Camera camera, out Vector2 worldPosition)
        {
            worldPosition = Vector2.zero;
            Pointer pointer = Pointer.current; // mouse or touchscreen, whichever was used last
            if (camera == null || pointer == null) return false;
            if (!pointer.press.wasPressedThisFrame) return false;

            Vector2 screen = pointer.position.ReadValue();
            Vector3 world = camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -camera.transform.position.z));
            worldPosition = new Vector2(world.x, world.y);
            return true;
        }
    }
}
