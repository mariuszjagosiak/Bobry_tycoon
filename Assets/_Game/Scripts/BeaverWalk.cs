using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// One beaver walking between the house and its work: out of the door and in through it from the front,
    /// around the obstacles (NavMap). The speed is GameBalance.beaverWalkSpeed (the same for every beaver).
    /// </summary>
    public static class BeaverWalk
    {
        const float DoorLead = 0.3f; // the door opens this long before the beaver arrives

        public static IEnumerator Run(Transform beaver, BeaverSpriteAnimator smooth, BeaverState state, Vector3 from, Vector3 to,
                                      bool fromHouse)
        {
            List<Vector3> way = Way(from, to, fromHouse, true);
            float length = 0f;
            for (int i = 1; i < way.Count; i++) length += Vector3.Distance(way[i - 1], way[i]);
            // The one speed of the beavers (GameBalance.beaverWalkSpeed, world units a second), the same as the animals of the land.
            TripManager manager = UnityEngine.Object.FindAnyObjectByType<TripManager>();
            float speed = Mathf.Max(0.1f, manager != null && manager.Balance != null ? manager.Balance.beaverWalkSpeed : 0.9f);
            float seconds = length / speed;

            float hysteresis = SmoothWorld.Instance != null ? SmoothWorld.Instance.Config.turnHysteresis : 1.3f;
            var facing = new WalkFacing();
            // The door of the Great Lodge (the beavers of the map start there and come back to it); without it the old door of the Beaver Home knocks.
            bool lodge = VillageVisuals.HasLodgeDoor;
            DoorGate gate = lodge ? VillageVisuals.LodgeGate : null;
            MapPaths data = VillageVisuals.MapData;
            Vector3 threshold = lodge ? VillageVisuals.LodgeDoor : Vector3.zero;
            bool held = false;
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            if (lodge && fromHouse) { DevStarts++; DevStartWorst = Mathf.Max(DevStartWorst, Vector3.Distance(from, threshold)); }
#endif
            float started = Time.unscaledTime;
            if (lodge && fromHouse) { gate.Acquire(); held = true; }
            else if (!lodge && fromHouse) BeaverHouse.Pass(); // out of the door
            bool knocked = fromHouse || lodge;

            DepthSorted sorted = beaver.GetComponent<DepthSorted>();
            float time = 0f;
            while (beaver != null)
            {
                Vector3 at = Along(way, speed * time, out Vector3 direction);
                if (facing.Turn(direction.x, direction.y, time, hysteresis) && smooth != null)
                    smooth.Play(state, new Vector2(facing.X, facing.Y));
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                DevFacing = BeaverFrames.Name(BeaverFrames.Choose(state, facing.X, facing.Y, 0.0));
#endif
                float hop = smooth != null ? 0f : Mathf.Abs(Mathf.Sin(time * 4f * Mathf.PI)) * 0.06f; // little steps of the old picture
                float? sortY = null;
                if (BridgeVisuals.OnDeck(at, out float deckY, out float bridgeY)) // over a bridge: up its ramp
                {
                    at.y = deckY;
                    sortY = bridgeY;
                }
                if (lodge && sortY == null && at.y > VillageVisuals.LodgeFootY) sortY = VillageVisuals.LodgeFootY - 0.01f; // on the threshold it is in front of the building
                if (sorted != null) sorted.SortY = sortY;
                beaver.position = at + new Vector3(0f, hop, 0f);

                if (lodge)
                {
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                    DevDoorSamples++;
                    if (Vector3.Distance(at, threshold) <= data.doorCloseDistance * 0.5f && !gate.Open) DevDoorShut++;
#endif
                    float distance = Vector3.Distance(at, threshold);
                    if (fromHouse && held && DoorRules.ExitDone(distance, data.doorCloseDistance, Time.unscaledTime - started, data.doorCloseDelay)) { gate.Release(Time.unscaledTimeAsDouble, 0f); held = false; }
                    else if (!fromHouse && !held && DoorRules.ReturnOpens(distance, data.doorCloseDistance)) { gate.Acquire(); held = true; }
                }
                if (time >= seconds)
                {
                    // In at the door: gone at once, the door closes after the delay (a beaver that came out lets go at once).
                    if (held) gate.Release(Time.unscaledTimeAsDouble, fromHouse ? 0f : data.doorCloseDelay);
                    held = false;
                    yield break;
                }
                if (!knocked && time >= seconds - DoorLead)
                {
                    knocked = true;
                    BeaverHouse.Pass();
                }
                yield return null;
                if (beaver == null) break;
                time += Time.deltaTime;
            }
            if (held && gate != null) gate.Release(Time.unscaledTimeAsDouble, 0f); // the beaver was destroyed on the way
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>The way (out of the door, or home) goes into an obstacle of the map after its first piece (door to the point in front of it).</summary>
        public static bool DevCrossesObstacle(Vector3 from, Vector3 to, bool fromHouse)
        {
            SmoothWorld world = SmoothWorld.Instance;
            if (world == null || world.Nav == null) return false;
            List<Vector3> way = Way(from, to, fromHouse, false);
            // The piece between the threshold of the door and the point in front of it goes through the building, by design: it is not looked at.
            for (int i = 1; i < way.Count; i++)
            {
                if (fromHouse ? i == 1 : i == way.Count - 1) continue;
                bool startsAtEnd = fromHouse ? i == 2 : i == 1, endsAtEnd = fromHouse ? i == way.Count - 1 : i == way.Count - 2;
                if (!world.Nav.ClearBetween(world.ToMap(way[i - 1]), world.ToMap(way[i]), startsAtEnd ? EndSlack : 0f, endsAtEnd ? EndSlack : 0f)) return true;
            }
            return false;
        }

        /// <summary>The way is found on the graph of the data (not on the reserve NavMap), or there is no Great Lodge door.</summary>
        public static bool DevWayOnGraph(Vector3 from, Vector3 to, bool fromHouse)
        {
            return OnGraph(from, to, fromHouse);
        }

        /// <summary>The way, for the dev lines and the checks.</summary>
        public static List<Vector3> DevWay(Vector3 from, Vector3 to, bool fromHouse) => Way(from, to, fromHouse, false);

        /// <summary>The distance of the first point of a walk from the door threshold (world), samples of the dev checks.</summary>
        public static float DevStartWorst, DevStarts, DevDoorSamples, DevDoorShut;
        public static void DevReset() { DevGraphWays = 0; DevFallbackWays = 0; DevFallbackLog.Clear(); DevStartWorst = 0f; DevStarts = 0f; DevFacing = "none"; DevDoorSamples = 0f; DevDoorShut = 0f; }
#endif

        const float EndSlack = 40f; // map pixels at the two ends of a way that are not looked at: the beaver starts or ends beside a sign, a trunk or the door

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Ways that were found on the graph of the data, and ways that had to use the NavMap (nothing on the graph); for the dev checks.</summary>
        public static int DevGraphWays, DevFallbackWays;
        /// <summary>How the walking beaver of the map was drawn last ("back", "front", "side left", "side right"; "none" before one walked).</summary>
        public static string DevFacing = "none";
        /// <summary>The walks that used the reserve (what they were: from, to), for the report of the scenario run.</summary>
        public static readonly List<string> DevFallbackLog = new List<string>();
#endif

        // The corners of the way in world units. With the door of the Great Lodge: the graph of the data (GameBalance.mapPaths) from the point in front of the door to the goal (or back),
        // round everything the NavMap says is blocked; the NavMap alone is only the reserve, when the graph has no way (a warning in the dev log).
        static List<Vector3> Way(Vector3 from, Vector3 to, bool fromHouse, bool count)
        {
            SmoothWorld world = SmoothWorld.Instance;
            if (world == null || world.Nav == null) return new List<Vector3> { from, to };

            if (VillageVisuals.HasLodgeDoor)
            {
                Vector3 front = VillageVisuals.LodgeDoorFront;
                Vector3 start = fromHouse ? front : from, end = fromHouse ? to : front;
                var graphWay = new List<LodgePoint>();
                System.Func<LodgePoint, LodgePoint, bool> free = (p, q) =>
                {
                    bool atStart = Near(p, start), atEnd = Near(q, end), atStart2 = Near(q, start), atEnd2 = Near(p, end);
                    return world.Nav.ClearBetween(world.ToMap(new Vector3(p.X, p.Y, 0f)), world.ToMap(new Vector3(q.X, q.Y, 0f)), atStart || atEnd2 ? EndSlack : 0f, atEnd || atStart2 ? EndSlack : 0f);
                };
                if (PathGraph.MapWay(VillageVisuals.MapData, new LodgePoint(start.x, start.y), new LodgePoint(end.x, end.y), free, graphWay, fromHouse ? PathQuality.DoorSnapRadius : PathQuality.SnapRadius, fromHouse ? PathQuality.SnapRadius : PathQuality.DoorSnapRadius))
                {
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                    if (count) DevGraphWays++;
#endif
                    var result = new List<Vector3>();
                    if (fromHouse) result.Add(from);
                    foreach (LodgePoint p in graphWay) result.Add(new Vector3(p.X, p.Y, 0f));
                    if (!fromHouse) result.Add(to);
                    return result;
                }
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                if (count)
                {
                    DevFallbackWays++;
                    string what = "from (" + start.x.ToString("0.0") + ", " + start.y.ToString("0.0") + ") to (" + end.x.ToString("0.0") + ", " + end.y.ToString("0.0") + ")";
                    if (DevFallbackLog.Count < 20) DevFallbackLog.Add(what);
                    Debug.LogWarning("[dev] map beaver: the graph of mapPaths has no way " + what + ": the NavMap is used");
                }
#endif
            }

            NavPoint doorFront = VillageVisuals.HasLodgeDoor ? world.ToMap(VillageVisuals.LodgeDoorFront) : world.DoorFront;
            List<NavPoint> points = fromHouse ? world.Nav.Out(world.ToMap(from), doorFront, world.ToMap(to))
                                              : world.Nav.Home(world.ToMap(from), doorFront, world.ToMap(to));
            var way = new List<Vector3>();
            foreach (NavPoint p in points) way.Add(world.WorldPoint(p.X, p.Y));
            way[0] = from;
            way[way.Count - 1] = to;
            return way;
        }

        // The same search as Way, only asking whether the graph has a way (the checks of the scenarios: they count nothing).
        static bool OnGraph(Vector3 from, Vector3 to, bool fromHouse)
        {
            SmoothWorld world = SmoothWorld.Instance;
            if (world == null || world.Nav == null || !VillageVisuals.HasLodgeDoor) return true;
            Vector3 front = VillageVisuals.LodgeDoorFront;
            Vector3 start = fromHouse ? front : from, end = fromHouse ? to : front;
            var graphWay = new List<LodgePoint>();
            System.Func<LodgePoint, LodgePoint, bool> free = (p, q) =>
            {
                bool atStart = Near(p, start), atEnd = Near(q, end), atStart2 = Near(q, start), atEnd2 = Near(p, end);
                return world.Nav.ClearBetween(world.ToMap(new Vector3(p.X, p.Y, 0f)), world.ToMap(new Vector3(q.X, q.Y, 0f)), atStart || atEnd2 ? EndSlack : 0f, atEnd || atStart2 ? EndSlack : 0f);
            };
            return PathGraph.MapWay(VillageVisuals.MapData, new LodgePoint(start.x, start.y), new LodgePoint(end.x, end.y), free, graphWay, fromHouse ? PathQuality.DoorSnapRadius : PathQuality.SnapRadius, fromHouse ? PathQuality.SnapRadius : PathQuality.DoorSnapRadius);
        }

        static bool Near(LodgePoint p, Vector3 v) => Mathf.Abs(p.X - v.x) < 0.0005f && Mathf.Abs(p.Y - v.y) < 0.0005f;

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
