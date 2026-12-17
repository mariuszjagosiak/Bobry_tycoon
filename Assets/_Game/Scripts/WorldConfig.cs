using UnityEngine;

namespace BeaverTown
{
    /// <summary>When the development checks report a problem (world units).</summary>
    [System.Serializable]
    public class VisualCheckSettings
    {
        [Tooltip("An animal's feet may be this far from the deck.")]
        public float animalFeetTolerance = 0.06f;
        [Tooltip("A beaver's middle may be this far over the water edge.")]
        public float beaverWaterTolerance = 0.02f;
        [Tooltip("The most the feet may move between two pictures.")]
        public float footJumpThreshold = 0.04f;
        [Tooltip("The most the visible height may change between two pictures.")]
        public float heightJumpThreshold = 0.2f;
        [Tooltip("The most a bridge may reach farther onto one bank than onto the other.")]
        public float bridgeUnevenThreshold = 0.3f;
        [Tooltip("The most a bridge may be tilted (degrees).")]
        public float bridgeTiltThreshold = 0.1f;
        [Tooltip("A tree may cover this much of the house.")]
        public float treeHouseOverlap = 0.15f;
    }

    /// <summary>
    /// The settings of the big world. The asset is Assets/_Game/Resources/WorldConfig; select it and change the
    /// numbers in the Inspector (they are read when Play starts). Positions are pixels of map_background.png,
    /// counted from its top left corner.
    /// </summary>
    [CreateAssetMenu(fileName = "WorldConfig", menuName = "BeaverTown/World Config")]
    public class WorldConfig : ScriptableObject
    {
        [Header("Map")]
        [Tooltip("Map pixels in one world unit (smaller = a bigger world).")]
        [Min(10f)] public float mapPixelsPerUnit = 100f;
        [Tooltip("Width of the soft edge between the map and the grass on the sides (map pixels).")]
        [Min(0)] public int grassBlendPixels = 160;
        [Tooltip("The height of the world in map heights (the copies go downwards).")]
        [Range(1, 6)] public int worldRows = 2;
        [Tooltip("The width of the world in map widths: the map in the middle, grass on both sides.")]
        [Range(3f, 8f)] public float worldColumns = 3f;

        [Header("Great Lodge (feet, map pixels; left of the map is negative)")]
        [Tooltip("The foot of the Great Lodge: the middle of the bottom of its picture (the same point for all four stages). Map pixels: x from the left of the map, row from its top.")]
        public Vector2 greatLodgeFoot = new Vector2(186f, 1092f);
        [Tooltip("The Great Lodge may stand on the sand of the bank (beavers build by the water) but its right side keeps at least this far from the water (world units).")]
        [Range(0f, 1f)] public float greatLodgeWaterMargin = 0.15f;
        [Tooltip("Its height as a multiple of the height of the house.")]
        [Range(1f, 3f)] public float greatLodgeScale = 1.5f;
        [Tooltip("The Great Lodge has four stages (pictures); the biggest one is as high as the old house picture times this; the others share its pixel size, so they are smaller.")]
        [Range(0.5f, 2f)] public float greatLodgeStageScale = 1f;

        [Header("Dev grid (F8; only the editor and development builds)")]
        [Tooltip("The side of one square (world units).")]
        [Range(0.5f, 10f)] public float devGridCell = 2f;
        [Tooltip("Every this many squares the line is a main one.")]
        [Range(1, 20)] public int devGridMajorEvery = 5;

        [Header("Bridges")]
        [Tooltip("The map row (from the top) of the middle of each bridge. Rows below 1024 are in the lower map. Choose rows where the river is about as wide and both banks run alike.")]
        public int[] bridgeRows = { 400, 640 };
        [Tooltip("The most a bridge is tilted to follow the river (degrees).")]
        [Range(0f, 6f)] public float maxBridgeTilt = 0f;
        [Tooltip("How far a bridge reaches onto each bank, as a part of the water width.")]
        [Range(0f, 0.5f)] public float bridgeMargin = 0.12f;
        [Tooltip("A bridge reaches at least this far onto each bank (map pixels).")]
        [Min(0f)] public float bridgeMinReach = 40f;
        [Tooltip("The smallest size of a bridge, as a part of the base size shared by all bridges.")]
        [Range(0.5f, 1f)] public float bridgeScaleMin = 0.85f;
        [Tooltip("The biggest size of a bridge, as a part of the base size shared by all bridges.")]
        [Range(1f, 1.5f)] public float bridgeScaleMax = 1.15f;
        [Tooltip("The widths of the bridges may differ by this part at most (a warning in the Console if not).")]
        [Range(0f, 0.3f)] public float bridgeWidthTolerance = 0.08f;
        [Tooltip("The rows of two bridges are at least this far apart, so signs and labels do not meet (map pixels).")]
        [Min(0f)] public float minBridgeSpacing = 230f;

