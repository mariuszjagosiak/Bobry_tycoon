using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Placeholder visuals of the trips (made by code): a simple house, and beaver sprites that walk
    /// from the house to the tree when a trip starts and back when it ends.
    /// </summary>
    public class TripVisuals : MonoBehaviour
    {
        const float WalkSeconds = 1.5f;
        const int MaxWalkers = 8;

        // The house stands right of the beaver, away from the tree (the tree crown is left of x = 0.3).
        static readonly Vector2 HouseFeet = new Vector2(2.3f, -1.25f);

        static readonly Color WallBrown = new Color(0.55f, 0.35f, 0.18f);
        static readonly Color RoofRed = new Color(0.75f, 0.18f, 0.15f);
        static readonly Color DoorDark = new Color(0.25f, 0.14f, 0.07f);

        TripManager trips;
        Transform world;
        Sprite beaverSprite;
        Vector3 doorPosition;
        Vector3 treePosition;

        public void Init(TripManager tripManager, Transform worldRoot)
        {
            trips = tripManager;
            world = worldRoot;

            // The same beaver picture as the beaver in the scene (a circle if the scene has no sprite).
            BeaverAnimator beaver = FindAnyObjectByType<BeaverAnimator>();
            SpriteRenderer beaverRenderer = beaver != null ? beaver.GetComponentInChildren<SpriteRenderer>() : null;
            beaverSprite = beaverRenderer != null ? beaverRenderer.sprite : null;

            TreeChopper tree = FindAnyObjectByType<TreeChopper>();
            Vector3 treeFeet = tree != null ? tree.transform.position : new Vector3(-0.8f, -1.0f, 0f);
            treePosition = new Vector3(treeFeet.x + 0.3f, treeFeet.y - 0.05f, 0f);

            BuildHouse();
            trips.TripStarted += OnTripStarted;
            trips.TripReturned += OnTripReturned;
        }

        void OnDestroy()
        {
            if (trips == null) return;
            trips.TripStarted -= OnTripStarted;
            trips.TripReturned -= OnTripReturned;
        }

        // A brown box with a red roof and a dark door. Sorting orders 4..6: behind the beavers (7+).
        void BuildHouse()
        {
            var house = new GameObject("BeaverHouse").transform;
            house.SetParent(world, false);
            house.localPosition = new Vector3(HouseFeet.x, HouseFeet.y, 0f);

            ShapeFactory.Create("HouseWall", house, ShapeFactory.Square, WallBrown, new Vector2(0f, 0.4f), new Vector2(1.2f, 0.8f), 4);
            ShapeFactory.Create("HouseRoof", house, ShapeFactory.Square, RoofRed, new Vector2(0f, 0.95f), new Vector2(1.5f, 0.3f), 5);
            ShapeFactory.Create("HouseDoor", house, ShapeFactory.Square, DoorDark, new Vector2(0f, 0.22f), new Vector2(0.3f, 0.44f), 6);

            // The beavers leave and arrive at the door.
            doorPosition = new Vector3(HouseFeet.x, HouseFeet.y - 0.1f, 0f);
            if (world != null) doorPosition = world.TransformPoint(doorPosition);
        }

        void OnTripStarted(Trip trip)
        {
            StartCoroutine(Walk(trip.beaverIds.Count, doorPosition, treePosition));
        }

        void OnTripReturned(Trip trip, bool animate)
        {
            if (!animate) return; // it ended while the game was closed: no animation
            StartCoroutine(Walk(trip.beaverIds.Count, treePosition, doorPosition));
        }

        IEnumerator Walk(int beaverCount, Vector3 from, Vector3 to)
        {
            int n = Mathf.Min(beaverCount, MaxWalkers);
            var walkers = new List<Transform>();
            for (int i = 0; i < n; i++)
            {
                // The beavers walk side by side with a small offset, so they do not sit on top of each other.
                var go = new GameObject("WalkingBeaver" + (i + 1));
                if (world != null) go.transform.SetParent(world, true);
                if (beaverSprite != null)
                    ShapeFactory.Create("Sprite", go.transform, beaverSprite, Color.white, Vector2.zero, Vector2.one, 8);
                else
                    ShapeFactory.Create("Body", go.transform, ShapeFactory.Circle, new Color(0.58f, 0.37f, 0.18f),
                        new Vector2(0f, 0.25f), new Vector2(0.5f, 0.4f), 8);
                walkers.Add(go.transform);
            }

            float time = 0f;
            while (time < WalkSeconds)
            {
                time += Time.deltaTime;
                float t = Mathf.Clamp01(time / WalkSeconds);
                for (int i = 0; i < walkers.Count; i++)
                {
                    if (walkers[i] == null) continue;
                    var offset = new Vector3((i - (walkers.Count - 1) * 0.5f) * 0.18f, (i % 2) * 0.06f, 0f);
                    float hop = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 6f)) * 0.06f; // little steps
                    walkers[i].position = Vector3.Lerp(from, to, t) + offset + new Vector3(0f, hop, 0f);
                }
                yield return null;
            }

            foreach (Transform w in walkers)
            {
                if (w != null) Destroy(w.gameObject);
            }
        }
    }
}
