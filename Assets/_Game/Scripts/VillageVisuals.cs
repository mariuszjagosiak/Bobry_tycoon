using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// The plots on the map: a sign on each, the finished building, the beaver that walks over to build it, the
    /// Great Lodge, and
    /// the fog over the far bank until the first bridge stands. All created by code; nothing is in the scene.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class VillageVisuals : MonoBehaviour
    {
        /// <summary>What a tap on a plot gives (TapCandidate.Target).</summary>
        public class PlotSpot
        {
            public PlotDef def;
            public Transform root;
            public Transform sign;
            public SpriteRenderer board;
            public SpriteRenderer padlock; // on the sign of a place that is not open yet (instead of a third line of words)
            public TMP_Text label;
            public SpriteRenderer building;
            public TMP_Text buildingName; // over the house, as the name of the Great Lodge
            public GameObject builder;
            public BridgeDust dust; // the dust of the bridges: the same model for every building
            public NavObstacle post;
        }

        /// <summary>What a tap on the Great Lodge gives (TapCandidate.Target).</summary>
        public class LodgeSpot
        {
            public SpriteRenderer picture;
        }

        static LodgeSpot lodge;
        static VillageVisuals instance;

        /// <summary>What a tap on the sign of a source gives (TapCandidate.Target).</summary>
        public class SourceSpot
        {
            public SourceDef def;
            public Transform root;
            public SpriteRenderer board;
            public SpriteRenderer padlock; // on the sign of a place that cannot be fetched from yet
            public TMP_Text label;
        }

        static readonly List<SourceSpot> sources = new List<SourceSpot>();
        static TripManager trips; // says which resources can be fetched now

        /// <summary>Trips can fetch the resource of this source now (after bridge 1 for clay and flint).</summary>
        public static bool Fetches(SourceDef def) => trips != null && trips.CanFetch(def.goods);

        const float BasicSignHeight = 1.3f;
        const float FieldWidth = Readability.SignFieldWidth * 1220f / 1230f, FieldHeight = Readability.SignFieldHeight * 475f / 1100f, FieldMiddle = SignLock.FieldMiddle;
        const int FogOrder = 28500;
        const float FogSoft = 1.2f;   // the soft left edge of the fog, world units
        const float FogSeconds = 1.5f;
        const float RefreshSeconds = 0.25f;
        const float LodgeFadeSeconds = 0.5f;

        static readonly Color FogColor = new Color(0.86f, 0.92f, 0.95f, 1f);
        static readonly List<PlotSpot> spots = new List<PlotSpot>();

        public static IEnumerable<PlotSpot> Plots => spots;
        public static IEnumerable<SourceSpot> Sources => sources;
        public static LodgeSpot Lodge => lodge;
        public static PlotSpot FindPlot(string id) => spots.Find(s => s.def.id == id);
        public static SourceSpot FindSource(string id) => sources.Find(s => s.def.id == id);

        VillageManager village;
        SmoothWorld art;
        float signHeight, signWidth;
        float nextRefresh;

        Transform fog;
        SpriteRenderer fogEdge, fogBody;
        TMP_Text fogLabel;
        float fogAlpha = 1f;
        bool firstLook = true;

        public void Init(VillageManager manager, Transform world)
        {
            instance = this;
            village = manager;
            art = SmoothWorld.Instance;
            spots.Clear();
            sources.Clear();
            lodge = null;
            trips = FindAnyObjectByType<TripManager>();
            if (art == null) return;
            signHeight = BasicSignHeight * art.Config.signScale;
            signWidth = signHeight * 1230f / 1100f;
            foreach (PlotDef def in village.State.Plots) Build(def, world);
            foreach (SourceDef def in VillageDefaults.Sources()) Build(def, world);
            BuildLodge(world);
            BuildFog(world);
            Refresh();
        }

        void OnDestroy()
        {
            spots.Clear();
            sources.Clear();
            lodge = null;
            lodgeSprites = null;
            lodgeGate.Reset();
            if (instance == this) instance = null;
        }

        // ---- the Great Lodge: four pictures (stages), by how many of its chambers are built ----
        Sprite[] lodgeSprites;
        Sprite[] lodgeOpenSprites; // the same four pictures with the door open (the same frame); null where a picture is missing
        float[][] lodgeUp, lodgeRight; // the outline of each stage on its right side (the checks)
        int lodgeStage;
        bool lodgeChanging;
        Transform lodgeRoot;
        TMP_Text lodgeName;
        NavObstacle lodgeNav;
        SpriteRenderer lodgeFade;
        BridgeDust lodgeDust;

        // The four pictures of the Great Lodge, cut to what is drawn, with ONE pixel size (the biggest is as high as the old house picture times greatLodgeStageScale), so the bigger
        // stages look bigger. The pivot: the middle of the picture (the same for all four) on the ground, so the foot stays at one point.
        Sprite[] LoadLodgeStages()
        {
            var sprites = new Sprite[GreatLodgeStage.Count];
            lodgeOpenSprites = new Sprite[GreatLodgeStage.Count];
            var boxes = new PixelBox[GreatLodgeStage.Count];
            var textures = new Texture2D[GreatLodgeStage.Count];
            var alphas = new byte[GreatLodgeStage.Count][];
            for (int s = 0; s < sprites.Length; s++)
            {
                textures[s] = SmoothSprites.Load("great_lodge_stage_" + (s + 1));
                byte[] alpha = alphas[s] = SmoothSprites.Alpha(textures[s]);
                if (alpha == null || !SpriteCuts.TryBox(alpha, textures[s].width, textures[s].height, 0, textures[s].width, 40, out boxes[s])) return null;
            }
            float height = (float)(art.Config.houseHeightInBeavers * SpriteSheetMath.BeaverHeight) * art.Config.greatLodgeScale * art.Config.greatLodgeStageScale;
            float pixelsPerUnit = boxes[sprites.Length - 1].Height / height;
            lodgeUp = new float[sprites.Length][];
            lodgeRight = new float[sprites.Length][];
            for (int s = 0; s < sprites.Length; s++)
            {
                GreatLodgeFit.Profile(alphas[s], textures[s].width, boxes[s], 40, pixelsPerUnit, 4, out lodgeUp[s], out lodgeRight[s]);
                float pivotX = (textures[s].width * 0.5f - boxes[s].X) / boxes[s].Width;
                var cut = new Rect(boxes[s].X, boxes[s].Y, boxes[s].Width, boxes[s].Height);
                sprites[s] = SmoothSprites.Cut(textures[s], cut, new Vector2(pivotX, 0f), pixelsPerUnit);
                // The open door: the same cut of the same size, so the building does not move or change its size when the picture is swapped.
                Texture2D open = SmoothSprites.Load("great_lodge_stage_" + (s + 1) + "_open");
                if (open != null && open.width == textures[s].width && open.height == textures[s].height)
                    lodgeOpenSprites[s] = SmoothSprites.Cut(open, cut, new Vector2(pivotX, 0f), pixelsPerUnit);
            }
            return sprites;
        }

        // A building of its own, not a plot: the picture of its stage, with its name.
        void BuildLodge(Transform world)
        {
            lodgeSprites = LoadLodgeStages();
            lodgeStage = GreatLodgeStage.For(village.LodgeBuiltCount());
            Sprite sprite = lodgeSprites != null ? lodgeSprites[lodgeStage - 1] : HousePicture((float)(art.Config.houseHeightInBeavers * SpriteSheetMath.BeaverHeight) * art.Config.greatLodgeScale);
            if (sprite == null) return;
            var root = new GameObject("GreatLodge").transform;
            lodgeRoot = root;
            root.SetParent(world, false);
            Vector2 spot = art.Config.greatLodgeFoot;
            root.position = art.WorldPoint(spot.x, spot.y);
            lodge = new LodgeSpot { picture = ShapeFactory.Create("Picture", root, sprite, Color.white, Vector2.zero, Vector2.one, 4) };
            lodgeFade = ShapeFactory.Create("PictureNext", root, sprite, new Color(1f, 1f, 1f, 0f), Vector2.zero, Vector2.one, 5);
            lodgeFade.enabled = false;
            DepthSorted.Add(root.gameObject);

            lodgeName = WorldText.Create(world, "GreatLodgeName", Vector2.zero, new Vector2(300f, 40f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 16, Texts.Get("lodge.title"), false);
            lodgeName.transform.position = root.position + new Vector3(0f, sprite.bounds.size.y + 0.05f, 0f);

            if (art.Nav != null)
            {
                float wide = sprite.bounds.size.x * art.Config.mapPixelsPerUnit;
                lodgeNav = new NavObstacle
                {
                    Name = "the Great Lodge", X = spot.x, Y = spot.y - art.Config.houseFootprintDepth * 0.5f,
                    HalfWidth = wide * 0.4f, HalfHeight = art.Config.houseFootprintDepth * 0.5f
                };
                art.Nav.Obstacles.Add(lodgeNav);
            }
            if (art.DustSprites != null)
            {
                var go = new GameObject("Dust_GreatLodge");
                go.transform.SetParent(world, false);
                lodgeDust = go.AddComponent<BridgeDust>();
                lodgeDust.Init(art.Config.dust, art.DustSprites, LodgeRect(sprite));
            }
        }

        Rect LodgeRect(Sprite sprite)
        {
            Vector3 at = lodgeRoot.position;
            Bounds b = sprite.bounds;
            return new Rect(at.x + b.min.x, at.y + b.min.y, b.size.x, b.size.y);
        }

        // ---- the door of the Great Lodge: open (the picture NAME_open) while a beaver of the map uses it; everything the beavers of the map do starts and ends here ----
        static readonly DoorGate lodgeGate = new DoorGate();
        static MapPaths fallbackMapPaths;

        /// <summary>The paths of the map (GameBalance), or the defaults.</summary>
        public static MapPaths MapData => trips != null && trips.Balance != null && trips.Balance.mapPaths != null ? trips.Balance.mapPaths : fallbackMapPaths ?? (fallbackMapPaths = new MapPaths());

        public static DoorGate LodgeGate => lodgeGate;
        public static float LodgeFootY => instance.lodgeRoot.position.y;
        public static bool HasLodgeDoor => instance != null && lodge != null && instance.lodgeSprites != null && instance.lodgeRoot != null;

        /// <summary>The threshold of the door of the Great Lodge in its stage now (world).</summary>
        public static Vector3 LodgeDoor
        {
            get
            {
                Sprite s = instance.lodgeSprites[instance.lodgeStage - 1];
                PathSpot spot = null;
                foreach (PathSpot d in MapData.lodgeDoors) if (d != null && d.id == "stage" + instance.lodgeStage) spot = d;
                if (spot == null) return instance.lodgeRoot.position;
                float pivotX = s.pivot.x / Mathf.Max(1f, s.rect.width);
                return instance.lodgeRoot.position + new Vector3((spot.x - pivotX) * s.bounds.size.x, spot.y * s.bounds.size.y, 0f);
            }
        }

        /// <summary>Where the way starts: in front of the door, down the screen, outside the building.</summary>
        public static Vector3 LodgeDoorFront
        {
            get
            {
                Vector3 door = LodgeDoor;
                return new Vector3(door.x, instance.lodgeRoot.position.y - MapData.lodgeFront, 0f);
            }
        }

        void UpdateLodgeDoor()
        {
            if (lodge == null || lodgeSprites == null || lodgeChanging) return;
            lodgeGate.Tick(Time.unscaledTimeAsDouble);
            Sprite open = lodgeOpenSprites != null ? lodgeOpenSprites[lodgeStage - 1] : null;
            Sprite wanted = lodgeGate.Open && open != null ? open : lodgeSprites[lodgeStage - 1];
            if (lodge.picture.sprite != wanted) lodge.picture.sprite = wanted;
        }

        // The stage changes (a chamber was finished): a short cloud of dust and the new picture fades in. Not while the Great Lodge screen covers the map: it happens when the player is back.
        void UpdateLodgeStage()
        {
            if (lodge == null || lodgeSprites == null || lodgeChanging || VillageUI.IsOpen) return;
            int want = GreatLodgeStage.For(village.LodgeBuiltCount());
            if (want != lodgeStage) StartCoroutine(ChangeLodge(want));
        }

        IEnumerator ChangeLodge(int want)
        {
            lodgeChanging = true;
            Sprite next = lodgeSprites[want - 1];
            lodgeFade.sprite = next;
            lodgeFade.color = new Color(1f, 1f, 1f, 0f);
            lodgeFade.enabled = true;
            if (lodgeDust != null) { lodgeDust.Area(LodgeRect(next)); lodgeDust.Finish(); } // the same dust as every building: the area of the new picture, a thick cloud at the end
            for (float t = 0f; t < LodgeFadeSeconds; t += Time.unscaledDeltaTime)
            {
                lodgeFade.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, t / LodgeFadeSeconds));
                yield return null;
            }
            lodge.picture.sprite = next;
            lodgeFade.enabled = false;
            lodgeStage = want;
            lodgeName.transform.position = lodgeRoot.position + new Vector3(0f, next.bounds.size.y + 0.05f, 0f);
            if (lodgeNav != null) lodgeNav.HalfWidth = next.bounds.size.x * art.Config.mapPixelsPerUnit * 0.4f;
            lodgeChanging = false;
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>The square of the dev grid the foot of the Great Lodge is in, like "I6" (the same numbering as F8 and base_layout).</summary>
        public static string DevLodgeCell
        {
            get
            {
                if (instance == null || lodge == null || instance.art == null) return "none";
                float cell = Mathf.Max(0.5f, instance.art.Config.devGridCell);
                Rect w = instance.art.WorldBounds;
                Vector3 foot = instance.lodgeRoot.position;
                return DevGridMath.Cell(DevGridMath.First(foot.x, cell) - DevGridMath.First(w.xMin, cell), DevGridMath.Last(w.yMax, cell) - DevGridMath.Last(foot.y, cell));
            }
        }

        // The least distance the picture of this stage keeps from the water of the bank (world units); negative = it is in the water.
        static float DevShoreClearance(int stage)
        {
            Vector3 foot = instance.lodgeRoot.position;
            SmoothWorld art = instance.art;
            return GreatLodgeFit.ShoreClearance(foot.x, foot.y, instance.lodgeUp[stage], instance.lodgeRight[stage], y => art.BankX(false, y));
        }

        /// <summary>The water of the left bank is farther than the water margin from the Great Lodge, in every stage.</summary>
        public static bool DevLodgeClearOfWater
        {
            get
            {
                if (instance == null || lodge == null || instance.lodgeSprites == null) return false;
                for (int s = 0; s < instance.lodgeSprites.Length; s++) if (DevShoreClearance(s) < instance.art.Config.greatLodgeWaterMargin) return false;
                return true;
            }
        }

        /// <summary>How many things the Great Lodge touches over all four stages (the picture and the name, kept a margin apart): the signs, the plots, the sources, the Beaver Home, the edge of the world.</summary>
        public static int DevLodgeOverlaps()
        {
            if (instance == null || lodge == null || instance.lodgeSprites == null) return -1;
            float margin = GreatLodgeFit.ObjectGap;
            var others = new List<ScreenBox>();
            foreach (KeyValuePair<string, Bounds> p in DevBoxes(out _)) if (p.Key != "great lodge") others.Add(Box(p.Value));
            if (BeaverHouse.Instance != null)
            {
                SpriteRenderer house = BeaverHouse.Instance.GetComponentInChildren<SpriteRenderer>();
                if (house != null) others.Add(Box(house.bounds));
            }
            foreach (BridgeVisuals bridge in BridgeVisuals.DevAll) if (bridge.DevSignBox(out ScreenBox sign)) others.Add(sign);
            Rect world = instance.art.WorldBounds;
            var inside = new ScreenBox(world.xMin, world.yMin, world.width, world.height);
            Vector3 foot = instance.lodgeRoot.position;
            int count = 0;
            for (int s = 0; s < instance.lodgeSprites.Length; s++)
            {
                Bounds b = instance.lodgeSprites[s].bounds;
                ScreenBox picture = new ScreenBox(foot.x + b.min.x, foot.y + b.min.y, b.size.x, b.size.y);
                ScreenBox name = GreatLodgeFit.Label(foot.x, foot.y, b.size.y + 0.05f);
                if (!picture.Inside(inside) || !name.Inside(inside)) count++;
                foreach (ScreenBox other in others) if (GreatLodgeFit.Near(picture, other, margin) || GreatLodgeFit.Near(name, other, margin)) count++;
            }
            return count;
        }

        static ScreenBox Box(Bounds b) => new ScreenBox(b.min.x, b.min.y, b.size.x, b.size.y);

        public static int DevLodgeStage => instance != null ? instance.lodgeStage : 0;
        /// <summary>The picture of the stage is one of the four imported pictures, not the old house or a plain block.</summary>
        public static bool DevLodgeSpriteLoaded => instance != null && instance.lodgeSprites != null && lodge != null && !instance.lodgeChanging
            && (lodge.picture.sprite == instance.lodgeSprites[instance.lodgeStage - 1] || lodge.picture.sprite == instance.lodgeOpenSprites[instance.lodgeStage - 1]) && lodge.picture.sprite.texture.name.StartsWith("great_lodge_stage_" + instance.lodgeStage);
        public static bool DevLodgeInFrame
        {
            get
            {
                if (instance == null || lodge == null || instance.art == null) return false;
                Rect w = instance.art.WorldBounds;
                Bounds b = lodge.picture.bounds;
                return b.min.x >= w.xMin && b.max.x <= w.xMax && b.min.y >= w.yMin && b.max.y <= w.yMax;
            }
        }
#endif

        static Sprite HousePicture(float height)
        {
            Texture2D texture = SmoothSprites.Load("house_closed");
            byte[] alpha = SmoothSprites.Alpha(texture);
            if (alpha == null || !SpriteCuts.TryBox(alpha, texture.width, texture.height, 0, texture.width, 40, out PixelBox box)) return null;
            return SmoothSprites.Cut(texture, new Rect(box.X, box.Y, box.Width, box.Height), new Vector2(0.5f, 0f), box.Height / height);
        }

        void Build(PlotDef def, Transform world)
        {
            var spot = new PlotSpot { def = def };
            spot.root = Signpost("Plot", def.id, def.x, def.row, world, def.comingSoon ? SignLock.ComingSoonGrow : 1f, out spot.sign, out spot.board, out spot.label, out spot.post);
            spot.padlock = Padlock(spot.sign);
            spots.Add(spot);
        }

        void Build(SourceDef def, Transform world)
        {
            var spot = new SourceSpot { def = def };
            spot.root = Signpost("Source", def.id, def.x, def.row, world, 1f, out Transform sign, out spot.board, out spot.label, out _);
            spot.padlock = Padlock(sign);
            sources.Add(spot);
        }

        // (The padlock of a locked sign was here: it hung on the top edge of the board. The map has none now.)
        SpriteRenderer Padlock(Transform sign) => null; // no padlock on the map: a closed sign has its name and what opens it, and a greyer board

        // A board on a post with its writing, and the ground the post takes from the ways.
        Transform Signpost(string kind, string id, float x, float row, Transform world, float grow, out Transform sign,
                           out SpriteRenderer picture, out TMP_Text label, out NavObstacle post)
        {
            Transform root = new GameObject(kind + "_" + id).transform;
            root.SetParent(world, false);
            root.position = art.WorldPoint(x, row);

            sign = new GameObject(kind + "Sign").transform;
            sign.SetParent(root, false);
            // A bigger sign (the places that are not open yet) grows round the middle of its board: the board stays where it was.
            sign.localScale = new Vector3(grow, grow, 1f);
            sign.localPosition = new Vector3(0f, -(grow - 1f) * signHeight * FieldMiddle, 0f);
            picture = null;
            Sprite board = UiSkin.Sign;
            if (board != null)
            {
                float scale = signHeight / board.bounds.size.y;
                picture = ShapeFactory.Create("SignPicture", sign, board, Color.white, Vector2.zero, new Vector2(scale, scale), 4);
            }
            DepthSorted.Add(root.gameObject);

            Vector3 at = root.position + new Vector3(0f, signHeight * FieldMiddle, 0f);
            var box = new Vector2(signWidth * FieldWidth, signHeight * FieldHeight) * (48f * grow);
            label = WorldText.Create(world, kind + "Label_" + id, new Vector2(at.x, at.y), box,
                new Vector2(0.5f, 0.5f), TextAnchor.MiddleCenter, 10, "", false);
            WorldText.MarkSign(label, sign);
            label.color = UiKit.Ink;
            UiSkin.Outline(label, true);
            label.alignment = TextAlignmentOptions.Midline;
            TMP_FontAsset font = label.font; // the lines stand as close as on the bridge signs
            if (font != null && font.faceInfo.pointSize > 0)
                label.lineSpacing = (Readability.SignLine - font.faceInfo.lineHeight / font.faceInfo.pointSize) * 100f;

            post = null;
            if (art.Nav != null)
            {
                post = new NavObstacle
                {
                    Name = "a plot sign", X = x, Y = row - art.Config.signPostDepth * 0.5f,
                    HalfWidth = art.Config.signPostWidth * 0.5f, HalfHeight = art.Config.signPostDepth * 0.5f
                };
                art.Nav.Obstacles.Add(post);
            }
            return root;
        }

        // The signs of the sources stay for good: the name and what is dug there; greyed until the place is open.
        void RefreshSources()
        {
            foreach (SourceSpot spot in sources)
            {
                string key = "source." + spot.def.id;
                // A name of two lines takes the whole sign (bigger letters); what is dug is then said by the name of the place.
                string name = SignText.Wrap(Texts.Get(key));
                spot.label.text = SignText.WithAbout(name, Texts.Get(key + ".about"));
                if (spot.board != null) spot.board.color = Fetches(spot.def) ? Color.white : new Color(Readability.SignLockedTint, Readability.SignLockedTint, Readability.SignLockedTint, 1f);
                if (spot.padlock != null) spot.padlock.enabled = !Fetches(spot.def);
                Fit(spot.label);
            }
        }

        // ---- fog over the far bank ----

        void BuildFog(Transform world)
        {
            // The fog starts right of where the bridges land, so a bridge under construction is seen whole.
            float left = 0f;
            int count = art.Config.bridgeRows != null ? art.Config.bridgeRows.Length : 0;
            for (int i = 0; i < count; i++) left = Mathf.Max(left, art.Bridge(i, BridgeDeck.LayoutAspect).Right);
            left += 0.2f;

            fog = new GameObject("FarBankFog").transform;
            fog.SetParent(world, false);

            var ramp = new Texture2D(32, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 32; x++) ramp.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, x / 31f)));
            ramp.Apply();
            Sprite edge = Sprite.Create(ramp, new Rect(0, 0, 32, 1), new Vector2(0f, 0.5f), 32f);
            var white = new Texture2D(4, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            white.SetPixels32(pixels);
            white.Apply();
            Sprite body = Sprite.Create(white, new Rect(0, 0, 4, 4), new Vector2(0f, 0.5f), 4f);

            float ppu = art.Config.mapPixelsPerUnit;
            float height = art.MapRows / ppu + 4f;
            float wide = art.WorldBounds.xMax - left + 4f;
            float middle = art.WorldPoint(0f, art.MapRows * 0.5f).y;
            fogEdge = ShapeFactory.Create("Edge", fog, edge, FogColor, Vector2.zero, new Vector2(FogSoft, height * 32f), FogOrder);
            fogEdge.transform.position = new Vector3(left, middle, 0f);
            fogBody = ShapeFactory.Create("Body", fog, body, FogColor, Vector2.zero, new Vector2(wide, height), FogOrder);
            fogBody.transform.position = new Vector3(left + FogSoft, middle, 0f);

            fogLabel = WorldText.Create(fog, "FogLabel", Vector2.zero, new Vector2(400f, 80f),
                new Vector2(0.5f, 0.5f), TextAnchor.MiddleCenter, 16, Texts.Get("village.fog"), false);
            fogLabel.transform.position = new Vector3(left + FogSoft + 4f, art.WorldPoint(0f, 520f).y, 0f);
            fogLabel.canvas.sortingOrder = DepthOrder.Texts + 5; // over the labels of the dev grid too
            // Dark letters with a thin light edge: a dark edge ran the letters into one blob on the grid.
            fogLabel.color = new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, 1f);
            UiSkin.UseLightOutline(fogLabel, true);
            fogLabel.outlineWidth = Readability.FogOutlineWidth;
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Development only: where the text over the far bank stands (null while the fog is gone).</summary>
        public static Rect? FogTextArea
        {
            get
            {
                if (instance == null || instance.fogLabel == null || !instance.fogLabel.gameObject.activeInHierarchy || instance.fogAlpha < 0.05f) return null;
                Vector2 size = instance.fogLabel.GetPreferredValues(instance.fogLabel.text) / 48f + new Vector2(0.4f, 0.4f);
                Vector3 at = instance.fogLabel.transform.position;
                return new Rect(at.x - size.x * 0.5f, at.y - size.y * 0.5f, size.x, size.y);
            }
        }