        [Header("Zoom (1 = the view of 10 x 5.6 units; smaller shows more)")]
        [Range(0.1f, 1f)] public float minZoom = 0.4f;
        [Tooltip("Farther out than this the numbers over the working beavers are hidden.")]
        [Range(0.3f, 1f)] public float smallLabelsMinZoom = 0.55f;
        [Range(1f, 4f)] public float maxZoom = 2f;
        [Range(0.3f, 4f)] public float startZoom = 0.57f;
        [Tooltip("One notch of the mouse wheel changes the zoom this many times.")]
        [Range(1.02f, 1.5f)] public float wheelZoomStep = 1.15f;
        [Tooltip("How fast the zoom follows the wheel (bigger = sooner).")]
        [Min(1f)] public float zoomSmoothing = 12f;

        [Header("Forest (feet positions, map pixels; left of the map is negative)")]
        [Tooltip("The tree nearest to the house is the one the beavers work at.")]
        public Vector2[] forestTrees =
        {
            new Vector2(10f, 735f), new Vector2(-130f, 640f), new Vector2(-250f, 700f), new Vector2(-90f, 540f),
            new Vector2(-230f, 560f), new Vector2(-160f, 790f), new Vector2(-190f, 930f), new Vector2(-270f, 860f),
            new Vector2(-420f, 620f), new Vector2(-400f, 780f), new Vector2(-330f, 500f)
        };
        [Tooltip("No tree stands closer to the water than this (map pixels).")]
        [Min(0f)] public float treeWaterMargin = 60f;
        [Tooltip("The forest (moved as a whole) starts this far from the left edge of the world (part of the map width).")]
        [Min(0f)] public float forestLeftMargin = 0.04f;

        [Header("Village on the left bank (map pixels)")]
        [Tooltip("Not used since the forest (forestTrees says where the trees are).")]
        public int treeRow = 700;
        [Min(0f)] public float treeBankGap = 40f;
        public int houseRow = 640;
        [Min(0f)] public float houseBankGap = 225f;
        [Tooltip("The house stands this much left of its place by the water (part of the map width).")]
        [Range(0f, 0.3f)] public float houseShiftLeft = 0.13f;
        [Tooltip("The sign of a bridge that is not built stands this far left of where its ramp will land (map pixels).")]
        [Min(0f)] public float signBridgeGap = 40f;
        [Tooltip("The house stands this much higher than houseRow (part of the map height).")]
        [Range(0f, 0.2f)] public float houseShiftUp = 0.065f;
        [Tooltip("The roof stays this far under the top of the start view, under the resource counter (pixels of a 1920x1080 screen).")]
        [Min(0f)] public float houseSafeTop = 90f;
        [Tooltip("The signs of the bridges (on the left bank) keep this far from the water (map pixels).")]
        [Min(0f)] public float signWaterMargin = 60f;
        [Tooltip("Not used since the forest.")]
        [Range(0f, 0.5f)] public float minTreeHouseGap = 0.15f;
        [Tooltip("How far the building beaver stands from the water edge (world units, to its middle).")]
        [Min(0f)] public float builderBankGap = 0.6f;

        [Header("Walking")]
        [Tooltip("Beavers and animals move over the map at this part of their speed (the walk pictures keep their pace). Trips, building and tolls go by the clock and do not change.")]
        [Range(0.1f, 1f)] public float walkSpeedMultiplier = 0.6f;

