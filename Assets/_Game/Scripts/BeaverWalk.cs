using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// One beaver walking between the house and its work: out of the door and in through it from the front,
    /// around the obstacles (NavMap). The speed: the straight distance in straightSeconds, times
    /// WorldConfig.walkSpeedMultiplier.
    /// </summary>
    public static class BeaverWalk
    {
        const float DoorLead = 0.3f; // the door opens this long before the beaver arrives

        public static IEnumerator Run(Transform beaver, BeaverSpriteAnimator smooth, BeaverState state, Vector3 from, Vector3 to,
                                      bool fromHouse, float straightSeconds)
        {
            List<Vector3> way = Way(from, to, fromHouse);
            float length = 0f;
            for (int i = 1; i < way.Count; i++) length += Vector3.Distance(way[i - 1], way[i]);
            float multiplier = SmoothWorld.Instance != null ? SmoothWorld.Instance.Config.walkSpeedMultiplier : 1f;
            float speed = BeaverFrames.WalkSpeed(Vector3.Distance(from, to), straightSeconds, multiplier);
            float seconds = length / speed;

            float hysteresis = SmoothWorld.Instance != null ? SmoothWorld.Instance.Config.turnHysteresis : 1.3f;
            var facing = new WalkFacing();
            if (fromHouse) BeaverHouse.Pass(); // out of the door
            bool knocked = fromHouse;

            DepthSorted sorted = beaver.GetComponent<DepthSorted>();
            float time = 0f;
            while (beaver != null)
            {
                Vector3 at = Along(way, speed * time, out Vector3 direction);
                if (facing.Turn(direction.x, direction.y, time, hysteresis) && smooth != null)
                    smooth.Play(state, new Vector2(facing.X, facing.Y));
                float hop = smooth != null ? 0f : Mathf.Abs(Mathf.Sin(time * 4f * Mathf.PI)) * 0.06f; // little steps of the old picture
                float? sortY = null;
                if (BridgeVisuals.OnDeck(at, out float deckY, out float bridgeY)) // over a bridge: up its ramp
                {
                    at.y = deckY;
                    sortY = bridgeY;
                }
                if (sorted != null) sorted.SortY = sortY;
                beaver.position = at + new Vector3(0f, hop, 0f);

                if (time >= seconds) yield break;
                if (!knocked && time >= seconds - DoorLead)
                {
                    knocked = true;
                    BeaverHouse.Pass();
                }
                yield return null;
                time += Time.deltaTime;
            }
        }

        // The corners of the way in world units.
        static List<Vector3> Way(Vector3 from, Vector3 to, bool fromHouse)
        {
            SmoothWorld world = SmoothWorld.Instance;
            if (world == null || world.Nav == null) return new List<Vector3> { from, to };

            NavPoint front = world.DoorFront;
            List<NavPoint> points = fromHouse ? world.Nav.Out(world.ToMap(from), front, world.ToMap(to))
                                              : world.Nav.Home(world.ToMap(from), front, world.ToMap(to));
            var way = new List<Vector3>();
            foreach (NavPoint p in points) way.Add(world.WorldPoint(p.X, p.Y));
            way[0] = from;
            way[way.Count - 1] = to;
            return way;
        }

        static Vector3 Along(List<Vector3> way, float distance, out Vector3 direction)
        {
            direction = Vector3.zero;
            for (int i = 1; i < way.Count; i++)
            {
                float piece = Vector3.Distance(way[i - 1], way[i]);
                if (piece <= 0f) continue;
                direction = way[i] - way[i - 1];
                if (distance <= piece) return Vector3.Lerp(way[i - 1], way[i], distance / piece);
                distance -= piece;
            }
            return way[way.Count - 1];
        }
    }
}