#endif

        /// <summary>
        /// The places the list of trips must not cover (world boxes): the doors and the names of the houses and of the Great Lodge,
        /// and the signs. A name stands over its house, so the box reaches 0.7 above it.
        /// </summary>
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Development only: what stands on the map, as world boxes (name, box, source). Signs, or the building where a plot is built, the sources, the Great Lodge.</summary>
        public static List<KeyValuePair<string, Bounds>> DevBoxes(out List<Bounds> sourceBoxes)
        {
            var list = new List<KeyValuePair<string, Bounds>>();
            sourceBoxes = new List<Bounds>();
            foreach (PlotSpot p in spots)
            {
                if (p.root == null || !p.root.gameObject.activeInHierarchy) continue;
                SpriteRenderer shown = p.building != null ? p.building : p.board;
                if (shown != null) list.Add(new KeyValuePair<string, Bounds>("plot " + p.def.id, shown.bounds));
            }
            foreach (SourceSpot s in sources)
            {
                if (s.board == null) continue;
                list.Add(new KeyValuePair<string, Bounds>("source " + s.def.id, s.board.bounds));
                sourceBoxes.Add(s.board.bounds);
            }
            if (lodge != null && lodge.picture != null) list.Add(new KeyValuePair<string, Bounds>("great lodge", lodge.picture.bounds));
            return list;
        }
