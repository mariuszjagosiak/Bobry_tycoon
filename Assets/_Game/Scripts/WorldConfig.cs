using UnityEngine;

namespace BeaverTown
{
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

        [Header("Bridges")]
        [Tooltip("The map row (from the top) of the middle of each bridge. Rows below 1024 are in the lower map.")]
        public int[] bridgeRows = { 400, 690 };
        [Tooltip("How far a bridge reaches onto each bank, as a part of the water width.")]
        [Range(0f, 0.5f)] public float bridgeMargin = 0.12f;

        [Header("Village (feet positions, map pixels)")]
        public Vector2 treeFeet = new Vector2(170f, 640f);
        public Vector2 houseFeet = new Vector2(355f, 600f);

        [Header("Camera")]
        [Tooltip("The map pixel in the middle of the screen at the start.")]
        public Vector2 cameraStart = new Vector2(560f, 540f);
        [Tooltip("A finger that moves farther than this part of the screen height drags and does not tap.")]
        [Range(0.002f, 0.1f)] public float tapThreshold = 0.015f;
        [Tooltip("How fast the gliding after a drag stops (bigger = sooner).")]
        [Min(0.5f)] public float glideDamping = 5f;
        [Tooltip("The fastest the camera glides (units per second).")]
        [Min(1f)] public float maxGlideSpeed = 25f;

        [Header("Tree and house")]
        [Tooltip("Height of the tree (world units).")]
        [Min(0.5f)] public float treeHeight = 2f;
        [Tooltip("Height of the house, as a number of standing beavers.")]
        [Min(0.5f)] public float houseHeightInBeavers = 2.2f;
        public TreeEffectSettings tree = new TreeEffectSettings();
        public HouseSettings house = new HouseSettings();

        [Header("Toll animals")]
        public AnimalSettings animals = new AnimalSettings();

        [Header("Construction dust")]
        public DustSettings dust = new DustSettings();
    }
}
