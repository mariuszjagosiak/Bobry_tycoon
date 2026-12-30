using System.Collections;
using TMPro;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Placeholder visuals of the trips (made by code): a simple house, and ONE walking beaver per trip
    /// (it stands for the whole group). The beaver at the tree is only visible while trips run;
    /// a number over its head shows how many beavers work.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class TripVisuals : MonoBehaviour
    {
        const float UnloadedSeconds = 1f; // stands in the normal pose before it goes into the house

        static readonly Color WallBrown = new Color(0.55f, 0.35f, 0.18f);
        static readonly Color RoofRed = new Color(0.75f, 0.18f, 0.15f);
        static readonly Color DoorDark = new Color(0.25f, 0.14f, 0.07f);

        public static TripVisuals Instance { get; private set; }

        TripManager trips;
        Transform world;
        Sprite beaverSprite;
        BeaverAnimator treeBeaver;
        TMP_Text countLabel;
        bool treeBeaverShown;
        int walkersGoingToTree; // walkers that have not reached the tree yet
        int walkersGoingHome;
        int walkersGoingToPit;
        GameObject pitBeaver; // digs at the clay pit while clay trips run
        TMP_Text pitLabel;
        GameObject waiting; // the beaver at the house with wood that does not fit
        TMP_Text waitingLabel;
        BeaverSpriteAnimator waitingBeaver; // null without the smooth pictures
        GameObject waitingLogs; // the icon over its head: what the first waiting group carries
        TMP_Text waitingFull; // "Storage full" over the icon
        bool holding;
        float unloadedUntil;
        Vector3 doorPosition;
        Vector3 treePosition;

        /// <summary>The door of the house (world position): beavers leave and arrive here.</summary>
        /// <summary>Where the beavers of the map leave and arrive: the threshold of the Great Lodge (the Beaver Home door only without it).</summary>
        public Vector3 DoorPosition => VillageVisuals.HasLodgeDoor ? VillageVisuals.LodgeDoor : doorPosition;

        /// <summary>The picture of the beaver (null if the scene has none).</summary>
        public Sprite BeaverSprite => beaverSprite;

        public void Init(TripManager tripManager, Transform worldRoot)
        {
            Instance = this;
            trips = tripManager;
            world = worldRoot;

            // The same beaver picture as the beaver in the scene (a circle if the scene has no sprite).
            BeaverAnimator beaver = FindAnyObjectByType<BeaverAnimator>();
            treeBeaver = beaver;
            SpriteRenderer beaverRenderer = beaver != null ? beaver.GetComponentInChildren<SpriteRenderer>() : null;
            beaverSprite = beaverRenderer != null ? beaverRenderer.sprite : null;

            ForestTapArea tree = FindAnyObjectByType<ForestTapArea>();
            Vector3 treeFeet = tree != null ? tree.transform.position : new Vector3(-0.8f, -1.0f, 0f);
            treePosition = new Vector3(treeFeet.x + 0.3f, treeFeet.y - 0.05f, 0f);

            BuildHouse();

            // Nobody is at the tree before the first trip (the beaver is in the house).
            if (treeBeaver != null)
            {
                treeBeaver.SetWorking(false);
                // Number of working beavers: same style as the trip list, follows the beaver.
                countLabel = WorldText.Create(world, "WorkerCountText", Vector2.zero, new Vector2(40f, 14f),
                    new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
                countLabel.enabled = false;
            }
            trips.TripStarted += OnTripStarted;
            trips.TripReturned += OnTripReturned;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (trips == null) return;
            trips.TripStarted -= OnTripStarted;
            trips.TripReturned -= OnTripReturned;
        }

        // A brown box with a red roof and a dark door. Sorting orders 4..6: behind the beavers (7+).
        void BuildHouse()
        {
            if (BeaverHouse.Instance != null) // the smooth house is there already
            {
                doorPosition = BeaverHouse.Instance.DoorPosition;
                return;
            }

            var house = new GameObject("BeaverHouse").transform;
            house.SetParent(world, false);
            // On the left bank, right of the tree (WorldConfig says where).
            Vector3 feet = SmoothWorld.Instance != null ? SmoothWorld.Instance.HousePosition : new Vector3(2.3f, -1.25f, 0f);
            house.position = feet;

            ShapeFactory.Create("HouseWall", house, ShapeFactory.Square, WallBrown, new Vector2(0f, 0.4f), new Vector2(1.2f, 0.8f), 4);
            ShapeFactory.Create("HouseRoof", house, ShapeFactory.Square, RoofRed, new Vector2(0f, 0.95f), new Vector2(1.5f, 0.3f), 5);
            ShapeFactory.Create("HouseDoor", house, ShapeFactory.Square, DoorDark, new Vector2(0f, 0.22f), new Vector2(0.3f, 0.44f), 6);

            // The beavers leave and arrive at the door.
            doorPosition = new Vector3(feet.x, feet.y - 0.1f, 0f);
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Where the walkers of a trip go: the spot at the tree (world).</summary>
        public Vector3 DevTreeSpot => TreeSpot;
        /// <summary>A beaver digs at the clay pit now.</summary>
        public bool DevPitBeaver => pitBeaver != null && pitBeaver.activeSelf;
        /// <summary>"Storage full" is written over the waiting beaver now.</summary>
        public bool DevFullShown => waiting != null && waiting.activeSelf && waitingFull.enabled;
#endif

        // The walking beaver goes to (and comes from) the beaver standing at the tree.
        Vector3 TreeSpot => treeBeaver != null ? treeBeaver.transform.position : treePosition;

        // Clay is dug at the clay pit; the other trips go to the work tree.
        bool ToPit(Trip trip, out Vector3 goal)
        {
            if (trip.resource == ResourceType.Clay && VillageVisuals.TryClayWorkPoint(out goal)) return true;
            goal = TreeSpot;
            return false;
        }

        // The beaver at the pit and how many dig there, as at the tree.
        void ShowPit(int count)
        {
            bool shown = count > 0 && (walkersGoingToPit == 0 || (pitBeaver != null && pitBeaver.activeSelf));
            if (pitBeaver == null)
            {
                if (!shown || !VillageVisuals.TryClayWorkPoint(out Vector3 at)) return;
                pitBeaver = new GameObject("PitBeaver");
                if (world != null) pitBeaver.transform.SetParent(world, true);
                pitBeaver.transform.position = at;
                BeaverSpriteAnimator smooth = BeaverSpriteAnimator.Create(pitBeaver.transform, 7);
                if (smooth != null) smooth.Play(BeaverState.Chop, Vector2.right);
                else if (beaverSprite != null) ShapeFactory.Create("Sprite", pitBeaver.transform, beaverSprite, Color.white, Vector2.zero, Vector2.one, 7);
                DepthSorted.Add(pitBeaver);
                pitLabel = WorldText.Create(pitBeaver.transform, "PitCountText", new Vector2(0f, (smooth != null ? smooth.HeadHeight : 0.6f) + 0.03f), new Vector2(40f, 14f),
                                            new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
            }
            if (pitBeaver.activeSelf != shown) pitBeaver.SetActive(shown);
            pitLabel.enabled = shown && KeepScreenSize.Zoom >= SmallLabelsMinZoom;
            pitLabel.text = count.ToString();
        }

        void OnTripStarted(Trip trip)
        {
            bool pit = ToPit(trip, out Vector3 goal);
            if (pit) walkersGoingToPit++;
            else walkersGoingToTree++;
            StartCoroutine(Walk(DoorPosition, goal, true, pit));
        }

        void OnTripReturned(Trip trip, bool animate)
        {
            if (!animate) return; // it ended while the game was closed: no animation
            // The tree beaver is hidden by Update when the last trip is over, at the same moment.
            if (treeBeaver != null && trips.RunningCount == 0) HideTreeBeaver();
            walkersGoingHome++;
            ToPit(trip, out Vector3 from);
            StartCoroutine(Walk(from, DoorPosition, false, false));
        }

        void HideTreeBeaver()
        {
            treeBeaverShown = false;
            treeBeaver.SetWorking(false);
            if (countLabel != null) countLabel.enabled = false;
        }

        // While wood waits: the beaver with the logs. When it is all in the store: the normal pose for a moment,
        // then into the house (it is not seen there, like every free beaver).
        void ShowWaiting(int count, Trip first, bool full)
        {
            bool waits = count > 0 && (holding || walkersGoingHome == 0); // it comes when the walk home is over
            if (waiting == null)
            {
                if (!waits) return;
                waiting = BuildWaiting();
            }
            if (waits != holding)
            {
                holding = waits;
                if (waitingBeaver != null) waitingBeaver.Play(waits ? BeaverState.Hold : BeaverState.Idle, Vector2.down);
                waitingLogs.SetActive(waits);
                if (!waits) unloadedUntil = Time.time + UnloadedSeconds;
            }
            bool visible = waits || Time.time < unloadedUntil;
            waiting.SetActive(visible);
            waitingLabel.enabled = waits && KeepScreenSize.Zoom >= SmallLabelsMinZoom;
            waitingLabel.text = count.ToString();
            waitingFull.enabled = waits && full; // also far out: it says why the beavers do not go
            if (first != null) waitingLogs.GetComponent<SpriteRenderer>().sprite = ResourceIcons.Get(first.resource);
        }

        // A beaver with logs in front of the house, the wood icon over its head and how many wait.
        GameObject BuildWaiting()
        {
            var go = new GameObject("WaitingBeaver");
            if (world != null) go.transform.SetParent(world, true);
            go.transform.position = doorPosition + new Vector3(-0.3f, -0.35f, 0f);
            BeaverSpriteAnimator smooth = BeaverSpriteAnimator.Create(go.transform, 8);
            waitingBeaver = smooth;
            if (smooth != null) smooth.Play(BeaverState.Idle, Vector2.down);
            else if (beaverSprite != null)
                ShapeFactory.Create("Sprite", go.transform, beaverSprite, Color.white, Vector2.zero, Vector2.one, 8);
            DepthSorted.Add(go);

            float head = smooth != null ? smooth.HeadHeight : 0.6f;
            waitingLogs = ShapeFactory.Create("Logs", go.transform, ResourceIcons.Get(ResourceType.Wood), Color.white,
                                              new Vector2(0f, head + 0.2f), new Vector2(0.35f, 0.35f), DepthOrder.Floating).gameObject;
            waitingLabel = WorldText.Create(go.transform, "WaitingCountText", new Vector2(0.24f, head + 0.2f), new Vector2(40f, 14f),
                                            new Vector2(0f, 0.5f), TextAnchor.MiddleLeft, 12, "");
            waitingFull = WorldText.Create(go.transform, "WaitingFullText", new Vector2(0f, head + 0.42f), new Vector2(160f, 16f),
                                           new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 14, Texts.Get("storage.full"));
            return go;
        }

        void Update()
        {
            if (trips == null) return;

            int working = 0, digging = 0, waitingCount = 0;
            Trip firstWaiting = null;
            bool full = false;
            foreach (Trip trip in trips.Trips)
            {
                if (trips.IsWaiting(trip))
                {
                    waitingCount += trip.beaverIds.Count;
                    bool noRoom = trips.WaitsForRoom(trip);
                    if (firstWaiting == null || (noRoom && !full)) firstWaiting = trip;
                    full |= noRoom;
                }
                else if (ToPit(trip, out _)) digging += trip.beaverIds.Count;
                else working += trip.beaverIds.Count;
            }
            ShowWaiting(waitingCount, firstWaiting, full);
            ShowPit(digging);
            if (treeBeaver == null) return;

            if (!treeBeaverShown && working > 0 && walkersGoingToTree == 0)
            {
                // The first group has arrived (or the game started with trips already running).
                treeBeaverShown = true;
                treeBeaver.SetWorking(true);
            }
            else if (treeBeaverShown && working == 0)
            {
                HideTreeBeaver();
            }

            if (treeBeaverShown && countLabel != null)
            {
                countLabel.enabled = KeepScreenSize.Zoom >= SmallLabelsMinZoom;
                countLabel.text = working.ToString();
                // Over the head of the beaver. It is far below the trip list above the tree crown.
                Vector3 feet = treeBeaver.transform.position;
                countLabel.transform.position = new Vector3(feet.x, feet.y + treeBeaver.HeadHeight + 0.03f, 0f);
            }
        }

        static float SmallLabelsMinZoom => SmoothWorld.Instance != null ? SmoothWorld.Instance.Config.smallLabelsMinZoom : 0f;

        // One beaver walks for the whole group. toTree = true: it goes out to work and vanishes there (joins the beaver at the tree, or with toPit the one at the clay pit).
        IEnumerator Walk(Vector3 from, Vector3 to, bool toTree, bool toPit)
        {
            var go = new GameObject("WalkingBeaver");
            if (world != null) go.transform.SetParent(world, true);
            go.transform.position = from;
            // To the tree it walks, back home it carries the logs.
            BeaverSpriteAnimator smooth = BeaverSpriteAnimator.Create(go.transform, 8);
            if (smooth == null && beaverSprite != null)
                ShapeFactory.Create("Sprite", go.transform, beaverSprite, Color.white, Vector2.zero, Vector2.one, 8);
            else if (smooth == null)
                ShapeFactory.Create("Body", go.transform, ShapeFactory.Circle, new Color(0.58f, 0.37f, 0.18f),
                    new Vector2(0f, 0.25f), new Vector2(0.5f, 0.4f), 8);

            DepthSorted.Add(go);
            yield return BeaverWalk.Run(go.transform, smooth, toTree ? BeaverState.Walk : BeaverState.Carry, from, to, toTree);

            Destroy(go);
            if (toPit) walkersGoingToPit--;
            else if (toTree) walkersGoingToTree--;
            else walkersGoingHome--;
        }
    }
}
