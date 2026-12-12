using System;

namespace BeaverTown
{
    /// <summary>
    /// Tells a tap from a drag (no Unity code). A press that moves farther than the threshold is a drag and
    /// never a tap; a press that started on the interface is neither.
    /// </summary>
    public class DragGesture
    {
        bool down, blocked, dragging;
        float startX, startY, lastX, lastY;

        /// <summary>How far the finger may move and still tap (screen pixels).</summary>
        public float Threshold = 16f;

        public bool Down => down;
        public bool Dragging => down && dragging;

        public void Press(float x, float y, bool onInterface)
        {
            down = true;
            blocked = onInterface;
            dragging = false;
            startX = lastX = x;
            startY = lastY = y;
        }

        /// <summary>True while dragging the world: how far the finger moved since the last call.</summary>
        public bool Move(float x, float y, out float dx, out float dy)
        {
            dx = dy = 0f;
            if (!down || blocked) return false;
            if (!dragging)
            {
                float fromX = x - startX, fromY = y - startY;
                if (fromX * fromX + fromY * fromY <= Threshold * Threshold) return false;
                dragging = true; // the whole way since the press, so the world stays under the finger
            }
            dx = x - lastX;
            dy = y - lastY;
            lastX = x;
            lastY = y;
            return true;
        }

        /// <summary>True if this was a tap.</summary>
        public bool Release(float x, float y)
        {
            if (!down) return false;
            float fromX = x - startX, fromY = y - startY;
            bool tap = !blocked && !dragging && fromX * fromX + fromY * fromY <= Threshold * Threshold;
            down = dragging = false;
            return tap;
        }

        public void Cancel()
        {
            down = dragging = false;
        }
    }

    /// <summary>The position of the camera in the world: dragging, gliding on after it, and the borders (no Unity code).</summary>
    public class PanCamera
    {
        public float X, Y, VelocityX, VelocityY;
        float minX = -1e6f, maxX = 1e6f, minY = -1e6f, maxY = 1e6f;

        /// <summary>The camera center may go from min to max so that the view stays inside; a too small world is centered.</summary>
        public static float Clamp(float value, float min, float max, float halfView)
        {
            float low = min + halfView, high = max - halfView;
            if (low > high) return (min + max) * 0.5f;
            return value < low ? low : value > high ? high : value;
        }

        public void SetBounds(float worldMinX, float worldMaxX, float worldMinY, float worldMaxY, float halfWidth, float halfHeight)
        {
            minX = worldMinX + halfWidth;
            maxX = worldMaxX - halfWidth;
            minY = worldMinY + halfHeight;
            maxY = worldMaxY - halfHeight;
            if (minX > maxX) minX = maxX = (worldMinX + worldMaxX) * 0.5f;
            if (minY > maxY) minY = maxY = (worldMinY + worldMaxY) * 0.5f;
            Keep();
        }

        /// <summary>Moves with the finger (world units) and remembers how fast.</summary>
        public void Drag(float dx, float dy, float dt, float maxSpeed)
        {
            X += dx;
            Y += dy;
            if (dt > 0f)
            {
                float blend = 1f - (float)Math.Exp(-20.0 * dt);
                VelocityX += (dx / dt - VelocityX) * blend;
                VelocityY += (dy / dt - VelocityY) * blend;
                float speed = (float)Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
                if (speed > maxSpeed && speed > 0f)
                {
                    VelocityX *= maxSpeed / speed;
                    VelocityY *= maxSpeed / speed;
                }
            }
            Keep();
        }

        /// <summary>Glides on after the finger is gone and slows down (a bigger damping stops sooner).</summary>
        public void Glide(float dt, float damping)
        {
            if (dt <= 0f) return;
            X += VelocityX * dt;
            Y += VelocityY * dt;
            float keep = (float)Math.Exp(-Math.Max(0f, damping) * dt);
            VelocityX *= keep;
            VelocityY *= keep;
            if (VelocityX * VelocityX + VelocityY * VelocityY < 0.0025f) Stop();
            Keep();
        }

        public void Stop()
        {
            VelocityX = VelocityY = 0f;
        }

        // Stays inside; the speed against a border is gone.
        void Keep()
        {
            if (X <= minX) { X = minX; if (VelocityX < 0f) VelocityX = 0f; }
            if (X >= maxX) { X = maxX; if (VelocityX > 0f) VelocityX = 0f; }
            if (Y <= minY) { Y = minY; if (VelocityY < 0f) VelocityY = 0f; }
            if (Y >= maxY) { Y = maxY; if (VelocityY > 0f) VelocityY = 0f; }
        }
    }
}