        [Header("Walking around things (map pixels)")]
        [Tooltip("The ground the house stands on: its width, and its depth behind the row of its feet.")]
        [Min(0f)] public float houseFootprintWidth = 200f;
        [Min(0f)] public float houseFootprintDepth = 70f;
        [Tooltip("Where beavers go first after the door: from the feet of the house (x to the right, y to the viewer).")]
        public Vector2 doorFront = new Vector2(-37f, 34f);
        [Tooltip("Radius of a tree trunk (the same size for every tree, times its scale).")]
        [Min(0f)] public float treeTrunkRadius = 22f;
        [Tooltip("The ground the post of a bridge sign stands on.")]
        [Min(0f)] public float signPostWidth = 60f;
        [Min(0f)] public float signPostDepth = 20f;
        [Tooltip("How far the ways of the beavers keep from obstacles and water.")]
        [Min(0f)] public float obstacleMargin = 14f;
        [Tooltip("Size of the squares the ways are searched on (smaller = finer and slower).")]
        [Range(4f, 24f)] public float navCell = 8f;
        [Tooltip("The walking beaver turns from side view to front or back only if that way is this much stronger.")]
        [Range(1f, 2f)] public float turnHysteresis = 1.3f;

        [Header("Ramps of the bridge levels 1-5 (part of the bridge width; the heights are in GameBalance)")]
        public BridgeRamp[] ramps =
        {
            new BridgeRamp(0.27f), new BridgeRamp(0.25f), new BridgeRamp(0.15f),
            new BridgeRamp(0.18f), new BridgeRamp(0.16f)
        };

        [Header("Camera")]
        [Tooltip("The map pixel in the middle of the screen at the start.")]
        public Vector2 cameraStart = new Vector2(-130f, 640f);
        [Tooltip("A finger that moves farther than this part of the screen height drags and does not tap.")]
        [Range(0.002f, 0.1f)] public float tapThreshold = 0.015f;
        [Tooltip("How fast the gliding after a drag stops (bigger = sooner).")]
        [Min(0.5f)] public float glideDamping = 5f;
        [Tooltip("The fastest the camera glides (units per second).")]
        [Min(1f)] public float maxGlideSpeed = 25f;

        [Header("Tree and house")]
        [Tooltip("Height of the tree (world units).")]
        [Min(0.5f)] public float treeHeight = 2.6f;
        [Tooltip("Height of the house, as a number of standing beavers.")]
        [Min(0.5f)] public float houseHeightInBeavers = 2.2f;
        public TreeEffectSettings tree = new TreeEffectSettings();
        public HouseSettings house = new HouseSettings();

        [Header("World labels")]
        [Tooltip("\"Building\" and \"Upgrading\" get smaller with the map; under this font size on the screen only the time stays on the bridge (screen pixels).")]
        [Min(8f)] public float minWorldLabelPixels = 14f;

        [Header("Messages")]
        [Tooltip("Not used since the resource row at the top is gone (the messages are at the top edge).")]
        [Min(0f)] public float messageGap = 60f;
        [Min(0.5f)] public float messageSeconds = 3f;
        [Min(0f)] public float messageFadeSeconds = 0.25f;

        [Header("Readable texts")]
        [Tooltip("No text is smaller than this on a 2688x1242 screen (pixels).")]
        [Range(10f, 40f)] public float minTextPixels = 22f;
        [Tooltip("The signs at the bridges are this many times bigger than their first size.")]
        [Range(1f, 1.25f)] public float signScale = 1.25f;
        [Tooltip("The list of trips stays this far from the edges of the screen (pixels of a 1920x1080 screen).")]
        [Min(0f)] public float tripListMarginLeft = 20f;
        [Min(0f)] public float tripListMarginRight = 20f;
        [Min(0f)] public float tripListMarginTop = 140f;
        [Min(0f)] public float tripListMarginBottom = 175f;

        [Header("Taps")]
        [Tooltip("A tap this far (world units) next to the visible part of a bridge or a tree still hits it.")]
        [Min(0f)] public float tapReach = 0.1f;

        [Header("Carrying beaver")]
        [Tooltip("The extra bobbing while carrying logs. Off: the walk pictures are enough.")]
        public bool carryBob = false;
        [Tooltip("Height of that bobbing (world units).")]
        [Min(0f)] public float carryLift = 0.04f;

        [Header("Toll animals")]
        public AnimalSettings animals = new AnimalSettings();

        [Header("Construction dust")]
        public DustSettings dust = new DustSettings();

        [Header("Development checks (editor and development builds only)")]
        public VisualCheckSettings checks = new VisualCheckSettings();
    }
}
