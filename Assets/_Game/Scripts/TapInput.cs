using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BeaverTown
{
    /// <summary>
    /// Reads the mouse or the finger once per frame. A tap is a press and release without moving; a moving
    /// press drags the world. Presses on the interface (or while a window is open) do neither.
    /// </summary>
    public static class TapInput
    {
        static readonly DragGesture gesture = new DragGesture();
        static int frame = -1;
        static bool tapped;
        static Vector2 position;

        /// <summary>The tap threshold as a part of the screen height.</summary>
        public static float ThresholdFraction = 0.015f;

        public static bool Pressed => gesture.Down;
        public static bool Dragging { get; private set; }
        /// <summary>How far the finger moved this frame while dragging (screen pixels).</summary>
        public static Vector2 DragDelta { get; private set; }

        public static void Reset()
        {
            gesture.Cancel();
            frame = -1;
            tapped = false;
            Dragging = false;
        }

        public static void Poll()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            tapped = false;
            Dragging = false;
            DragDelta = Vector2.zero;

            Pointer pointer = Pointer.current; // mouse or touchscreen, whichever was used last
            if (pointer == null) { gesture.Cancel(); return; }
            position = pointer.position.ReadValue();

            if (pointer.press.wasPressedThisFrame)
            {
                gesture.Threshold = Mathf.Max(4f, ThresholdFraction * Screen.height);
                gesture.Press(position.x, position.y, OnInterface(position));
            }
            if (gesture.Move(position.x, position.y, out float dx, out float dy))
            {
                Dragging = true;
                DragDelta = new Vector2(dx, dy);
            }
            if (pointer.press.wasReleasedThisFrame) tapped = gesture.Release(position.x, position.y);
            else if (!pointer.press.isPressed) gesture.Cancel(); // the release got lost (the window lost focus)
        }

        public static bool TryGetTap(Camera camera, out Vector2 worldPosition)
        {
            worldPosition = Vector2.zero;
            Poll();
            if (camera == null || !tapped) return false;

            Vector3 world = camera.ScreenToWorldPoint(new Vector3(position.x, position.y, -camera.transform.position.z));
            worldPosition = new Vector2(world.x, world.y);
            return true;
        }

        // True if a window is open or the point is on a clickable part of the screen interface.
        static bool OnInterface(Vector2 screen)
        {
            if (TripWindows.IsOpen || ProgressUI.IsOpen || MarketUI.IsOpen) return true;
            EventSystem events = EventSystem.current;
            if (events == null) return false;
            var data = new PointerEventData(events) { position = screen };
            var hits = new List<RaycastResult>();
            events.RaycastAll(data, hits);
            return hits.Count > 0;
        }
    }
}
