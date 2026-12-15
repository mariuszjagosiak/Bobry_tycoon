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
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class TapInput
    {
        static readonly DragGesture gesture = new DragGesture();
        static int frame = -1;
        static bool tapped;
        static Vector2 position;

        /// <summary>The tap threshold as a part of the screen height.</summary>
        public static float ThresholdFraction = 0.015f;

        public static bool Pressed => gesture.Down;
        /// <summary>Two fingers are on the screen: no taps, no drag.</summary>
        public static bool Pinching { get; private set; }
        /// <summary>How many times the fingers moved apart this frame (1 = not at all).</summary>
        public static float PinchFactor { get; private set; } = 1f;
        /// <summary>The middle of the two fingers and how far it moved (screen pixels).</summary>
        public static Vector2 PinchCenter { get; private set; }
        public static Vector2 PinchDelta { get; private set; }

        static float pinchDistance;
        static bool pinchLock; // until all fingers are up again
        public static bool Dragging { get; private set; }
        /// <summary>How far the finger moved this frame while dragging (screen pixels).</summary>
        public static Vector2 DragDelta { get; private set; }

        public static void Reset()
        {
            gesture.Cancel();
            frame = -1;
            tapped = false;
            Dragging = false;
            Pinching = false;
            pinchLock = false;
        }

        public static void Poll()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            tapped = false;
            Dragging = false;
            DragDelta = Vector2.zero;
            if (Connection.Stopped)
            {
                gesture.Cancel();
                Pinching = false;
                return;
            }
            if (ReadPinch()) return;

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

        // True while two fingers are down, and after that until the last one is up.
        static bool ReadPinch()
        {
            Touchscreen screen = Touchscreen.current;
            int fingers = 0;
            Vector2 first = Vector2.zero, second = Vector2.zero;
            if (screen != null)
            {
                foreach (var touch in screen.touches)
                {
                    if (!touch.press.isPressed) continue;
                    if (fingers == 0) first = touch.position.ReadValue();
                    else if (fingers == 1) second = touch.position.ReadValue();
                    fingers++;
                }
            }

            bool was = Pinching;
            Pinching = fingers >= 2;
            PinchFactor = 1f;
            PinchDelta = Vector2.zero;
            if (Pinching)
            {
                gesture.Cancel();
                pinchLock = true;
                Vector2 center = (first + second) * 0.5f;
                float distance = Mathf.Max(1f, Vector2.Distance(first, second));
                if (was)
                {
                    PinchFactor = distance / pinchDistance;
                    PinchDelta = center - PinchCenter;
                }
                PinchCenter = center;
                pinchDistance = distance;
                return true;
            }
            if (!pinchLock) return false;
            if (fingers == 0) pinchLock = false;
            gesture.Cancel();
            return true;
        }

        /// <summary>True if the screen point is on the interface or a window is open.</summary>
        public static bool IsOnInterface(Vector2 screen) => OnInterface(screen);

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
            if (Connection.Stopped || TripWindows.IsOpen || ProgressUI.IsOpen || MarketUI.IsOpen || StorageUI.IsOpen || VillageUI.IsOpen) return true;
            EventSystem events = EventSystem.current;
            if (events == null) return false;
            var data = new PointerEventData(events) { position = screen };
            var hits = new List<RaycastResult>();
            events.RaycastAll(data, hits);
            return hits.Count > 0;
        }
    }
}
