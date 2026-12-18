using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// The look of one bridge across the river: the picture of its level, its sign (only before it is built), the
    /// label with the time while it is built or upgraded, the animals that walk over it, the builders, and the
    /// dust (the old level stays under it until the new one is done). There is one BridgeVisuals for each bridge.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class BridgeVisuals : MonoBehaviour
    {
        const int BridgeOrder = 3;
        const float BasicSignHeight = 1.3f; // the whole sign picture with its post, before signScale
        // The text field, as parts of the picture: 85% of the board's width, 70% of its height, its middle height.
        const float FieldWidth = Readability.SignFieldWidth * 1220f / 1230f, FieldHeight = Readability.SignFieldHeight * 475f / 1100f, FieldMiddle = SignLock.FieldMiddle;

        float signHeight, signWidth;
        Transform sign; // on the left bank, sorted by the foot of its own post
        MapRect signRect; // at its full size (map pixels)
        const float BuilderFeetLift = 0.3f; // of the bridge height: where the ramp meets the land
        const int FrontOrder = 8; // the front rail, over the walking animals (4) and beavers (7)
        const float OnDeckReach = 0.15f; // a way this far over or under the strip of the bridge is still on it // height / width, when there is no picture

        static readonly List<BridgeVisuals> all = new List<BridgeVisuals>();

        BridgeManager bridge;
        GameBalanceData balance;
        Transform root;
        BridgeSpot spot;
        float height;
        float rise; // how much higher the right end is than the left one
        SpriteRenderer picture;
        SpriteRenderer front; // the front rail or wall, drawn once more over the walkers
        float ground; // where the ramps meet the land (world y)
        Pieces pieces; // the pictures of the level shown (level 1 while the first one is built)
        BridgeDust dust;
        readonly DustGate dustGate = new DustGate(); // dust only from the first hit of the builder's axe
        TMP_Text signLabel;
        SpriteRenderer costIcon;
        TMP_Text statusLabel; // "Building" / "Upgrading" and the time, over the bridge
        Vector3 labelScale; // of the label at zoom 1
        NavMap nav;
        NavObstacle signPost; // only while the sign is there
        bool signShown = true;
        BridgeAnimals animals; // an object of its own: on land the animals are sorted by their own feet
        int shownLevel = -1;

        // The builder beaver at the bridge (the same picture as the beaver at the tree).
        BeaverAnimator builder;
        TMP_Text builderCount;
        bool builderShown;
        bool builderWorking; // with the axe; an upgrade first waits for the animals to leave
        bool builderHasAxe;
        int builderWalkersComing;

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        // What the development checks look at.
        public static IReadOnlyList<BridgeVisuals> DevAll => all;

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>The place of the sign of this bridge in the world, also when the sign is not shown (the checks of the layout).</summary>
        public bool DevSignBox(out ScreenBox box)
        {
            box = default;
            if (sign == null) return false;
            SmoothWorld art = SmoothWorld.Instance;
            Vector3 low = art.WorldPoint(signRect.Left, signRect.Bottom), high = art.WorldPoint(signRect.Right, signRect.Top);
            box = new ScreenBox(low.x, low.y, high.x - low.x, high.y - low.y);
            return true;
        }
#endif
        public BridgeSpot DevSpot => spot;
        public float DevHeight => height;
        public SpriteRenderer DevPicture => picture;
        public BridgeManager DevBridge => bridge;

        /// <summary>The animals walking over this bridge now.</summary>
        public List<Transform> DevAnimals()
        {
            var found = new List<Transform>();
            if (animals == null) return found;
            animals.DevOnBridge(found);
            return found;
        }
#endif

        public void Init(BridgeManager bridgeManager, Transform world, GameBalanceData balanceData)
        {
            bridge = bridgeManager;
            balance = balanceData;
            all.Add(this);

            SmoothWorld art = SmoothWorld.Instance;
            spot = art.Bridge(bridge.Index, BridgeDeck.LayoutAspect);
            height = spot.Width * BridgeDeck.LayoutAspect; // the strip on the map, the same for every level
            ground = spot.CenterY - height * BridgeRows.Ground;
            rise = spot.Width * Mathf.Tan(spot.Tilt * Mathf.Deg2Rad);

            root = new GameObject("Bridge" + (bridge.Index + 1)).transform;
            root.SetParent(world, false);
            root.position = new Vector3(spot.CenterX, spot.CenterY, 0f);

            picture = ShapeFactory.Create("Picture", root, art.BridgeSprite(1), Color.white, Vector2.zero, Vector2.one, BridgeOrder);
            picture.enabled = false;
            front = ShapeFactory.Create("Front", picture.transform, art.BridgeSprite(1), Color.white, Vector2.zero, Vector2.one, FrontOrder);
            front.enabled = false;
            LoadShape();
            picture.transform.localRotation = Quaternion.Euler(0f, 0f, spot.Tilt);

            var dustObject = new GameObject("Dust");
            dustObject.transform.SetParent(root, false);
            dust = dustObject.AddComponent<BridgeDust>();
            dust.Init(art.Config.dust, art.DustSprites,
                      new Rect(spot.Left, spot.CenterY - height * 0.5f, spot.Width, height));

            BuildSign(world);
            AddToNav(art);
            BuildBuilder(world);

            // Not screen sized: it gets smaller with the map (ShowStatus).
            statusLabel = WorldText.Create(world, "BridgeStatus" + (bridge.Index + 1),
                new Vector2(spot.CenterX, spot.CenterY + height * 0.5f + WorldLabel.Above), new Vector2(160f, 32f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "", false);
            labelScale = statusLabel.transform.localScale;
            statusLabel.enabled = false;
            var animalsObject = new GameObject("Animals" + (bridge.Index + 1));
            animalsObject.transform.SetParent(world, false);
            animalsObject.transform.position = root.position;
            animals = animalsObject.AddComponent<BridgeAnimals>();
            animals.Init(art, bridge, spot, DeckAbove);
            bridge.DeckAnimals = animals.OnDeck;
            bridge.DeckMustClear += animals.ClearDeck;

            // One object in the drawing order: the deck, then the dust on it.
            DepthSorted.Add(root.gameObject);

            bridge.TollPaid += OnTollPaid;
            bridge.BuildStarted += OnBuildStarted;
            bridge.Built += OnBuilt;
        }

        void OnDestroy()
        {
            if (bridge != null)
            {
                bridge.TollPaid -= OnTollPaid;
                bridge.BuildStarted -= OnBuildStarted;
                bridge.Built -= OnBuilt;
                bridge.DeckAnimals = null;
                if (animals != null) bridge.DeckMustClear -= animals.ClearDeck;
            }
            all.Remove(this);
        }

        // The wooden sign beside the landing on the left bank, with the name and the cost of the bridge. Only until
        // the construction starts.
        void BuildSign(Transform world)
        {
            sign = new GameObject("Sign" + (bridge.Index + 1)).transform;
            sign.SetParent(world, false);
            signHeight = BasicSignHeight * SmoothWorld.Instance.Config.signScale;
            signWidth = signHeight * 1230f / 1100f;

            SmoothWorld art = SmoothWorld.Instance;
            List<MapRect> signs = art.Signs(height / spot.Width, signWidth, signHeight);
            signRect = signs[Mathf.Min(bridge.Index, signs.Count - 1)];
            sign.position = Foot(signRect);

            Sprite board = UiSkin.Sign;
            if (board != null)
            {
                float scale = signHeight / board.bounds.size.y;
                ShapeFactory.Create("SignPicture", sign, board, Color.white, Vector2.zero, new Vector2(scale, scale), 4);
            }
            DepthSorted.Add(sign.gameObject);

            Vector3 at = sign.position + new Vector3(0f, signHeight * FieldMiddle, 0f);
            var box = new Vector2(signWidth * FieldWidth, signHeight * FieldHeight) * 48f; // 48 text units = 1 world unit
            signLabel = WorldText.Create(world, "SignLabel" + (bridge.Index + 1), new Vector2(at.x, at.y), box,
                new Vector2(0.5f, 0.5f), TextAnchor.MiddleCenter, 10, "", false);
            WorldText.MarkSign(signLabel, sign); // it belongs to the sign, so it zooms
            // Dark brown letters with a light outline: on this wood their contrast is 7.6 : 1 (light ones: 1.6 : 1).
            signLabel.color = UiKit.Ink;
            UiSkin.Outline(signLabel, true);
            signLabel.alignment = TextAlignmentOptions.Midline;
            TMP_FontAsset font = signLabel.font;
            if (font != null && font.faceInfo.pointSize > 0)
                signLabel.lineSpacing = (Readability.SignLine - font.faceInfo.lineHeight / font.faceInfo.pointSize) * 100f;
        }

        // The foot of the post: the bottom middle of the sign.
        static Vector3 Foot(MapRect rect) => SmoothWorld.Instance.WorldPoint((rect.Left + rect.Right) * 0.5f, rect.Bottom);

        // The deck may be walked over, the post of the sign may not.
        void AddToNav(SmoothWorld art)
        {
            if (art.Nav == null) return;
            MapRect deck = art.DeckRect(spot, height);
            art.Nav.AddDeck(deck.Left, deck.Top, deck.Right, deck.Bottom);

            nav = art.Nav;
            signPost = new NavObstacle
            {
                Name = "a sign post", X = (signRect.Left + signRect.Right) * 0.5f,
                Y = signRect.Bottom - art.Config.signPostDepth * 0.5f,
                HalfWidth = art.Config.signPostWidth * 0.5f, HalfHeight = art.Config.signPostDepth * 0.5f
            };
            nav.Obstacles.Add(signPost);
        }

        // The sign, its text and its post come and go together.
        void ShowSign(bool show)
        {
            if (show == signShown) return;
            signShown = show;
            sign.gameObject.SetActive(show);
            signLabel.gameObject.SetActive(show);
            if (nav == null || signPost == null) return;
            if (show) nav.Obstacles.Add(signPost);
            else nav.Obstacles.Remove(signPost);
        }

        /// <summary>
        /// The work point of this bridge (world): on the village bank at its left end, centred on the bridge, on dry land, the gap of GameBalance.mapPaths.bridgeWorkGap from the water.
        /// The same rule (WorkPoints.Bank) for every bridge and every level: a new bridge gets its point from its place.
        /// </summary>
        public Vector3 WorkPoint
        {
            get
            {
                SmoothWorld art = SmoothWorld.Instance;
                float feet = spot.CenterY - height * (0.5f - BuilderFeetLift) - rise * 0.5f;
                float edge = Mathf.Min(art.BankX(false, feet - 0.05f), art.BankX(false, feet + 0.1f));
                LodgePoint p = WorkPoints.Bank(edge, feet, VillageVisuals.MapData.bridgeWorkGap, false);
                return new Vector3(p.X, p.Y, 0f);
            }
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>The same point on the far bank (right end of the bridge): a goal of the route checks.</summary>
        public Vector3 DevFarWorkPoint
        {
            get
            {
                SmoothWorld art = SmoothWorld.Instance;
                float feet = spot.CenterY - height * (0.5f - BuilderFeetLift) - rise * 0.5f;
                float edge = Mathf.Max(art.BankX(true, feet - 0.05f), art.BankX(true, feet + 0.1f));
                LodgePoint p = WorkPoints.Bank(edge, feet, VillageVisuals.MapData.bridgeWorkGap, true);
                return new Vector3(p.X, p.Y, 0f);
            }
        }

        /// <summary>The work point is on the village bank (on land, left of the water edge), centred on the bridge (not farther from its middle than half its height).</summary>
        public bool DevWorkPointOnBank
        {
            get
            {
                SmoothWorld art = SmoothWorld.Instance;
                Vector3 w = WorkPoint;
                float edge = Mathf.Min(art.BankX(false, w.y - 0.05f), art.BankX(false, w.y + 0.1f));
                bool land = w.x < edge - 0.1f && art.Nav != null && art.Nav.Trouble(art.ToMap(w).X, art.ToMap(w).Y) == null;
                return land && Mathf.Abs(w.y - spot.CenterY) <= height * 0.5f;
            }
        }
#endif

        void BuildBuilder(Transform world)
        {
            Sprite sprite = TripVisuals.Instance != null ? TripVisuals.Instance.BeaverSprite : null;
            var go = new GameObject("BridgeBuilder");
            go.transform.SetParent(world, false);

            // At the left end of the bridge (the village side), on dry land: away from the real edge of the water.
            go.transform.position = WorkPoint;

            BeaverSpriteAnimator smoothBuilder = BeaverSpriteAnimator.Create(go.transform, 7);
            if (smoothBuilder == null && sprite != null)
                ShapeFactory.Create("BeaverSprite", go.transform, sprite, Color.white, Vector2.zero, Vector2.one, 7);
            else if (smoothBuilder == null)
                ShapeFactory.Create("Body", go.transform, ShapeFactory.Circle, new Color(0.58f, 0.37f, 0.18f),
                    new Vector2(0f, 0.25f), new Vector2(0.5f, 0.4f), 7);

            builderHasAxe = smoothBuilder != null;
            if (builderHasAxe) smoothBuilder.AxeHit += dustGate.Hit;
            builder = go.AddComponent<BeaverAnimator>();
            builder.Init(balance);
            if (smoothBuilder != null) builder.UseSmooth(smoothBuilder, Vector2.right); // faces the bridge
            builder.SetWorking(false);
            DepthSorted.Add(go);

            builderCount = WorldText.Create(world, "BridgeWorkerCountText", Vector2.zero, new Vector2(40f, 14f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
            builderCount.enabled = false;
        }

        // The visible shape of every bridge level, for taps.
        static byte[][] shapes = new byte[SmoothWorld.BridgeLooks][];

        void LoadShape()
        {
            for (int i = 0; i < SmoothWorld.BridgeLooks; i++)
            {
                Sprite sprite = SmoothWorld.Instance.BridgeSprite(i + 1);
                if (sprite != null && (shapes[i] == null || shapes[i].Length != sprite.texture.width * sprite.texture.height))
                    shapes[i] = SmoothSprites.Alpha(sprite.texture);
            }
        }

        /// <summary>
        /// Every bridge as something to tap: its sign before it is built, then its deck, and also the label while
        /// it is built or upgraded.
        /// </summary>
        public static void AddTapCandidates(Vector2 point, float reach, List<TapCandidate> candidates)
        {
            foreach (BridgeVisuals v in all)
            {
                BridgePhase phase = v.bridge.Phase;
                if (BridgeUi.DeckTappable(phase))
                    candidates.Add(new TapCandidate(DepthOrder.Of(v.spot.CenterY, 3), v.HitsDeck(point, reach), v.bridge));
                if (BridgeUi.SignShown(phase) && v.signShown)
                    candidates.Add(new TapCandidate(DepthOrder.Of(v.sign.position.y, 4), v.HitsSign(point), v.bridge));
                if (BridgeUi.LabelShown(phase) && v.statusLabel.enabled)
                    candidates.Add(new TapCandidate(DepthOrder.Texts, v.HitsLabel(point, reach), v.bridge));
            }
        }

        bool HitsSign(Vector2 point)
        {
            Vector3 foot = sign.position;
            return Mathf.Abs(point.x - foot.x) <= signWidth * 0.5f
                   && point.y >= foot.y && point.y <= foot.y + signHeight;
        }

        // The letters of the label; it stands on its bottom middle.
        bool HitsLabel(Vector2 point, float reach)
        {
            Vector2 size = statusLabel.GetPreferredValues(statusLabel.text);
            Vector3 scale = statusLabel.transform.lossyScale;
            Vector3 at = statusLabel.transform.position;
            float half = size.x * scale.x * 0.5f + reach;
            float bottom = at.y - statusLabel.rectTransform.pivot.y * size.y * scale.y; // over the bridge or in its middle
            return Mathf.Abs(point.x - at.x) <= half && point.y >= bottom - reach && point.y <= bottom + size.y * scale.y + reach;
        }

        // Only on the strip of the bridge. While level 0 is built there is no picture yet: the whole strip counts.
        bool HitsDeck(Vector2 point, float reach)
        {
            float bottom = PictureBottom, tall = PictureTall;
            if (!BridgeUi.InBand(point.x, point.y, spot.Left, spot.Right, bottom, tall, reach)) return false;
            if (bridge.Level < 1) return true;

            int level = Mathf.Clamp(bridge.Level, 1, SmoothWorld.BridgeLooks);
            Sprite sprite = SmoothWorld.Instance.BridgeSprite(level);
            byte[] alpha = shapes[level - 1];
            if (sprite == null || alpha == null) return true; // no picture: the plain strip

            var box = new PixelBox
            {
                X = (int)sprite.rect.x, Y = (int)sprite.rect.y, Width = (int)sprite.rect.width, Height = (int)sprite.rect.height
            };
            float x = (point.x - spot.Left) / spot.Width * box.Width;
            float y = (point.y - bottom) / tall * box.Height;
            return TapPick.OnPicture(alpha, sprite.texture.width, box, x, y, reach / tall * box.Height);
        }

        void Update()
        {
            if (bridge == null) return;
            BridgePhase phase = bridge.Phase;
            ShowSign(BridgeUi.SignShown(phase));
            BridgeLevel next = bridge.Next;
            if (signShown)
            {
                SetSign(BridgeSignText.Of(bridge.Name, bridge.Level, next == null ? -1.0 : next.woodCost));
            }

            ShowLevel(bridge.Level);
            if (phase == BridgePhase.Building && dustGate.On) dust.Build((float)bridge.Progress);
            else if (dust.Building) dust.Settle();

            string key = BridgeUi.LabelKey(phase, bridge.Level);
            statusLabel.enabled = key != null;
            if (key != null) ShowStatus(key);
            UpdateBuilder();
        }

        // The word and the time over the bridge; very far out only the time, on the bridge.
        void ShowStatus(string key)
        {
            Camera view = Camera.main;
            WorldConfig config = SmoothWorld.Instance.Config;
            float zoom = KeepScreenSize.Zoom;
            float atZoomOne = view != null ? view.pixelHeight / (2f * view.orthographicSize) / zoom : 100f;
            WorldLabelSize size = WorldLabel.At(zoom, config.startZoom, statusLabel.fontSize / 48f * atZoomOne, config.minWorldLabelPixels);

            statusLabel.transform.localScale = new Vector3(labelScale.x * size.Scale, labelScale.y * size.Scale, labelScale.z);
            statusLabel.rectTransform.pivot = new Vector2(0.5f, size.Word ? 0f : 0.5f);
            statusLabel.alignment = UiKit.Alignment(size.Word ? TextAnchor.LowerCenter : TextAnchor.MiddleCenter);
            float top = PictureBottom + PictureTall;
            float y = size.Word ? top + WorldLabel.Above : PictureBottom + PictureTall * 0.5f;
            statusLabel.transform.position = new Vector3(spot.CenterX, y, statusLabel.transform.position.z);

            string time = TimeFormatter.Format(bridge.RemainingBuildSeconds());
            statusLabel.text = size.Word ? Texts.Get(key) + "\n" + time : time;
        }

        // Letters as big as the field allows; never under the smallest size, even at the farthest zoom.
        // The cost is followed by a picture of wood: its room is counted into the width of the line.
        void SetSign(BridgeSignText.Writing writing)
        {
            if (signLabel.text != writing.Text)
            {
                signLabel.text = writing.Text;
                Vector2 box = signLabel.rectTransform.sizeDelta;
                float perSize = signLabel.GetPreferredValues(writing.Text).x / Mathf.Max(0.01f, signLabel.fontSize);
                if (writing.CostIcon) perSize += BridgeSignText.IconEm;
                float min = Readability.MinWorldSize(UiSkin.MinTextPixels, Readability.SignTextZoom);
                signLabel.fontSize = Readability.SignFontSize(box.x, box.y, perSize, min, 2);
                signLabel.ForceMeshUpdate();
            }
            PlaceCostIcon(writing.CostIcon);
        }

        // The wood stands right after the last letter of the second line, as high as the letters.
        void PlaceCostIcon(bool show)
        {
            if (costIcon == null)
            {
                Sprite wood = ResourceIcons.Get(ResourceType.Wood);
                if (wood == null || sign == null) return;
                costIcon = ShapeFactory.Create("CostIcon", sign, wood, Color.white, Vector2.zero, Vector2.one, 5);
            }
            TMP_TextInfo info = signLabel.textInfo;
            show &= info != null && info.lineCount >= 2;
            costIcon.enabled = show;
            if (!show) return;
            TMP_LineInfo line = info.lineInfo[1];
            float high = (line.ascender - line.descender) * 0.9f;
            Vector3 local = new Vector3(line.lineExtents.max.x + high * 0.2f + high * 0.5f, (line.ascender + line.descender) * 0.5f, 0f);
            Vector3 world = signLabel.transform.TransformPoint(local);
            float tall = high * signLabel.transform.lossyScale.y;
            costIcon.transform.position = new Vector3(world.x, world.y, sign.position.z);
            float size = costIcon.sprite.bounds.size.y;
            float scale = size > 0f ? tall / size / Mathf.Max(0.0001f, sign.lossyScale.y) : 1f;
            costIcon.transform.localScale = new Vector3(scale, scale, 1f);
        }

        // Every frame: the values of the level may be tuned in the Inspector while the game runs.
        void ShowLevel(int level)
        {
            BridgeLevel look = Look;
            pieces = look == null ? null : Cut(Mathf.Clamp(Mathf.Max(1, level), 1, SmoothWorld.BridgeLooks),
                                               look, DeckProfile.ForLevel(SmoothWorld.Instance.Config.ramps, Mathf.Max(1, level)));
            picture.enabled = level > 0 && pieces != null;
            front.enabled = picture.enabled && pieces.Front != null;
            if (pieces == null) return;
            shownLevel = level;
            picture.sprite = pieces.Base;
            front.sprite = pieces.Front;
            float scale = BridgeRows.PictureScale(spot.Width, pieces.Base.bounds.size.x);
            picture.transform.localScale = new Vector3(scale, scale, 1f);
            // The ramps meet the land on the ground line of the strip.
            float y = PictureBottom + PictureTall * 0.5f - spot.CenterY;
            picture.transform.localPosition = new Vector3(0f, y, 0f);
            dust.Area(new Rect(spot.Left, PictureBottom, spot.Width, PictureTall));
        }

        BridgeLevel Look => bridge.Current ?? bridge.Next;
        float Pixel => pieces != null ? spot.Width / pieces.Base.rect.width : 0f; // world units of one picture pixel
        float PictureTall => pieces != null ? pieces.Base.rect.height * Pixel : height;
        float PictureBottom => pieces != null && Look != null ? ground - Look.groundLine * Pixel : spot.CenterY - height * 0.5f;

        /// <summary>The walking surface at u (0 = left end) over the middle of the bridge (world units).</summary>
        public float DeckAbove(float u)
        {
            BridgeLevel look = Look;
            float deck = look == null ? 0f
                : BridgeDeck.Above(look.deckHeight, DeckProfile.ForLevel(SmoothWorld.Instance.Config.ramps, Mathf.Max(1, bridge.Level)), u);
            return ground - spot.CenterY + deck * Pixel;
        }

        /// <summary>
        /// A way over a built bridge goes up the ramp, along the deck and down again. y = where the feet are,
        /// sortY = what the walker is sorted by there.
        /// </summary>
        public static bool OnDeck(Vector3 at, out float y, out float sortY)
        {
            y = at.y;
            sortY = 0f;
            foreach (BridgeVisuals v in all)
            {
                if (v.bridge.Level < 1 || v.pieces == null) continue;
                if (at.x <= v.spot.Left || at.x >= v.spot.Right) continue;
                if (Mathf.Abs(at.y - v.spot.CenterY) > v.height * 0.5f + OnDeckReach) continue;
                float u = (at.x - v.spot.Left) / v.spot.Width;
                float rise = BridgeDeck.Rise(DeckProfile.ForLevel(SmoothWorld.Instance.Config.ramps, v.bridge.Level), u);
                float deck = v.spot.CenterY + v.DeckAbove(u) + (at.x - v.spot.CenterX) / v.spot.Width * v.rise
                             - SmoothWorld.Instance.Config.animals.feetDrop;
                y = Mathf.Lerp(at.y, deck, rise);
                sortY = v.spot.CenterY;
                return true;
            }
            return false;
        }

        // The picture of a level as it lies on the banks, and its front rail on its own.
        class Pieces
        {
            public Sprite Base, Front;
            public float GroundLine, FrontHeight, RampLength;
        }

        static readonly Pieces[] cuts = new Pieces[SmoothWorld.BridgeLooks];

        static Pieces Cut(int level, BridgeLevel look, BridgeRamp ramp)
        {
            Pieces done = cuts[level - 1];
            float length = ramp != null ? ramp.rampLength : 0f;
            if (done != null && done.Base != null && done.GroundLine == look.groundLine && done.FrontHeight == look.frontHeight
                && done.RampLength == length) return done;

            Sprite whole = SmoothWorld.Instance.BridgeSprite(level);
            if (whole == null) return null;
            if (done != null) { Drop(done.Base); Drop(done.Front); }

            int w = (int)whole.rect.width, h = (int)whole.rect.height, left = (int)whole.rect.x, low = (int)whole.rect.y;
            Color32[] all = whole.texture.GetPixels32();
            var body = new Color32[w * h];
            var rail = look.frontHeight > 0f ? new Color32[w * h] : null;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color32 c = all[(low + y) * whole.texture.width + left + x];
                    float u = (x + 0.5f) / w, above = y + 0.5f - look.groundLine;
                    byte alpha = (byte)(c.a * BridgeDeck.Cover(u, above, look.groundLine));
                    body[y * w + x] = new Color32(c.r, c.g, c.b, alpha);
                    if (rail != null)
                        rail[y * w + x] = new Color32(c.r, c.g, c.b, (byte)(alpha * BridgeDeck.Front(u, ramp, above, look.frontHeight)));
                }
            done = new Pieces
            {
                Base = Picture(body, w, h), Front = rail != null ? Picture(rail, w, h) : null,
                GroundLine = look.groundLine, FrontHeight = look.frontHeight, RampLength = length
            };
            cuts[level - 1] = done;
            return done;
        }

        static Sprite Picture(Color32[] pixels, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        static void Drop(Sprite sprite)
        {
            if (sprite == null) return;
            Destroy(sprite.texture);
            Destroy(sprite);
        }

        // The builder is visible while the construction runs (and the walking beaver has arrived).
        void UpdateBuilder()
        {
            bool shouldShow = bridge.Phase == BridgePhase.Building && bridge.BuilderCount > 0;
            if (!builderShown && shouldShow && builderWalkersComing == 0)
            {
                builderShown = true;
                builder.SetWorking(true);
                builder.SetChopping(false); // it stands there until the bridge is free
            }
            else if (builderShown && !shouldShow)
            {
                HideBuilder();
            }

            if (builderShown && builderWorking == bridge.WaitingForAnimals)
            {
                builderWorking = !builderWorking;
                builder.SetChopping(builderWorking);
                dustGate.Builders(builderWorking);
                if (builderWorking && !builderHasAxe) dustGate.Hit(); // the old picture has no hit to wait for
            }

            if (builderShown)
            {
                builderCount.enabled = KeepScreenSize.Zoom >= SmoothWorld.Instance.Config.smallLabelsMinZoom;
                builderCount.text = bridge.BuilderCount.ToString();
                Vector3 feet = builder.transform.position;
                builderCount.transform.position = new Vector3(feet.x, feet.y + builder.HeadHeight + 0.03f, 0f);
            }
        }

        void HideBuilder()
        {
            builderShown = false;
            builderWorking = false;
            dustGate.Builders(false);
            builder.SetWorking(false);
            builderCount.enabled = false;
        }

        void OnBuildStarted()
        {
            dustGate.Builders(false); // no dust until the new builder has arrived and hit
            if (bridge.Level >= 1) animals.StopBeforeBridge();
            if (TripVisuals.Instance == null) return;
            builderWalkersComing++;
            StartCoroutine(Walk(TripVisuals.Instance.DoorPosition, builder.transform.position, true));
        }

        void OnBuilt(bool live)
        {
            if (!live) // finished while the game was closed: nothing to show
            {
                dustGate.Builders(false);
                dust.Clear();
                return;
            }
            // The new level appears under a thick cloud, which then fades (none if no builder was there yet).
            if (dustGate.On) dust.Finish();
            dustGate.Builders(false);
            ShowLevel(bridge.Level);

            if (!builderShown || TripVisuals.Instance == null) return;
            HideBuilder();
            StartCoroutine(Walk(builder.transform.position, TripVisuals.Instance.DoorPosition, false));
        }

        // One beaver walks for the whole group. toSite = true: it joins the builder at the bridge.
        IEnumerator Walk(Vector3 from, Vector3 to, bool toSite)
        {
            var go = new GameObject("WalkingBuilder");
            go.transform.position = from;
            Sprite sprite = TripVisuals.Instance != null ? TripVisuals.Instance.BeaverSprite : null;
            BeaverSpriteAnimator smooth = BeaverSpriteAnimator.Create(go.transform, 8);
            if (smooth == null && sprite != null)
                ShapeFactory.Create("Sprite", go.transform, sprite, Color.white, Vector2.zero, Vector2.one, 8);
            else if (smooth == null)
                ShapeFactory.Create("Body", go.transform, ShapeFactory.Circle, new Color(0.58f, 0.37f, 0.18f),
                    new Vector2(0f, 0.25f), new Vector2(0.5f, 0.4f), 8);

            DepthSorted.Add(go);
            yield return BeaverWalk.Run(go.transform, smooth, BeaverState.Walk, from, to, toSite);

            Destroy(go);
            if (toSite) builderWalkersComing--;
        }

        // Only tolls paid while the game runs get here (tolls of the time away come as one summary).
        void OnTollPaid(string animal, double[] amounts)
        {
            animals.Show(animal, amounts);
        }
    }
}
