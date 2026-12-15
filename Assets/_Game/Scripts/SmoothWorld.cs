using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// At Play: builds the big scrolling world from the smooth pictures, hides the old meadow and river of the
    /// baked scene, moves the village to the left bank and makes the camera draggable. The scene file is not
    /// changed. Must run before the trips and bridges are shown.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class SmoothWorld : MonoBehaviour
    {
        const string Folder = "Art/Smooth/";
        const int BackgroundOrder = -100;
        const int BridgeAlpha = 40;   // fainter pixels do not count for the box of a bridge
        const int DustCells = 4;
        public const int BridgeLooks = 5;

        static readonly string[] OldScenery = { "Meadow", "RiverBank", "River" };

        public static SmoothWorld Instance { get; private set; }

        readonly Sprite[] bridgeSprites = new Sprite[BridgeLooks];
        Color32[] mapPixels;
        RiverBanks banks;
        int mapWidth = 1536, mapHeight = 1024;
        Sprite[] dustSprites;
        Transform root;

        public WorldConfig Config { get; private set; }
        /// <summary>Feet of the house (world position).</summary>
        public Vector3 HousePosition { get; private set; }
        /// <summary>A parent that stays in the middle of the screen, for the counters drawn as world texts.</summary>
        public Transform Hud { get; private set; }
        /// <summary>The "World" object of the scene (may be null).</summary>
        public Transform World { get; private set; }

        public Sprite[] DustSprites => dustSprites;
        /// <summary>Where the beavers can walk.</summary>
        public NavMap Nav { get; private set; }
        /// <summary>The point in front of the door (map pixels).</summary>
        public NavPoint DoorFront { get; private set; }

        public NavPoint ToMap(Vector3 world)
        {
            float ppu = Config.mapPixelsPerUnit;
            return new NavPoint(world.x * ppu + mapWidth * 0.5f, mapHeight * 0.5f - world.y * ppu);
        }

        public void Build()
        {
            Instance = this;
            Config = Resources.Load<WorldConfig>("WorldConfig");
            if (Config == null) Config = ScriptableObject.CreateInstance<WorldConfig>();
            WorldMapMath.SetSize(Config.worldRows, Config.worldColumns);
            float ppu = Config.mapPixelsPerUnit;

            Transform world = null;
            var worldObject = GameObject.Find(SceneBuilder.WorldName);
            if (worldObject != null) world = worldObject.transform;
            World = world;

            root = new GameObject("SmoothBackground").transform;
            root.SetParent(world, false);

            var map = Load("map_background");
            var grass = Load("grass_tile");
            if (map != null && map.isReadable)
            {
                mapWidth = map.width;
                mapHeight = map.height;
                mapPixels = map.GetPixels32();
            }
            if (mapPixels != null && grass != null && grass.isReadable)
            {
                BuildBackground(map, grass);
                HideOldScenery(world);
            }
            else
            {
                Debug.LogError("Smooth world: map_background or grass_tile is missing (or not readable), the old background stays.");
            }

            if (mapPixels != null) banks = RiverBanks.Find(IsWater, mapWidth, mapHeight);
            PlaceVillage(ppu);
            BuildNav();
            LoadDust();
            SetupCamera(ppu);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        static Texture2D Load(string name)
        {
            var texture = Resources.Load<Texture2D>(Folder + name);
            if (texture == null) return null;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        static Sprite FullSprite(Texture2D texture, float ppu)
        {
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        }

        // ---- background ----

        void BuildBackground(Texture2D map, Texture2D grass)
        {
            float ppu = Config.mapPixelsPerUnit;
            int blend = Mathf.Clamp(Config.grassBlendPixels, 0, Math.Min(grass.width, mapWidth / 2));
            Color32[] tile = grass.GetPixels32();
            double[] tileMean = Mean(tile, grass.width, grass.height, 0, grass.width);

            Sprite mapSprite = FullSprite(map, ppu);
            var side = new Sprite[2];
            var soft = new Sprite[2];
            for (int s = 0; s < 2; s++) // 0 = left, 1 = right
            {
                double[] edge = Mean(mapPixels, mapWidth, mapHeight, s == 0 ? 0 : mapWidth - 1, 1);
                Color32[] tinted = Tinted(tile, edge, tileMean);
                side[s] = FullSprite(MakeTexture(tinted, grass.width, grass.height, TextureFormat.RGB24), ppu);
                if (blend > 0) soft[s] = FullSprite(SoftEdge(tinted, grass.width, grass.height, blend, s == 0), ppu);
            }

            foreach (WorldPiece piece in WorldMapMath.Layout(mapWidth, mapHeight, grass.width, blend, ppu))
            {
                Sprite sprite = piece.Kind == WorldPieceKind.Map ? mapSprite
                              : piece.Kind == WorldPieceKind.GrassLeft ? side[0]
                              : piece.Kind == WorldPieceKind.GrassRight ? side[1]
                              : piece.Kind == WorldPieceKind.BlendLeft ? soft[0] : soft[1];
                bool edge = piece.Kind == WorldPieceKind.BlendLeft || piece.Kind == WorldPieceKind.BlendRight;
                SpriteRenderer r = ShapeFactory.Create(piece.Kind.ToString(), root, sprite, Color.white,
                    new Vector2(piece.X, piece.Y), Vector2.one, edge ? BackgroundOrder + 1 : BackgroundOrder);
                r.flipX = piece.FlipX;
                r.flipY = piece.FlipY;
            }
        }

        static double[] Mean(Color32[] pixels, int width, int height, int firstColumn, int columns)
        {
            var sum = new double[3];
            for (int y = 0; y < height; y++)
            {
                for (int x = firstColumn; x < firstColumn + columns; x++)
                {
                    Color32 c = pixels[y * width + x];
                    sum[0] += c.r;
                    sum[1] += c.g;
                    sum[2] += c.b;
                }
            }
            for (int i = 0; i < 3; i++) sum[i] /= (double)height * columns;
            return sum;
        }

        static Color32[] Tinted(Color32[] tile, double[] edge, double[] tileMean)
        {
            float r = WorldMapMath.Tint(edge[0], tileMean[0]);
            float g = WorldMapMath.Tint(edge[1], tileMean[1]);
            float b = WorldMapMath.Tint(edge[2], tileMean[2]);
            var result = new Color32[tile.Length];
            for (int i = 0; i < tile.Length; i++)
            {
                result[i] = new Color32((byte)Mathf.Min(255f, tile[i].r * r), (byte)Mathf.Min(255f, tile[i].g * g),
                                        (byte)Mathf.Min(255f, tile[i].b * b), 255);
            }
            return result;
        }

        // The strip over the map edge: the grass tile mirrored at the edge, fading out into the map.
        static Texture2D SoftEdge(Color32[] tile, int tileWidth, int tileHeight, int blend, bool left)
        {
            var pixels = new Color32[blend * tileHeight];
            for (int y = 0; y < tileHeight; y++)
            {
                for (int d = 0; d < blend; d++) // d = pixels inside the map
                {
                    // The left tiles touch the map with their right side, the right tiles with their left side.
                    Color32 c = tile[y * tileWidth + (left ? tileWidth - 1 - d : d)];
                    c.a = (byte)(WorldMapMath.BlendAlpha(d, blend) * 255f);
                    pixels[y * blend + (left ? d : blend - 1 - d)] = c;
                }
            }
            return MakeTexture(pixels, blend, tileHeight, TextureFormat.RGBA32);
        }

        static Texture2D MakeTexture(Color32[] pixels, int width, int height, TextureFormat format)
        {
            var texture = new Texture2D(width, height, format, false);
            texture.SetPixels32(pixels);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.Apply(false, true);
            return texture;
        }

        static void HideOldScenery(Transform world)
        {
            if (world == null) return;
            foreach (string name in OldScenery)
            {
                Transform old = world.Find(name);
                if (old != null) old.gameObject.SetActive(false);
            }
        }

        // ---- village and camera ----

        Vector3 MapPoint(Vector2 pixel)
        {
            float ppu = Config.mapPixelsPerUnit;
            return new Vector3(WorldMapMath.WorldX(pixel.x, mapWidth, ppu), WorldMapMath.WorldY(pixel.y, mapHeight, ppu), 0f);
        }

        /// <summary>The water edge of the left or right bank at this height (world units).</summary>
        public float BankX(bool right, float worldY)
        {
            float ppu = Config.mapPixelsPerUnit;
            int row = Mathf.RoundToInt(mapHeight * 0.5f - worldY * ppu);
            float column = banks != null ? banks.BankX(right, row) : right ? 920f : 540f;
            return WorldMapMath.WorldX(column, mapWidth, ppu);
        }

        // A point on the left bank: this far from the water at this row.
        Vector2 LeftBankPoint(int row, float gap)
        {
            float edge = banks != null ? banks.LandX(false, row - 10, row + 5) : 540f;
            return new Vector2(edge - gap, row);
        }

        /// <summary>The height of the world in map pixels (all its maps).</summary>
        public float MapRows => WorldMapMath.Rows * mapHeight;

        /// <summary>The borders of the world (world units).</summary>
        public Rect WorldBounds
        {
            get
            {
                WorldMapMath.Bounds(mapWidth, mapHeight, Config.mapPixelsPerUnit, out float minX, out float maxX, out float minY, out float maxY);
                return Rect.MinMaxRect(minX, minY, maxX, maxY);
            }
        }

        /// <summary>
        /// Where the animals walk: the obstacles of the beavers (also the sign posts there are now), and at least
        /// waterGap pixels from the water.
        /// </summary>
        public NavMap AnimalNav(float waterGap)
        {
            var nav = NavMap.NearWater((x, row) => IsOpenWater(x, row), waterGap, Config.obstacleMargin, Config.navCell);
            if (Nav != null) nav.Obstacles.AddRange(Nav.Obstacles);
            return nav;
        }

        // Water, the house and the trunks; the bridges add their decks and sign posts.
        void BuildNav()
        {
            Nav = new NavMap(IsOpenWater) { Margin = Config.obstacleMargin, Cell = Config.navCell };

            NavPoint house = ToMap(HousePosition);
            Nav.Obstacles.Add(new NavObstacle
            {
                Name = "the house", X = house.X, Y = house.Y - Config.houseFootprintDepth * 0.5f,
                HalfWidth = Config.houseFootprintWidth * 0.5f, HalfHeight = Config.houseFootprintDepth * 0.5f
            });
            DoorFront = new NavPoint(house.X + Config.doorFront.x, house.Y + Config.doorFront.y);

            for (int i = 0; i < Forest.Count; i++)
            {
                float radius = Config.treeTrunkRadius * (i == WorkTree ? 1f : Forest[i].Scale);
                Nav.Obstacles.Add(new NavObstacle
                {
                    Name = "a tree trunk", X = Forest[i].X, Y = Forest[i].Row, HalfWidth = radius, HalfHeight = radius * 0.6f, Ellipse = true
                });
            }
        }

        bool IsOpenWater(float x, float row)
        {
            if (banks == null) return false;
            int r = Mathf.RoundToInt(row);
            return x > banks.BankX(false, r) && x < banks.BankX(true, r);
        }

        // The tree and the beaver beside it keep their distance from the baked scene.
        void PlaceVillage(float ppu)
        {
            houseSpot = HouseSpot();
            HousePosition = MapPoint(houseSpot);
            ForestTapArea tree = FindAnyObjectByType<ForestTapArea>();
            if (tree == null) return;
            PlantForest();
            Vector3 to = MapPoint(WorkTree >= 0 ? new Vector2(Forest[WorkTree].X, Forest[WorkTree].Row)
                                                : LeftBankPoint(Config.treeRow, Config.treeBankGap));
            Vector3 move = to - tree.transform.position;
            move.z = 0f;
            BeaverAnimator beaver = FindAnyObjectByType<BeaverAnimator>();
            tree.transform.position += move;
            if (beaver != null) beaver.transform.position += move;
        }

        /// <summary>The trees of the forest (map pixels) and which one the beavers work at (-1 = none).</summary>
        public readonly List<ForestSpot> Forest = new List<ForestSpot>();
        public int WorkTree { get; private set; } = -1;

        void PlantForest()
        {
            Forest.Clear();
            Vector2[] trees = Config.forestTrees ?? new Vector2[0];
            // The whole forest goes to the left edge of the world (one map width left of the map).
            var wanted = new List<ForestSpot>();
            for (int i = 0; i < trees.Length; i++) wanted.Add(ForestMath.Variation(i, trees[i].x, trees[i].y));
            float shift = ForestMath.ShiftToEdge(wanted, Config.treeHeight * Config.mapPixelsPerUnit,
                                                 -mapWidth + Config.forestLeftMargin * mapWidth);
            for (int i = 0; i < trees.Length; i++)
            {
                int row = Mathf.RoundToInt(trees[i].y);
                float bank = banks != null ? banks.LandX(false, row - 10, row + 5) : 540f;
                float x = trees[i].x - shift;
                Forest.Add(ForestMath.Variation(i, ForestMath.AwayFromWater(x, bank, Config.treeWaterMargin), row));
            }
            WorkTree = ForestMath.Nearest(Forest, houseSpot.x, houseSpot.y);
        }

        Vector2 houseSpot; // feet of the house (map pixels)

        float HouseHeightPixels => (float)(Config.houseHeightInBeavers * SpriteSheetMath.BeaverHeight) * Config.mapPixelsPerUnit;

        // Beside the water of houseRow, moved left, then moved up (not over the resource counter of the start view).
        Vector2 HouseSpot()
        {
            Vector2 spot = LeftBankPoint(Config.houseRow, Config.houseBankGap);
            spot.x -= Config.houseShiftLeft * mapWidth;
            float halfView = 2.8125f * Config.mapPixelsPerUnit / Mathf.Max(0.1f, Config.startZoom);
            float safeTop = Config.houseSafeTop * 2f * halfView / 1080f;
            spot.y = BankLayout.HouseRow(spot.y, Config.houseShiftUp * mapHeight, Config.cameraStart.y - halfView, safeTop, HouseHeightPixels);
            return spot;
        }

        List<MapRect> signs;

        /// <summary>The signs of all bridges on the left bank (map pixels; the bottom middle is the foot of the post).</summary>
        public List<MapRect> Signs(float aspect, float width, float height)
        {
            if (signs == null)
            {
                float ppu = Config.mapPixelsPerUnit;
                var decks = new List<MapRect>();
                int count = Config.bridgeRows != null ? Config.bridgeRows.Length : 0;
                for (int i = 0; i < count; i++)
                {
                    BridgeSpot bridge = Bridge(i, aspect);
                    decks.Add(DeckRect(bridge, bridge.Width * aspect));
                }
                Func<int, int, float> landX = (from, to) => banks != null ? banks.LandX(false, from, to) : 540f;
                MapRect house = BankLayout.House(houseSpot.x, houseSpot.y, HouseHeightPixels);
                signs = BankLayout.Signs(landX, decks, house, width * ppu, height * ppu, Config.signWaterMargin, Config.signBridgeGap);
            }
            return signs;
        }

        /// <summary>The column of the water edge at this row (map pixels).</summary>
        public float BankColumn(bool right, float row) =>
            banks != null ? banks.BankX(right, Mathf.RoundToInt(row)) : right ? 920f : 540f;

        /// <summary>The picture of a bridge as a rectangle on the map.</summary>
        public MapRect DeckRect(BridgeSpot bridge, float deckHeight)
        {
            NavPoint low = ToMap(new Vector3(bridge.Left, bridge.CenterY - deckHeight * 0.5f, 0f));
            NavPoint high = ToMap(new Vector3(bridge.Right, bridge.CenterY + deckHeight * 0.5f, 0f));
            return new MapRect(low.X, high.Y, high.X, low.Y);
        }

        /// <summary>The world position of a point of the map (pixels from its top left corner).</summary>
        public Vector3 WorldPoint(float x, float row) => MapPoint(new Vector2(x, row));

        void SetupCamera(float ppu)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Hud = new GameObject("HudAnchor").transform;
            WoodCounterUI counter = FindAnyObjectByType<WoodCounterUI>();
            if (counter != null) counter.transform.SetParent(Hud, false); // its position was measured from the screen middle

            Vector3 start = MapPoint(Config.cameraStart);
            WorldMapMath.Bounds(mapWidth, mapHeight, ppu, out float minX, out float maxX, out float minY, out float maxY);
            gameObject.AddComponent<CameraPanner>().Init(cam, Config, Hud, start, new Rect(minX, minY, maxX - minX, maxY - minY));
        }

        // ---- bridges and dust ----

        BridgePlace[] bridgePlaces;

        /// <summary>
        /// Where bridge number index lies: on its row, reaching equally far onto both banks, at its size.
        /// aspect = height / width of the bridge picture.
        /// </summary>
        public BridgeSpot Bridge(int index, float aspect)
        {
            float ppu = Config.mapPixelsPerUnit;
            if (banks == null) // only without a map picture
                return WorldMapMath.PlaceBridge(540, 920, WorldMapMath.BridgeRow(Config.bridgeRows, index, mapHeight),
                                                Config.bridgeMargin, mapWidth, mapHeight, ppu);

            if (bridgePlaces == null || index >= bridgePlaces.Length)
            {
                var rows = new int[Mathf.Max(index + 1, Config.bridgeRows != null ? Config.bridgeRows.Length : 0)];
                for (int i = 0; i < rows.Length; i++) rows[i] = WorldMapMath.BridgeRow(Config.bridgeRows, i, mapHeight);
                bridgePlaces = BridgeRows.Fit(banks, rows, Config.bridgeMargin, Config.bridgeMinReach, Config.bridgeScaleMin,
                                              Config.bridgeScaleMax, Config.maxBridgeTilt, aspect);
                string trouble = BridgeRows.Trouble(bridgePlaces, Config.bridgeWidthTolerance, Config.minBridgeSpacing);
                if (trouble != null) Debug.LogWarning("World: check bridgeRows, " + trouble + ".");
            }

            BridgePlace place = bridgePlaces[index];
            return new BridgeSpot
            {
                CenterX = WorldMapMath.WorldX((place.Left + place.Right) * 0.5f, mapWidth, ppu),
                CenterY = WorldMapMath.WorldY(place.Row, mapHeight, ppu),
                Width = place.Width / ppu,
                BaseWidth = place.BaseWidth / ppu,
                Tilt = place.Tilt
            };
        }

        bool IsWater(int x, int yFromTop)
        {
            Color32 c = mapPixels[(mapHeight - 1 - yFromTop) * mapWidth + x];
            return WorldMapMath.IsWater(c.r, c.g, c.b);
        }

        /// <summary>The picture of a bridge level, cut to what is visible (null if missing). Higher levels use the last one.</summary>
        public Sprite BridgeSprite(int level)
        {
            int i = Mathf.Clamp(level, 1, BridgeLooks) - 1;
            if (bridgeSprites[i] != null) return bridgeSprites[i];

            var texture = Load("bridge_" + (i + 1));
            if (texture == null || !texture.isReadable) return null;
            Color32[] pixels = texture.GetPixels32();
            var alpha = new byte[pixels.Length];
            for (int p = 0; p < pixels.Length; p++) alpha[p] = pixels[p].a;
            if (!WorldMapMath.TryBoundingBox(alpha, texture.width, texture.height, BridgeAlpha, out PixelBox box)) return null;

            bridgeSprites[i] = Sprite.Create(texture, new Rect(box.X, box.Y, box.Width, box.Height), new Vector2(0.5f, 0.5f),
                                             100f, 0, SpriteMeshType.FullRect);
            return bridgeSprites[i];
        }

        void LoadDust()
        {
            var texture = Load("dust");
            if (texture == null) return;
            dustSprites = new Sprite[DustCells];
            for (int i = 0; i < DustCells; i++)
            {
                SheetCell cell = SpriteSheetMath.Cell(texture.width, texture.height, i, DustCells);
                // One cell is one world unit at scale 1.
                dustSprites[i] = Sprite.Create(texture, new Rect(cell.X, cell.Y, cell.Width, cell.Height), new Vector2(0.5f, 0.5f),
                                               cell.Width, 0, SpriteMeshType.FullRect);
            }
        }
    }
}