#endif

        public static void AddObstacles(List<Bounds> boxes)
        {
            const float Name = 0.7f;
            if (lodge != null && lodge.picture != null) boxes.Add(Taller(lodge.picture.bounds, Name));
            if (BeaverHouse.Instance != null)
            {
                SpriteRenderer house = BeaverHouse.Instance.GetComponentInChildren<SpriteRenderer>();
                if (house != null) boxes.Add(Taller(house.bounds, Name));
            }
            foreach (PlotSpot spot in spots)
            {
                if (!spot.root.gameObject.activeInHierarchy) continue;
                if (spot.building != null) boxes.Add(Taller(spot.building.bounds, Name));
                else if (spot.board != null && spot.sign.gameObject.activeInHierarchy) boxes.Add(spot.board.bounds);
            }
            foreach (SourceSpot spot in sources)
                if (spot.board != null && spot.root.gameObject.activeInHierarchy) boxes.Add(spot.board.bounds);
        }

        static Bounds Taller(Bounds b, float up)
        {
            b.Encapsulate(new Vector3(b.center.x, b.max.y + up, b.center.z));
            return b;
        }

        void UpdateFog()
        {
            if (fog == null) return;
            bool open = village.State.FarBankOpen(village.BridgeLevel);
            if (firstLook && open) fogAlpha = 0f; // loaded with a bridge: no fading
            firstLook = false;
            fogAlpha = Mathf.MoveTowards(fogAlpha, open ? 0f : 1f, Time.deltaTime / FogSeconds);
            if (fog.gameObject.activeSelf != fogAlpha > 0f) fog.gameObject.SetActive(fogAlpha > 0f);
            if (fogAlpha <= 0f) return;
            var color = FogColor;
            color.a = fogAlpha;
            fogEdge.color = color;
            fogBody.color = color;
            fogLabel.color = new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, fogAlpha);
        }

        // ---- the plots ----

        void Update()
        {
            if (village == null || art == null) return;
            UpdateFog();
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            Refresh();
        }

        void Refresh()
        {
            RefreshSources();
            UpdateLodgeStage();
            UpdateLodgeDoor();
            bool farOpen = village.State.FarBankOpen(village.BridgeLevel);
            foreach (PlotSpot spot in spots)
            {
                PlotDef def = spot.def;
                PlotData plot = village.State.Plot(def.id);
                bool seen = def.bridgeLevel == 0 || farOpen;
                if (spot.root.gameObject.activeSelf != seen) spot.root.gameObject.SetActive(seen);
                spot.label.gameObject.SetActive(seen);
                if (!seen) continue;

                bool built = plot.level > 0;
                if (built && spot.building == null) ShowBuilding(spot);
                if (spot.sign.gameObject.activeSelf == built) spot.sign.gameObject.SetActive(!built);
                spot.label.enabled = !built;
                if (spot.board != null) spot.board.color = plot.unlocked ? Color.white : new Color(Readability.SignLockedTint, Readability.SignLockedTint, Readability.SignLockedTint, 1f);

                // A place that is not open: only the name (two lines, big letters), grey, with a padlock. No third line of words.
                string name = SignText.Wrap(Texts.Get("building." + def.id));
                spot.label.text = plot.Building ? name + "\n" + TimeFormatter.Format(village.Remaining(plot)) : name;
                if (spot.padlock != null) spot.padlock.enabled = !plot.Building && (def.comingSoon || !plot.unlocked);
                Fit(spot.label);

                // Dust while a beaver builds it (as over a bridge), a thick cloud when it stands.
                if (plot.Building)
                {
                    if (spot.dust == null) MakeDust(spot);
                    if (spot.dust != null) spot.dust.Build(Mathf.Clamp01(1f - (float)(village.Remaining(plot) / Mathf.Max(1f, plot.buildTotalSeconds))));
                }
                else if (spot.dust != null && spot.dust.Building) spot.dust.Finish();

                if (plot.Building && spot.builder == null) SendBuilder(spot);
                else if (!plot.Building && spot.builder != null) Destroy(spot.builder);
            }
        }

        // The area of the dust: the picture of the house that will stand there.
        void MakeDust(PlotSpot spot)
        {
            bool burrow = spot.def.id == "burrow";
            float height = (float)(art.Config.houseHeightInBeavers * SpriteSheetMath.BeaverHeight) * (burrow ? 0.65f : 0.9f);
            Sprite sprite = HousePicture(height);
            if (sprite == null || art.DustSprites == null) return;
            Bounds b = sprite.bounds;
            Vector3 at = spot.root.position;
            var go = new GameObject("Dust_" + spot.def.id);
            go.transform.SetParent(spot.root.parent, false);
            spot.dust = go.AddComponent<BridgeDust>();
            spot.dust.Init(art.Config.dust, art.DustSprites, new Rect(at.x + b.min.x, at.y + b.min.y, b.size.x, b.size.y));
        }

        /// <summary>The checks: all the building dust on the map (the dust of the plots).</summary>
        public static IEnumerable<BridgeDust> DevPlotDusts()
        {
            foreach (PlotSpot s in spots) if (s.dust != null) yield return s.dust;
        }

        // The letters as big as on the bridge signs, smaller only if a line is wider than the board; no wrapping.
        static void Fit(TMP_Text label)
        {
            Vector2 box = label.rectTransform.sizeDelta;
            float perSize = label.GetPreferredValues(label.text).x / Mathf.Max(0.01f, label.fontSize);
            float min = Readability.MinWorldSize(UiSkin.MinTextPixels, Readability.SignTextZoom);
            float size = Readability.SignFontSize(box.x, box.y, perSize, min, label.text.Split('\n').Length);
            if (Mathf.Abs(label.fontSize - size) > 0.01f) label.fontSize = size;
        }

        // For now every building is drawn with the picture of the house; the others are smaller and tinted.
        void ShowBuilding(PlotSpot spot)
        {
            bool burrow = spot.def.id == "burrow";
            float height = (float)(art.Config.houseHeightInBeavers * SpriteSheetMath.BeaverHeight) * (burrow ? 0.65f : 0.9f);
            Sprite sprite = HousePicture(height);
            if (sprite == null) return;
            Color tint = burrow ? new Color(0.72f, 0.62f, 0.5f, 1f) : Color.white;
            spot.building = ShapeFactory.Create("Building", spot.root, sprite, tint, Vector2.zero, Vector2.one, 4);
            // The name stands over the house in the style of the Great Lodge (the same call), so the house stays seen.
            spot.buildingName = WorldText.Create(spot.root, "BuildingName_" + spot.def.id, new Vector2(0f, sprite.bounds.size.y + 0.05f), new Vector2(300f, 40f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 16, Texts.Get("building." + spot.def.id), false);
        }

        // One beaver walks from the house (over the bridge to the far bank) and works beside the sign.
        void SendBuilder(PlotSpot spot)
        {
            var go = new GameObject("PlotBuilder_" + spot.def.id);
            go.transform.SetParent(spot.root.parent, false);
            BeaverSpriteAnimator smooth = BeaverSpriteAnimator.Create(go.transform, 7);
            Sprite old = TripVisuals.Instance != null ? TripVisuals.Instance.BeaverSprite : null;
            if (smooth == null && old != null) ShapeFactory.Create("Sprite", go.transform, old, Color.white, Vector2.zero, Vector2.one, 7);
            DepthSorted.Add(go);
            spot.builder = go;

            // The work point: centred under the sign, outside it (WorkPoints.Under), where the beaver builds the plot.
            Vector3 goal = PlotWorkPoint(spot);
            var plot = village.State.Plot(spot.def.id);
            bool justStarted = plot.buildTotalSeconds - village.Remaining(plot) < 5.0;
            go.transform.position = justStarted ? (HasLodgeDoor ? LodgeDoor : art.HousePosition + new Vector3(0f, -0.1f, 0f)) : goal;
            StartCoroutine(Work(go, smooth, goal, justStarted));
        }

        /// <summary>The work point of a plot: centred under its sign (world).</summary>
        Vector3 PlotWorkPoint(PlotSpot spot)
        {
            Vector3 foot = spot.root.position;
            var box = new ScreenBox(foot.x - signWidth * 0.5f, foot.y, signWidth, signHeight);
            LodgePoint p = WorkPoints.Under(box, MapData.workPointGap);
            return new Vector3(p.X, p.Y, 0f);
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>
        /// Every goal a beaver of the map can have (world), with its name: the work point of EVERY plot (open or not yet, both banks), the signs of the sources, both ends of every bridge and the tree.
        /// The walks from the door of the Great Lodge go to these, and back.
        /// </summary>
        public static List<KeyValuePair<string, Vector3>> DevMapGoals()
        {
            var list = new List<KeyValuePair<string, Vector3>>();
            if (instance == null) return list;
            foreach (PlotSpot s in spots) list.Add(new KeyValuePair<string, Vector3>("plot " + s.def.id, instance.PlotWorkPoint(s)));
            foreach (SourceSpot s in sources)
            {
                Vector3 foot = s.root.position;
                LodgePoint p = WorkPoints.Under(new ScreenBox(foot.x - instance.signWidth * 0.5f, foot.y, instance.signWidth, instance.signHeight), MapData.workPointGap);
                list.Add(new KeyValuePair<string, Vector3>("source " + s.def.id, new Vector3(p.X, p.Y, 0f)));
            }
            int n = 0;
            foreach (BridgeVisuals b in BridgeVisuals.DevAll)
            {
                n++;
                list.Add(new KeyValuePair<string, Vector3>("bridge " + n + " village bank", b.WorkPoint));
                list.Add(new KeyValuePair<string, Vector3>("bridge " + n + " far bank", b.DevFarWorkPoint));
            }
            if (TripVisuals.Instance != null) list.Add(new KeyValuePair<string, Vector3>("the tree", TripVisuals.Instance.DevTreeSpot));
            return list;
        }

        public static List<Vector3> DevMapTargets()
        {
            var list = new List<Vector3>();
            foreach (var g in DevMapGoals()) list.Add(g.Value);
            return list;
        }

        /// <summary>
        /// What is wrong with the walks of the map beavers, in words (null = nothing): for every goal, out of the door of the Great Lodge and back, the way must exist on the graph of mapPaths (not the reserve NavMap),
        /// start and end on the threshold of the door, keep out of every obstacle, turn nowhere by more than PathQuality.MaxTurnDegrees and be at most PathQuality.MaxDetour times the shortest way of the NavMap.
        /// The text names the goals that fail and why: the report of the scenario shows it.
        /// </summary>
        public static string DevMapProblems()
        {
            if (instance == null || !HasLodgeDoor || SmoothWorld.Instance == null || SmoothWorld.Instance.Nav == null) return "no map or no Great Lodge door";
            SmoothWorld world = SmoothWorld.Instance;
            Vector3 door = LodgeDoor, front = LodgeDoorFront;
            var problems = new List<string>();
            foreach (var goal in DevMapGoals())
            {
                foreach (bool outward in new[] { true, false })
                {
                    string where = (outward ? "to " : "from ") + goal.Key + " (" + goal.Value.x.ToString("0.0") + ", " + goal.Value.y.ToString("0.0") + ")";
                    Vector3 a = outward ? door : goal.Value, b = outward ? goal.Value : door;
                    if (!BeaverWalk.DevWayOnGraph(a, b, outward)) { problems.Add("no graph way " + where); continue; }
                    List<Vector3> way = BeaverWalk.DevWay(a, b, outward);
                    var points = new List<LodgePoint>();
                    foreach (Vector3 v in way) points.Add(new LodgePoint(v.x, v.y));
                    if (Vector3.Distance(way[outward ? 0 : way.Count - 1], door) > 0.001f) problems.Add("not at the door " + where);
                    if (BeaverWalk.DevCrossesObstacle(a, b, outward)) problems.Add("crosses an obstacle " + where);
                    // The first and the last piece are the short walk between the threshold and the point in front of the door (through the building, by design): not looked at for the turn.
                    var inner = new List<LodgePoint>(points);
                    if (inner.Count > 2) { if (outward) inner.RemoveAt(0); else inner.RemoveAt(inner.Count - 1); }
                    float turn = PathQuality.MaxTurn(inner);
                    if (turn > PathQuality.MaxTurnDegrees) problems.Add("zigzag (" + turn.ToString("0") + " degrees) " + where);
                    if (outward && way.Count >= 3 && Vector3.Distance(way[way.Count - 2], way[way.Count - 1]) > PathQuality.MaxOffGraph) problems.Add("leaves the graph by " + (Vector3.Distance(way[way.Count - 2], way[way.Count - 1]) * 100f).ToString("0") + " px at the goal " + where);
                    NavPoint na = world.ToMap(outward ? front : a), nb = world.ToMap(outward ? b : front);
                    float best = NavMap.Length(world.Nav.Path(na, nb)) / world.Config.mapPixelsPerUnit;
                    float walked = PathQuality.Length(inner);
                    if (best > 0.5f && walked > best * PathQuality.MaxDetour + 0.05f) problems.Add("too long (" + (walked / best).ToString("0.00") + " times the shortest) " + where);
                }
            }
            return problems.Count == 0 ? "none" : string.Join("; ", problems);
        }

        /// <summary>
        /// How far each way out of the door leaves the graph at its goal end (map pixels): from the last node to the goal. The largest, and a list of every goal with its number (for the report of the scenario).
        /// </summary>
        public static float DevMapOffGraphWorst(out string report)
        {
            report = "";
            float worst = 0f;
            if (instance == null || !HasLodgeDoor) return 0f;
            Vector3 door = LodgeDoor;
            var parts = new List<string>();
            foreach (var goal in DevMapGoals())
            {
                List<Vector3> way = BeaverWalk.DevWay(door, goal.Value, true);
                float tail = way.Count >= 3 ? Vector3.Distance(way[way.Count - 2], way[way.Count - 1]) : 0f;
                float px = tail * SmoothWorld.Instance.Config.mapPixelsPerUnit;
                worst = Mathf.Max(worst, px);
                parts.Add(goal.Key + " " + px.ToString("0") + " px");
            }
            report = string.Join("; ", parts);
            return worst;
        }

        /// <summary>No walk of a map beaver (Great Lodge door to the goals, and back) goes into an obstacle.</summary>
        public static bool DevMapWaysClear
        {
            get
            {
                if (instance == null || !HasLodgeDoor) return false;
                Vector3 door = LodgeDoor;
                foreach (Vector3 w in DevMapTargets())
                    if (BeaverWalk.DevCrossesObstacle(door, w, true) || BeaverWalk.DevCrossesObstacle(w, door, false)) return false;
                return true;
            }
        }

        /// <summary>Every walk to a goal is found on the graph of mapPaths (nothing uses the reserve NavMap).</summary>
        public static bool DevMapWaysOnGraph
        {
            get
            {
                if (instance == null || !HasLodgeDoor) return false;
                Vector3 door = LodgeDoor;
                foreach (Vector3 w in DevMapTargets())
                    if (!BeaverWalk.DevWayOnGraph(door, w, true) || !BeaverWalk.DevWayOnGraph(w, door, false)) return false;
                return true;
            }
        }

        /// <summary>Every way out starts on the threshold of the door of the Great Lodge, and every way back ends on it.</summary>
        public static bool DevMapWaysAtDoor
        {
            get
            {
                if (instance == null || !HasLodgeDoor) return false;
                Vector3 door = LodgeDoor;
                foreach (Vector3 w in DevMapTargets())
                {
                    List<Vector3> out1 = BeaverWalk.DevWay(door, w, true), home = BeaverWalk.DevWay(w, door, false);
                    if (Vector3.Distance(out1[0], door) > 0.001f || Vector3.Distance(out1[out1.Count - 1], w) > 0.001f) return false;
                    if (Vector3.Distance(home[home.Count - 1], door) > 0.001f || Vector3.Distance(home[0], w) > 0.001f) return false;
                }
                return true;
            }
        }

        /// <summary>The work point of every bridge is on the bank at its left end, on land, centred on the bridge.</summary>
        public static bool DevBridgeWorkPointsOnBank
        {
            get
            {
                int count = 0;
                foreach (BridgeVisuals b in BridgeVisuals.DevAll) { count++; if (!b.DevWorkPointOnBank) return false; }
                return count > 0;
            }
        }

        /// <summary>For the dev lines of the grid: the work points and the door (world).</summary>
        public static Vector3 DevLodgeDoorPoint => LodgeDoor;

        /// <summary>The beaver is on the short way between the threshold of the Great Lodge door and the point in front of it (it may stand inside the building box there).</summary>
        public static bool DevOnLodgeDoorWay(Vector3 feet)
        {
            if (!HasLodgeDoor) return false;
            Vector3 door = LodgeDoor, front = LodgeDoorFront;
            return Mathf.Abs(feet.x - door.x) <= 0.15f && feet.y <= door.y + 0.05f && feet.y >= front.y - 0.05f;
        }

        /// <summary>The door of the Great Lodge on the map: open or closed.</summary>
        public static string DevMapDoorState => lodgeGate.Open ? "open" : "closed";

        /// <summary>The work point of a plot is centred under its sign and outside it (for the scenarios).</summary>
        public static bool DevPlotWorkPointsCentred
        {
            get
            {
                if (instance == null) return false;
                foreach (PlotSpot s in spots)
                {
                    Vector3 foot = s.root.position, w = instance.PlotWorkPoint(s);
                    var box = new ScreenBox(foot.x - instance.signWidth * 0.5f, foot.y, instance.signWidth, instance.signHeight);
                    if (!WorkPoints.Centred(box, new LodgePoint(w.x, w.y), 0.05f) || !WorkPoints.Outside(box, new LodgePoint(w.x, w.y), 0.01f)) return false;
                }
                return true;
            }
        }
#endif

        static IEnumerator Work(GameObject beaver, BeaverSpriteAnimator smooth, Vector3 goal, bool walk)
        {
            if (walk)
            {
                yield return BeaverWalk.Run(beaver.transform, smooth, BeaverState.Walk, beaver.transform.position, goal, true);
            }
            if (beaver != null && smooth != null) smooth.Play(BeaverState.Chop, Vector2.right);
        }

        public static void AddTapCandidates(Vector2 point, float reach, List<TapCandidate> candidates)
        {
            foreach (SourceSpot spot in sources)
            {
                Vector3 at = spot.root.position;
                bool on = Mathf.Abs(point.x - at.x) <= 0.9f + reach * 0.5f && point.y >= at.y - reach && point.y <= at.y + 1.6f + reach;
                candidates.Add(new TapCandidate(DepthOrder.Of(at.y, 4), on, spot));
            }
            if (lodge != null)
            {
                Bounds b = lodge.picture.bounds;
                bool on = Mathf.Abs(point.x - b.center.x) <= b.extents.x + reach * 0.5f && point.y >= b.min.y - reach && point.y <= b.max.y + reach;
                candidates.Add(new TapCandidate(DepthOrder.Of(b.min.y, 4), on, lodge));
            }
            foreach (PlotSpot spot in spots)
            {
                if (!spot.root.gameObject.activeSelf) continue;
                Vector3 foot = spot.root.position;
                float width = 0.9f, height = 1.6f; // half width and height of a sign
                if (spot.building != null)
                {
                    width = spot.building.bounds.extents.x;
                    height = spot.building.bounds.size.y;
                }
                bool hit = Mathf.Abs(point.x - foot.x) <= width + reach * 0.5f
                           && point.y >= foot.y - reach && point.y <= foot.y + height + reach;
                candidates.Add(new TapCandidate(DepthOrder.Of(foot.y, 4), hit, spot));
            }
        }
    }
}
