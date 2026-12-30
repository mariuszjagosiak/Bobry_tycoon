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

        /// <summary>The paths of the map (GameBalance.mapPaths), set by the bootstrap before Build: the new trees keep clear of them.</summary>
        public MapPaths PathData;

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
            BuildClayPath(ppu);
        }

        // The map picture is used twice, so the path to the clay pit is a picture of its own over the lower map (it also puts grass where the painted path ended in the meadow).
        void BuildClayPath(float ppu)
        {
            Texture2D path = Load("clay_path");
            if (path == null || WorldMapMath.Rows < 2) return;
            Vector3 middle = MapPoint(Config.clayPathCorner + new Vector2(path.width, path.height) * 0.5f);
            ShapeFactory.Create("ClayPath", root, FullSprite(path, ppu), Color.white, new Vector2(middle.x, middle.y), Vector2.one, BackgroundOrder + 2);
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

            // The flint mountains: the lower half of every picture is ground that no beaver crosses; behind the mountains (the upper half) the way is free.
            PlaceMountains();
            float ppu = Config.mapPixelsPerUnit;
            // One obstacle for each rectangle of the union of the grounds (the grounds overlap, so there are far fewer than copies); what lies beyond the edge of the world is cut off.
            Rect bounds = WorldBounds;
            foreach (float[] ground in MountainMath.MergeGrounds(Mountains, Config.mountainWidth, bounds.xMin, bounds.yMin))
            {
                NavPoint middle = ToMap(new Vector3((ground[0] + ground[2]) * 0.5f, (ground[1] + ground[3]) * 0.5f, 0f));
                Nav.Obstacles.Add(new NavObstacle
                {
                    Name = "a mountain", X = middle.X, Y = middle.Y, HalfWidth = (ground[2] - ground[0]) * 0.5f * ppu, HalfHeight = (ground[3] - ground[1]) * 0.5f * ppu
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
            WorkTree = ForestMath.Nearest(Forest, houseSpot.x, houseSpot.y); // the trees of forestTrees only: the scatter never changes the work tree
            OldTrees = Forest.Count;
            Scatter();
        }

        /// <summary>How many trees are the old ones of forestTrees (the others come from the scatter).</summary>
        public int OldTrees { get; private set; }

        /// <summary>The rules of the scatter, with the world taken from the map.</summary>
        public ScatterRules ScatterSettings()
        {
            WorldMapMath.Bounds(mapWidth, mapHeight, Config.mapPixelsPerUnit, out float minX, out _, out _, out float maxY);
            return new ScatterRules
            {
                Seed = Config.forestSeed, Count = Config.forestScatterCount, MinSpacing = Config.forestMinSpacing,
                MinScale = Config.forestScatterMinScale, MaxScale = Config.forestScatterMaxScale, TreeHeight = Config.treeHeight,
                TopLimit = maxY, LeftLimit = minX, FirstIndex = OldTrees
            };
        }

        /// <summary>The corners of an area of WorldConfig (world units).</summary>
        public static List<MapXY> Area(Vector2[] corners)
        {
            var area = new List<MapXY>();
            if (corners != null) foreach (Vector2 c in corners) area.Add(new MapXY(c.x, c.y));
            return area;
        }

        /// <summary>The signs of the sources (world, their feet) and the room in front of each that no tree stands in, and the clearing at the work tree.</summary>
        public List<AvoidBox> SignRooms()
        {
            var rooms = new List<AvoidBox>();
            foreach (SourceDef source in VillageDefaults.Sources())
            {
                Vector3 foot = MapPoint(new Vector2(source.x, source.row));
                rooms.Add(LandscapePlan.SignRoom(foot.x, foot.y, Config.forestSignRoom.x, Config.forestSignRoom.y, Config.forestSignRoom.z));
            }
            // The clearing at the work tree: no tree in front of the beaver that works there.
            if (WorkTree >= 0)
            {
                Vector3 work = MapPoint(new Vector2(Forest[WorkTree].X, Forest[WorkTree].Row));
                rooms.Add(LandscapePlan.SignRoom(work.x, work.y, Config.forestWorkRoom.x, Config.forestWorkRoom.y, Config.forestWorkRoom.z));
            }
            return rooms;
        }

        // More trees: random places in the area of the forest, the same every time (the seed), clear of the roads and of the signs.
        void Scatter()
        {
            var others = new List<MapXY>();
            foreach (ForestSpot old in Forest)
            {
                Vector3 p = MapPoint(new Vector2(old.X, old.Row));
                others.Add(new MapXY(p.x, p.y));
            }
            List<AvoidSegment> roads = LandscapePlan.Roads(PathData ?? new MapPaths(), Config.forestPathClearance);
            List<ScatterTree> added = ForestScatter.Generate(ScatterSettings(), Area(Config.forestArea), others, roads, SignRooms());
            float ppu = Config.mapPixelsPerUnit;
            for (int k = 0; k < added.Count; k++)
            {
                int index = OldTrees + k;
                ForestSpot spot = ForestMath.Variation(index, added[k].X * ppu + mapWidth * 0.5f, mapHeight * 0.5f - added[k].Y * ppu);
                spot.Scale = added[k].Scale;
                Forest.Add(spot);
            }
        }

        /// <summary>The copies of the flint mountains (world units) and the work point of the flint (in front of the flint copy).</summary>
        public readonly List<MountainPlace> Mountains = new List<MountainPlace>();
        public MapXY FlintWork { get; private set; }
        public bool HasFlintWork { get; private set; }

        void PlaceMountains()
        {
            Mountains.Clear();
            HasFlintWork = false;
            if (Config.mountains == null) return;
            foreach (MountainSpot spot in Config.mountains) if (spot != null) Mountains.Add(spot.Place);
            foreach (MountainPlace m in Mountains)
            {
                if (!m.Flint) continue;
                FlintWork = MountainMath.WorkPoint(m, Config.mountainWidth, Config.flintWork.x, Config.flintWork.y, Config.flintWorkGap);
                HasFlintWork = true;
                break;
            }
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
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        // ---- development: what the scenarios ask about the forest and the mountains ----

        /// <summary>How many trees stand inside the area of the forest (their feet).</summary>
        public int DevTreesInArea()
        {
            List<MapXY> area = Area(Config.forestArea);
            int count = 0;
            foreach (ForestSpot tree in Forest)
            {
                Vector3 p = MapPoint(new Vector2(tree.X, tree.Row));
                if (MapGeometry.InConvex(area, p.x, p.y)) count++;
            }
            return count;
        }

        /// <summary>The trees of the scatter: each stands in the area, keeps its distance, is clear of the roads and of the room in front of the signs, and its whole crown is inside the world (null = all right).</summary>
        public string DevForestProblems()
        {
            if (Config == null) return "no config";
            List<MapXY> area = Area(Config.forestArea);
            ScatterRules rules = ScatterSettings();
            List<AvoidSegment> roads = LandscapePlan.Roads(PathData ?? new MapPaths(), Config.forestPathClearance);
            List<AvoidBox> rooms = SignRooms();
            var feet = new List<MapXY>();
            foreach (ForestSpot tree in Forest)
            {
                Vector3 p = MapPoint(new Vector2(tree.X, tree.Row));
                feet.Add(new MapXY(p.x, p.y));
            }
            var problems = new List<string>();
            if (WorkTree < 0 || WorkTree >= OldTrees) problems.Add("the work tree is not one of the old trees");
            for (int k = OldTrees; k < Forest.Count; k++)
            {
                var others = new List<MapXY>(feet);
                others.RemoveAt(k);
                string why = ForestScatter.Reject(rules, area, others, roads, rooms, feet[k].X, feet[k].Y, Forest[k].Scale, Forest[k].Flip);
                if (why != null) problems.Add("tree " + (k + 1) + " at (" + feet[k].X.ToString("0.00") + ", " + feet[k].Y.ToString("0.00") + "): " + why);
            }
            return problems.Count == 0 ? null : string.Join("; ", problems);
        }

        /// <summary>The copies of the mountains: MountainMath.Problems, and one obstacle of the NavMap for each (null = all right).</summary>
        public string DevMountainProblems()
        {
            if (Config == null) return "no config";
            Rect bounds = WorldBounds;
            MountainMath.Silhouette silhouette = MountainSilhouette();
            List<string> problems = MountainMath.Problems(Mountains, Area(Config.mountainArea), bounds.xMin, bounds.yMin, bounds.yMax, Config.mountainWidth, silhouette, Config.mountainSpill, Config.mountainLeftSpill, Config.mountainBottomSpill);
            problems.AddRange(MountainMath.FlintProblems(Mountains, Config.mountainWidth, silhouette, Config.flintWork.x, Config.flintWork.y, Config.flintWorkGap));
            if (silhouette != null)
                for (int i = 0; i < Mountains.Count; i++)
                    for (int j = i + 1; j < Mountains.Count; j++)
                        if (MountainMath.PictureOverlap(Mountains[i], Mountains[j], Config.mountainWidth, silhouette) > Config.mountainMaxOverlap + 1e-4f) problems.Add("mountains " + (i + 1) + " and " + (j + 1) + " cover each other more than " + Config.mountainMaxOverlap);
            int obstacles = DevMountainObstacles(), merged = MountainMath.MergeGrounds(Mountains, Config.mountainWidth, bounds.xMin, bounds.yMin).Count;
            if (obstacles != merged) problems.Add(obstacles + " obstacles for " + merged + " rectangles of the grounds");
            if (MountainPictures() != Mountains.Count) problems.Add(MountainPictures() + " pictures for " + Mountains.Count + " mountains");
            return problems.Count == 0 ? null : string.Join("; ", problems);
        }

        /// <summary>How many obstacles of the NavMap are mountains (the union of the grounds, not one for each copy).</summary>
        public int DevMountainObstacles()
        {
            int obstacles = 0;
            if (Nav != null) foreach (NavObstacle o in Nav.Obstacles) if (o.Name == "a mountain") obstacles++;
            return obstacles;
        }

        static MountainMath.Silhouette cachedSilhouette;

        /// <summary>The solid pixels of the mountain picture (coarse), so that the overlap is measured on what is drawn, not on the rectangles (null if the picture cannot be read).</summary>
        static MountainMath.Silhouette MountainSilhouette()
        {
            if (cachedSilhouette != null) return cachedSilhouette;
            Texture2D texture = SmoothSprites.Load("flint_mountains");
            byte[] alpha = SmoothSprites.Alpha(texture);
            if (alpha == null) return null;
            cachedSilhouette = MountainMath.Silhouette.FromAlpha(alpha, texture.width, texture.height, 20);
            return cachedSilhouette;
        }

        /// <summary>The largest part of the smaller picture that another picture covers, in percent (the solid pixels count).</summary>
        public string DevMountainOverlap()
        {
            MountainMath.Silhouette s = MountainSilhouette();
            float most = 0f;
            for (int i = 0; i < Mountains.Count; i++)
                for (int j = i + 1; j < Mountains.Count; j++)
                    most = Mathf.Max(most, MountainMath.PictureOverlap(Mountains[i], Mountains[j], Config.mountainWidth, s));
            return Mathf.RoundToInt(most * 100f).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The cells of the dev grid that the mountain area touches and the solid pixels cover by less than mountainMinCover of their area inside the area, "none" when every cell is full.</summary>
        public string DevMountainEmptyCells()
        {
            Rect bounds = WorldBounds;
            List<string> empty = MountainMath.ThinCells(Mountains, Area(Config.mountainArea), Config.mountainWidth, Config.devGridCell, bounds.xMin, bounds.yMax, MountainSilhouette(), Config.mountainMinCover);
            return empty.Count == 0 ? "none" : string.Join(" ", empty);
        }

        static int MountainPictures()
        {
            int count = 0;
            foreach (SpriteRenderer picture in SmoothVillage.MountainPictures) if (picture != null && picture.sprite != null) count++;
            return count;
        }

        /// <summary>The mountains do not cover a piece of the paths of the map, the door of the Great Lodge or the work point of the tree (null = all right).</summary>
        public string DevMountainsOnPaths()
        {
            var problems = new List<string>();
            MapPaths data = PathData ?? new MapPaths();
            var at = new Dictionary<string, PathNode>();
            foreach (PathNode n in data.nodes) at[n.id] = n;
            for (int i = 0; i < Mountains.Count; i++)
            {
                float[] r = MountainMath.Picture(Mountains[i], Config.mountainWidth);
                foreach (PathEdge e in data.edges)
                    if (at.TryGetValue(e.a ?? "", out PathNode a) && at.TryGetValue(e.b ?? "", out PathNode b) && MapGeometry.SegmentHitsRect(a.x, a.y, b.x, b.y, r[0], r[1], r[2], r[3]))
                        problems.Add("mountain " + (i + 1) + " covers the piece " + e.a + "-" + e.b);
                foreach (PathNode n in data.nodes)
                    if (n.x >= r[0] && n.x <= r[2] && n.y >= r[1] && n.y <= r[3]) problems.Add("mountain " + (i + 1) + " covers the node " + n.id);
                if (VillageVisuals.HasLodgeDoor)
                {
                    Vector3 door = VillageVisuals.LodgeDoor;
                    if (door.x >= r[0] && door.x <= r[2] && door.y >= r[1] && door.y <= r[3]) problems.Add("mountain " + (i + 1) + " covers the door of the Great Lodge");
                }
                if (WorkTree >= 0)
                {
                    Vector3 tree = MapPoint(new Vector2(Forest[WorkTree].X, Forest[WorkTree].Row));
                    if (tree.x >= r[0] && tree.x <= r[2] && tree.y >= r[1] && tree.y <= r[3]) problems.Add("mountain " + (i + 1) + " covers the work tree");
                }
            }
            return problems.Count == 0 ? null : string.Join("; ", problems);
        }

        /// <summary>No piece of the paths of the map goes through the ground of a tree or of a mountain (with the margin of the ways) (null = all right).</summary>
        public string DevPathsBlockedByLandscape()
        {
            if (Nav == null) return "no NavMap";
            MapPaths data = PathData ?? new MapPaths();
            var at = new Dictionary<string, PathNode>();
            foreach (PathNode n in data.nodes) at[n.id] = n;
            var problems = new List<string>();
            foreach (PathEdge e in data.edges)
            {
                if (!at.TryGetValue(e.a ?? "", out PathNode a) || !at.TryGetValue(e.b ?? "", out PathNode b)) continue;
                NavPoint pa = ToMap(new Vector3(a.x, a.y, 0f)), pb = ToMap(new Vector3(b.x, b.y, 0f));
                int steps = Mathf.CeilToInt(pa.DistanceTo(pb) / 2f);
                foreach (NavObstacle o in Nav.Obstacles)
                {
                    if (o.Name != "a tree trunk" && o.Name != "a mountain") continue;
                    for (int s = 0; s <= steps; s++)
                    {
                        float f = steps == 0 ? 0f : (float)s / steps;
                        if (!o.Contains(pa.X + (pb.X - pa.X) * f, pa.Y + (pb.Y - pa.Y) * f, Config.obstacleMargin)) continue;
                        problems.Add("the piece " + e.a + "-" + e.b + " goes through " + o.Name + " at map (" + o.X.ToString("0") + ", " + o.Y.ToString("0") + ")");
                        break;
                    }
                }
            }
            return problems.Count == 0 ? null : string.Join("; ", problems);
        }

        /// <summary>The work point of the flint: where it is, and what is wrong with it (it stands in front of the ground of the flint copy, on dry land, in no obstacle, under the picture) (null = all right).</summary>
        public string DevFlintWorkProblems()
        {
            if (!HasFlintWork) return "no flint copy";
            MountainPlace flint = Mountains.Find(m => m.Flint);
            float[] ground = MountainMath.Ground(flint, Config.mountainWidth), picture = MountainMath.Picture(flint, Config.mountainWidth);
            var problems = new List<string>();
            if (FlintWork.Y >= ground[1]) problems.Add("the work point is not in front of the ground");
            if (FlintWork.X < picture[0] || FlintWork.X > picture[2]) problems.Add("the work point is outside the width of the picture");
            if (FlintWork.Y < WorldBounds.yMin) problems.Add("the work point is outside the world");
            NavPoint p = ToMap(new Vector3(FlintWork.X, FlintWork.Y, 0f));
            string trouble = Nav != null ? Nav.Trouble(p.X, p.Y) : null;
            if (trouble != null) problems.Add("the work point is " + trouble);
            return problems.Count == 0 ? null : string.Join("; ", problems);
        }

        /// <summary>The cells of the dev grid that the ground of the flint copy touches, like "A9 B9".</summary>
        public string DevFlintCells()
        {
            MountainPlace flint = Mountains.Find(m => m.Flint);
            if (!HasFlintWork) return "none";
            Rect bounds = WorldBounds;
            float[] g = MountainMath.Ground(flint, Config.mountainWidth);
            float cell = Config.devGridCell;
            var names = new List<string>();
            for (float y = g[1] + 0.001f; y <= g[3]; y += 0.05f)
                for (float x = g[0] + 0.001f; x <= g[2]; x += 0.05f)
                {
                    string name = MountainMath.CellOf(x, y, cell, bounds.xMin, bounds.yMax);
                    if (!names.Contains(name)) names.Add(name);
                }
            names.Sort(StringComparer.Ordinal);
            return string.Join(" ", names);
        }
#endif
    }
}
