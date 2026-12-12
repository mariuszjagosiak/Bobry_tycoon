using UnityEngine;

namespace BeaverTown
{
    /// <summary>Drags the world with a finger or the mouse, glides a bit after it and keeps the view inside the world.</summary>
    public class CameraPanner : MonoBehaviour
    {
        readonly PanCamera pan = new PanCamera();
        Camera view;
        WorldConfig config;
        Transform hud;
        Rect world;

        public void Init(Camera camera, WorldConfig settings, Transform hudAnchor, Vector3 start, Rect worldBounds)
        {
            view = camera;
            config = settings;
            hud = hudAnchor;
            world = worldBounds;
            pan.X = start.x;
            pan.Y = start.y;
            TapInput.Reset();
            Apply();
        }

        void Update()
        {
            if (view == null) return;
            TapInput.ThresholdFraction = config.tapThreshold;
            TapInput.Poll();

            if (TapInput.Dragging)
            {
                // One screen pixel in world units; the world follows the finger.
                float unit = 2f * view.orthographicSize / Mathf.Max(1, view.pixelHeight);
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
            Apply();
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
