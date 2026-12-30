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

    /// <summary>One copy of the flint mountains (WorldConfig.mountains): the foot in world units, the size, mirroring, and whether it is the flint source.</summary>
    [System.Serializable]
    public class MountainSpot
    {
        [Tooltip("The middle of the bottom of the picture (world units).")]
        public Vector2 foot;
        [Tooltip("1 = mountainWidth wide.")]
        [Range(0.3f, 3f)] public float scale = 1f;
        [Tooltip("Mirrored left to right.")]
        public bool flip;
        [Tooltip("The flint source: the biggest copy, not mirrored (its dark vein is on the right).")]
        public bool flint;

        public MountainSpot() { }

        public MountainSpot(float x, float y, float scale, bool flip, bool flint)
        {
            foot = new Vector2(x, y);
            this.scale = scale;
            this.flip = flip;
            this.flint = flint;
        }

        public MountainPlace Place => new MountainPlace { X = foot.x, Y = foot.y, Scale = scale, Flip = flip, Flint = flint };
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
        [Tooltip("Farther out than this the writings that grow and shrink with the map (names, signs, the fog) are hidden; the other texts keep their size on the screen. Also the zoom of the old limit.")]
        [Range(0.1f, 1f)] public float minZoom = 0.4f;
        [Tooltip("The farthest the camera may go: it can show the whole world at once (the width of the world on a phone), but never farther than this.")]
        [Range(0.05f, 1f)] public float farMinZoom = 0.2f;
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

        [Header("Forest scatter (WORLD units, y up; the dev grid cell is 2 units: A1 is the top left corner of the world)")]
        [Tooltip("The corners of the area of the forest (a convex polygon): A1, E1, D6, A7 of the dev grid. The feet of the new trees stand inside it.")]
        public Vector2[] forestArea = { new Vector2(-23.04f, 5.12f), new Vector2(-14f, 5.12f), new Vector2(-16f, -6f), new Vector2(-23.04f, -8f) };
        [Tooltip("The seed of the random places: the same forest every time.")]
        public int forestSeed = 18;
        [Tooltip("How many trees are added to the ones of forestTrees (fewer if the area is full).")]
        [Min(0)] public int forestScatterCount = 36;
        [Tooltip("The feet of two trees are at least this far apart (world units).")]
        [Min(0.1f)] public float forestMinSpacing = 1.0f;
        [Range(0.5f, 1.5f)] public float forestScatterMinScale = 0.8f;
        [Range(0.5f, 1.5f)] public float forestScatterMaxScale = 1.2f;
        [Tooltip("No tree foot closer than this to a piece of the paths of GameBalance.mapPaths (world units).")]
        [Min(0f)] public float forestPathClearance = 0.85f;
        [Tooltip("The room in front of the sign of a source where no tree stands, so no crown hides it: half the width, the depth in front of the foot of the sign, the height over it (world units).")]
        public Vector3 forestSignRoom = new Vector3(1.8f, 2.5f, 0.3f);

        [Tooltip("The clearing at the work tree, where no other tree stands, so the beavers are seen on their way and at work: half the width, the depth in front of the foot of the tree, the height over it (world units).")]
        public Vector3 forestWorkRoom = new Vector3(1.9f, 3f, 1.2f);

        [Header("Clay pit (WORLD units)")]
        [Tooltip("The width of the picture of the clay pit (0 = no picture).")]
        [Min(0f)] public float clayPitWidth = 2.1f;

        [Tooltip("The sandy path from the bank to the clay pit (clay_path.png, over the lower map): the map pixel of its top left corner.")]
        public Vector2 clayPathCorner = new Vector2(0f, 1496f);

        [Header("Flint mountains (WORLD units, y up)")]
        [Tooltip("The corners of the area of the mountains (a quadrilateral): A8, D8, E11, A11 of the dev grid. The ground of every copy stands inside it.")]
        public Vector2[] mountainArea = { new Vector2(-23.04f, -8f), new Vector2(-16f, -8f), new Vector2(-14f, -15.36f), new Vector2(-23.04f, -15.36f) };
        [Tooltip("The ground of a copy may stand this much outside the area to the right (world units; at most half of its width).")]
        [Min(0f)] public float mountainSpill = 1.5f;
        [Tooltip("A copy at the left edge of the world may reach this far beyond it (the camera never shows what is beyond the edge).")]
        [Min(0f)] public float mountainLeftSpill = 1.5f;
        [Tooltip("A copy at the bottom of the world may reach this far under it: the foot of the picture is ragged, so its lowest part is empty (world units).")]
        [Min(0f)] public float mountainBottomSpill = 0.25f;
        [Tooltip("Every cell of the dev grid that the area touches must be covered by solid pixels of the mountains at least by this part of its area inside the area.")]
        [Range(0f, 1f)] public float mountainMinCover = 0.95f;
        [Tooltip("Two pictures may cover at most this part of the smaller one (solid pixels, mirroring counted).")]
        [Range(0f, 1f)] public float mountainMaxOverlap = 0.75f;
        [Tooltip("Two grounds (the lower halves, the obstacles) may cover at most this part of the smaller one.")]
        [Range(0f, 1f)] public float mountainMaxGroundOverlap = 0.9f;
        [Tooltip("The width of a copy of scale 1 (world units); its height follows the picture.")]
        [Min(0.5f)] public float mountainWidth = 1.35f;
        [Tooltip("Where beavers will stand to take flint, as parts of the picture of the flint copy: x from the left (the picture is mirrored, this is not), y up from the bottom.")]
        public Vector2 flintWork = new Vector2(0.66f, 0f);
        [Tooltip("The work point stands this far in front of the foot of the flint copy (down the screen, world units).")]
        [Min(0f)] public float flintWorkGap = 0.3f;
        [Tooltip("The copies: the foot, the size, mirroring. The flint one (exactly one, not mirrored, the biggest) is the place of the flint source.")]
        public MountainSpot[] mountains =
        {
            new MountainSpot(-19.68f, -8.82f, 2.183f, true, false), new MountainSpot(-21.39f, -8.83f, 2.029f, false, false), new MountainSpot(-17.56f, -8.83f, 2.215f, true, false),
            new MountainSpot(-17.43f, -9.44f, 2.167f, true, false), new MountainSpot(-19.62f, -9.48f, 2.201f, true, false), new MountainSpot(-23.04f, -9.62f, 2.192f, false, false),
            new MountainSpot(-21.47f, -9.69f, 2.165f, false, false), new MountainSpot(-15.76f, -9.89f, 2.115f, true, false), new MountainSpot(-18.69f, -9.96f, 1.871f, false, false),
            new MountainSpot(-17.67f, -9.98f, 2.028f, true, false), new MountainSpot(-21.47f, -10.43f, 2.207f, true, false), new MountainSpot(-17.01f, -10.43f, 2.036f, true, false),
            new MountainSpot(-19.85f, -10.47f, 1.911f, false, false), new MountainSpot(-15.49f, -10.53f, 1.439f, false, false), new MountainSpot(-18.48f, -10.64f, 2.118f, true, false),
            new MountainSpot(-22.91f, -10.75f, 2.156f, false, false), new MountainSpot(-20.47f, -10.78f, 1.157f, false, false), new MountainSpot(-16.86f, -10.97f, 2.059f, false, false),
            new MountainSpot(-18.62f, -11.23f, 2.162f, true, false), new MountainSpot(-15.44f, -11.25f, 1.715f, true, false), new MountainSpot(-19.65f, -11.4f, 2.12f, true, false),
            new MountainSpot(-21.52f, -11.4f, 2.25f, false, true), new MountainSpot(-17.11f, -11.44f, 1.92f, false, false), new MountainSpot(-20.95f, -11.62f, 0.495f, true, false),
            new MountainSpot(-16.32f, -11.69f, 1.619f, true, false), new MountainSpot(-18.18f, -11.77f, 2.211f, true, false), new MountainSpot(-22.76f, -11.89f, 1.723f, true, false),
            new MountainSpot(-20.06f, -11.94f, 1.314f, true, false), new MountainSpot(-19.93f, -12.15f, 0.99f, true, false), new MountainSpot(-22.22f, -12.21f, 1.087f, false, false),
            new MountainSpot(-18.61f, -12.26f, 1.797f, false, false), new MountainSpot(-17.45f, -12.39f, 1.856f, false, false), new MountainSpot(-16.34f, -12.51f, 1.903f, true, false),
            new MountainSpot(-19.23f, -12.6f, 1.577f, true, false), new MountainSpot(-21.67f, -12.67f, 1.839f, false, false), new MountainSpot(-15.24f, -12.85f, 1.994f, false, false),
            new MountainSpot(-18.16f, -12.91f, 1.965f, false, false), new MountainSpot(-16.81f, -13.01f, 1.674f, true, false), new MountainSpot(-20.03f, -13.21f, 2.146f, false, false),
            new MountainSpot(-21.73f, -13.46f, 1.908f, true, false), new MountainSpot(-16.09f, -13.46f, 1.951f, false, false), new MountainSpot(-18.8f, -13.52f, 1.886f, true, false),
            new MountainSpot(-23.05f, -13.53f, 2.048f, false, false), new MountainSpot(-17.46f, -13.65f, 1.89f, false, false), new MountainSpot(-20.66f, -13.73f, 1.873f, true, false),
            new MountainSpot(-14.76f, -13.98f, 2.017f, false, false), new MountainSpot(-16.59f, -14.01f, 2.069f, true, false), new MountainSpot(-21.62f, -14.04f, 1.874f, true, false),
            new MountainSpot(-19.73f, -14.13f, 1.904f, false, false), new MountainSpot(-18.07f, -14.2f, 2.098f, true, false), new MountainSpot(-22.73f, -14.24f, 1.388f, false, false),
            new MountainSpot(-15.65f, -14.25f, 1.68f, false, false), new MountainSpot(-16.85f, -14.37f, 1.346f, false, false), new MountainSpot(-21.81f, -14.51f, 1.68f, true, false),
            new MountainSpot(-17.76f, -14.73f, 1.944f, false, false), new MountainSpot(-18.88f, -14.73f, 1.705f, true, false), new MountainSpot(-20.7f, -14.8f, 2.148f, false, false),
            new MountainSpot(-15.7f, -14.94f, 1.986f, false, false), new MountainSpot(-21.64f, -15.27f, 2.005f, false, false), new MountainSpot(-18.26f, -15.28f, 1.652f, true, false),
            new MountainSpot(-16.9f, -15.32f, 2.148f, true, false), new MountainSpot(-20.61f, -15.33f, 1.711f, true, false), new MountainSpot(-15.42f, -15.33f, 1.108f, true, false),
            new MountainSpot(-19.4f, -15.35f, 2.051f, true, false), new MountainSpot(-22.69f, -15.47f, 2.163f, true, false), new MountainSpot(-14.39f, -15.6f, 2.159f, true, false),
            new MountainSpot(-17.36f, -15.6f, 2.083f, false, false), new MountainSpot(-20.98f, -15.6f, 1.736f, true, false)
        };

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

        [Header("Buttons Orders, Market, Storage, Quests (a column under the level panel; units of a 1920x1080 screen)")]
        [Min(60f)] public float hudButtonWidth = 210f;
        [Min(40f)] public float hudButtonHeight = 82f;
        [Tooltip("The space between two buttons, and between the level panel and the first one.")]
        [Min(0f)] public float hudButtonGap = 18f;
        [Min(18)] public int hudButtonFont = 34;
        [Tooltip("The red number of the Orders button: its size (its font is 62 percent of it).")]
        [Min(20f)] public float hudBadgeSize = 44f;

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
