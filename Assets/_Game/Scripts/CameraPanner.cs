using UnityEngine;
using UnityEngine.InputSystem;

namespace BeaverTown
{
    /// <summary>
    /// Drags the world with a finger or the mouse, glides a bit after it, zooms with two fingers or the mouse
    /// wheel around that point, and keeps the view inside the world.
    /// </summary>
    public class CameraPanner : MonoBehaviour
    {
        readonly PanCamera pan = new PanCamera();
        Camera view;
        WorldConfig config;
        Transform hud;
        Rect world;
        float zoom = 1f, target = 1f;
        Vector2 focus; // the screen point the zoom turns around

        public float Zoom => zoom;

        public void Init(Camera camera, WorldConfig settings, Transform hudAnchor, Vector3 start, Rect worldBounds)
        {
            view = camera;
            config = settings;
            hud = hudAnchor;
            world = worldBounds;
            zoom = target = ZoomMath.Clamp(config.startZoom, MinZoom, config.maxZoom);
            Resize();
            pan.X = start.x;
            pan.Y = start.y;
            TapInput.Reset();
            Apply();
        }

        /// <summary>The farthest zoom: the whole world in view at once (width on a phone), never farther than farMinZoom.</summary>
        public float MinZoom
        {
            get
            {
                float half = SpriteSheetMath.OrthographicSize(view.pixelWidth, view.pixelHeight);
                // The same far limit for the player and the dev view. Farther out than WorldConfig.minZoom the names of the map are hidden (WorldText.Far), the other texts keep their size on the screen.
                return ZoomMath.Farthest(Mathf.Min(config.farMinZoom, config.minZoom), half * view.aspect, half, world.width, world.height);
            }
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Scenarios: the zoom at once (0 = as far out as it goes).</summary>
        public void DevZoom(float value)
        {
            zoom = target = ZoomMath.Clamp(value <= 0f ? MinZoom : value, MinZoom, config.maxZoom);
            Resize();
        }

        Vector2? devHome;

        /// <summary>Scenarios: the middle of the view to this point of the world (the first move remembers where it was).</summary>
        public void DevMoveTo(Vector2 point)
        {
            if (view == null) return;
            if (devHome == null) devHome = new Vector2(pan.X, pan.Y);
            pan.Stop();
            pan.X = point.x;
            pan.Y = point.y;
            Apply();
        }

        /// <summary>Scenarios: back to where the view was before the first move.</summary>
        public void DevMoveBack()
        {
            if (devHome == null) return;
            DevMoveTo(devHome.Value);
            devHome = null;
        }

        public bool DevFarthest => zoom <= MinZoom + 0.001f;

        public bool DevWholeWorldVisible => view != null && 2f * view.orthographicSize * view.aspect >= world.width - 0.01f
                                                          && 2f * view.orthographicSize >= world.height - 0.01f;
#endif

        void Update()
        {
            if (view == null) return;
            // The window may have changed its size.
            zoom = Mathf.Max(zoom, MinZoom);
            target = Mathf.Max(target, MinZoom);
            TapInput.ThresholdFraction = config.tapThreshold;
            TapInput.Poll();
            if (Connection.Stopped)
            {
                pan.Stop();
                target = zoom;
                return;
            }

            if (TapInput.Pinching)
            {
                pan.Stop();
                if (!TripWindows.IsOpen && !ProgressUI.IsOpen && !MarketUI.IsOpen && !StorageUI.IsOpen && !VillageUI.IsOpen)
                {
                    float unit = Unit();
                    pan.X -= TapInput.PinchDelta.x * unit;
                    pan.Y -= TapInput.PinchDelta.y * unit;
                    target = ZoomMath.Clamp(zoom * TapInput.PinchFactor, MinZoom, config.maxZoom);
                    ZoomTo(target, TapInput.PinchCenter);
                }
            }
            else
            {
                Wheel();
                if (zoom != target) ZoomTo(ZoomMath.Ease(zoom, target, config.zoomSmoothing, Time.unscaledDeltaTime), focus);

                if (TapInput.Dragging)
                {
                    // The world follows the finger.
                    float unit = Unit();
                    Vector2 d = TapInput.DragDelta;
                    pan.Drag(-d.x * unit, -d.y * unit, Time.unscaledDeltaTime, config.maxGlideSpeed);
                }
                else if (TapInput.Pressed)
                {
                    pan.Stop(); // a finger on the screen holds the world
                }
                else
                {
                    pan.Glide(Time.unscaledDeltaTime, config.glideDamping);
                }
            }
            Resize();
            Apply();
        }

        void Wheel()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll == 0f) return;
            Vector2 at = mouse.position.ReadValue();
            if (TapInput.IsOnInterface(at) || !view.pixelRect.Contains(at)) return;
            focus = at;
            target = ZoomMath.Clamp(target * (scroll > 0f ? config.wheelZoomStep : 1f / config.wheelZoomStep),
                                    MinZoom, config.maxZoom);
        }

        // One screen pixel in world units.
        float Unit() => 2f * view.orthographicSize / Mathf.Max(1, view.pixelHeight);

        void ZoomTo(float next, Vector2 screen)
        {
            if (next == zoom) return;
            Vector2 fromMiddle = screen - view.pixelRect.center;
            float fx = pan.X + fromMiddle.x * Unit(), fy = pan.Y + fromMiddle.y * Unit();
            pan.X = ZoomMath.Around(pan.X, fx, zoom, next);
            pan.Y = ZoomMath.Around(pan.Y, fy, zoom, next);
            zoom = next;
            Resize();
        }

        void Resize()
        {
            view.orthographicSize = SpriteSheetMath.OrthographicSize(view.pixelWidth, view.pixelHeight) / zoom;
            KeepScreenSize.Factor = 1f / zoom;
            WorldText.SetFar(zoom < config.minZoom - 0.001f);
        }

        void Apply()
        {
            float halfHeight = view.orthographicSize;
            pan.SetBounds(world.xMin, world.xMax, world.yMin, world.yMax, halfHeight * view.aspect, halfHeight);
            view.transform.position = new Vector3(pan.X, pan.Y, view.transform.position.z);
            if (hud != null) hud.position = new Vector3(pan.X, pan.Y, 0f);
        }
    }
}
