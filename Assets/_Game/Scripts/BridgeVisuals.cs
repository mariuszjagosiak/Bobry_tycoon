using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// The look of one bridge across the river: the picture of its level, its sign, the animals that walk over it,
    /// the builders, and the dust while it is built or upgraded (the old level stays under the dust until the new
    /// one is done). There is one BridgeVisuals for each bridge.
    /// </summary>
    public class BridgeVisuals : MonoBehaviour
    {
        const int BridgeOrder = 3;
        const float BuilderWalkSeconds = 1.5f;
        const float BasicSignHeight = 1.3f; // the whole sign picture with its post, before signScale
        // The text field, as parts of the picture: 85% of the board's width, 70% of its height, its middle height.
        const float FieldWidth = 0.85f * 1220f / 1230f, FieldHeight = 0.70f * 475f / 1100f, FieldMiddle = 0.651f;

        float signHeight, signWidth;
        Transform sign; // on the left bank, sorted by the foot of its own post
        MapRect signRect; // at its full size (map pixels)
        readonly List<MapRect> decks = new List<MapRect>(); // all bridges, for the grown sign
        Vector3 signLabelScale;
        float signGrown = 1f;
        const float BuilderFeetLift = 0.3f; // of the bridge height: where the ramp meets the land
        const float DefaultAspect = 0.167f; // height / width, when there is no picture

        static readonly List<BridgeVisuals> all = new List<BridgeVisuals>();

        BridgeManager bridge;
        GameBalanceData balance;
        Transform root;
        BridgeSpot spot;
        float height;
        float rise; // how much higher the right end is than the left one
        SpriteRenderer picture;
        BridgeDust dust;
        TMP_Text signLabel;
        TMP_Text timerLabel;
        TollAnimals animals;
        int shownLevel = -1;

        // The builder beaver at the bridge (the same picture as the beaver at the tree).
        BeaverAnimator builder;
        TMP_Text builderCount;
        bool builderShown;
        int builderWalkersComing;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // What the development checks look at.
        public static IReadOnlyList<BridgeVisuals> DevAll => all;
        public BridgeSpot DevSpot => spot;
        public float DevHeight => height;
        public SpriteRenderer DevPicture => picture;
        public BridgeManager DevBridge => bridge;

        /// <summary>The animals walking over this bridge now.</summary>
        public List<Transform> DevAnimals()
        {
            var found = new List<Transform>();
            if (animals == null) return found;
            foreach (Transform child in animals.transform)
            {
                var r = child.GetComponent<SpriteRenderer>();
                if (child.name == "Animal" && r != null && r.enabled) found.Add(child);
            }
            return found;
        }
#endif

        public void Init(BridgeManager bridgeManager, Transform world, GameBalanceData balanceData)
        {
            bridge = bridgeManager;
            balance = balanceData;
            all.Add(this);

            SmoothWorld art = SmoothWorld.Instance;
            Sprite first = art.BridgeSprite(1);
            float aspect = first != null ? first.bounds.size.y / first.bounds.size.x : DefaultAspect;
            spot = art.Bridge(bridge.Index, aspect);
            height = spot.BaseWidth * aspect; // only the width is stretched to fit the banks
            rise = spot.Width * Mathf.Tan(spot.Tilt * Mathf.Deg2Rad);

            root = new GameObject("Bridge" + (bridge.Index + 1)).transform;
            root.SetParent(world, false);
            root.position = new Vector3(spot.CenterX, spot.CenterY, 0f);

            picture = ShapeFactory.Create("Picture", root, first, Color.white, Vector2.zero, Vector2.one, BridgeOrder);
            picture.enabled = false;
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

            timerLabel = WorldText.Create(world, "BridgeTimer", new Vector2(spot.CenterX, spot.CenterY - height * 0.5f - 0.04f), new Vector2(120f, 16f),
                new Vector2(0.5f, 1f), TextAnchor.UpperCenter, 12, "");
            var animalsObject = new GameObject("Animals");
            animalsObject.transform.SetParent(root, false);
            animals = animalsObject.AddComponent<TollAnimals>();
            animals.Init(art.Config, bridge, spot.Width, height, spot.Tilt);

            // One object in the drawing order: the deck, then the animals and the dust on it.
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
            }
            all.Remove(this);
        }

        // The wooden sign on the left bank at the landing, with the name, the level and the next cost on its board.
        void BuildSign(Transform world)
        {
            sign = new GameObject("Sign" + (bridge.Index + 1)).transform;
            sign.SetParent(world, false);
            signHeight = BasicSignHeight * SmoothWorld.Instance.Config.signScale;
            signWidth = signHeight * 1230f / 1100f;

            SmoothWorld art = SmoothWorld.Instance;
            signRect = art.SignRect(spot, height, signWidth, signHeight);
            float aspect = height / spot.BaseWidth;
            int count = art.Config.bridgeRows != null ? art.Config.bridgeRows.Length : 0;
            for (int i = 0; i < count; i++)
            {
                BridgeSpot other = art.Bridge(i, aspect);
                decks.Add(art.DeckRect(other, other.BaseWidth * aspect));
            }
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
                new Vector2(0.5f, 0.5f), TextAnchor.MiddleCenter, 10, "", false); // it belongs to the sign, so it zooms
            // Dark brown letters with a light outline: on this wood their contrast is 7.6 : 1 (light ones: 1.6 : 1).
            signLabelScale = signLabel.transform.localScale;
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

            art.Nav.Obstacles.Add(new NavObstacle
            {
                Name = "a sign post", X = (signRect.Left + signRect.Right) * 0.5f,
                Y = signRect.Bottom - art.Config.signPostDepth * 0.5f,
                HalfWidth = art.Config.signPostWidth * 0.5f, HalfHeight = art.Config.signPostDepth * 0.5f
            });
        }

        void BuildBuilder(Transform world)
        {
            Sprite sprite = TripVisuals.Instance != null ? TripVisuals.Instance.BeaverSprite : null;
            var go = new GameObject("BridgeBuilder");
            go.transform.SetParent(world, false);

            // At the left end of the bridge (the village side), on dry land: away from the real edge of the water.
            SmoothWorld art = SmoothWorld.Instance;
            float feet = spot.CenterY - height * (0.5f - BuilderFeetLift) - rise * 0.5f;
            float edge = Mathf.Min(art.BankX(false, feet - 0.05f), art.BankX(false, feet + 0.1f));
            go.transform.position = new Vector3(edge - art.Config.builderBankGap, feet, 0f);

            BeaverSpriteAnimator smoothBuilder = BeaverSpriteAnimator.Create(go.transform, 7);
            if (smoothBuilder == null && sprite != null)
                ShapeFactory.Create("BeaverSprite", go.transform, sprite, Color.white, Vector2.zero, Vector2.one, 7);
            else if (smoothBuilder == null)
                ShapeFactory.Create("Body", go.transform, ShapeFactory.Circle, new Color(0.58f, 0.37f, 0.18f),
                    new Vector2(0f, 0.25f), new Vector2(0.5f, 0.4f), 7);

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

        /// <summary>Every bridge as something to tap: its deck (the visible picture) or its sign.</summary>
        public static void AddTapCandidates(Vector2 point, float reach, List<TapCandidate> candidates)
        {
            foreach (BridgeVisuals v in all)
            {
                candidates.Add(new TapCandidate(DepthOrder.Of(v.spot.CenterY, 3), v.Hits(point, reach), v.bridge));
                candidates.Add(new TapCandidate(DepthOrder.Of(v.sign.position.y, 4), v.HitsSign(point), v.bridge));
            }
        }

        bool HitsSign(Vector2 point)
        {
            Vector3 foot = sign.position;
            return Mathf.Abs(point.x - foot.x) <= signWidth * signGrown * 0.5f
                   && point.y >= foot.y && point.y <= foot.y + signHeight * signGrown;
        }

        bool Hits(Vector2 point, float reach)
        {
            float bottom = spot.CenterY - height * 0.5f;
            int level = Mathf.Clamp(Mathf.Max(1, bridge.Level), 1, SmoothWorld.BridgeLooks);
            Sprite sprite = SmoothWorld.Instance.BridgeSprite(level);
            byte[] alpha = shapes[level - 1];
            if (sprite == null || alpha == null) // no picture: the plain strip
                return point.x >= spot.Left && point.x <= spot.Right && point.y >= bottom - reach && point.y <= bottom + height + reach;

            var box = new PixelBox
            {
                X = (int)sprite.rect.x, Y = (int)sprite.rect.y, Width = (int)sprite.rect.width, Height = (int)sprite.rect.height
            };
            float x = (point.x - spot.Left) / spot.Width * box.Width;
            float y = (point.y - bottom) / height * box.Height;
            return TapPick.OnPicture(alpha, sprite.texture.width, box, x, y, reach / height * box.Height);
        }

        // Far out the whole sign grows, so its letters keep their size on the screen: down and away from the water.
        void GrowSign()
        {
            float grow = ZoomMath.Grow(KeepScreenSize.Zoom, SmoothWorld.Instance.Config.signFullSizeZoom);
            if (grow == signGrown) return;
            signGrown = grow;
            sign.position = Foot(BankLayout.Grown(signRect, grow, decks));
            sign.localScale = new Vector3(grow, grow, 1f);
            signLabel.transform.position = sign.position + new Vector3(0f, signHeight * FieldMiddle * grow, 0f);
            signLabel.transform.localScale = new Vector3(signLabelScale.x * grow, signLabelScale.y * grow, signLabelScale.z);
        }

        void Update()
        {
            if (bridge == null) return;
            GrowSign();

            ShowLevel(bridge.Level);
            bool building = bridge.Phase == BridgePhase.Building;
            if (building) dust.Build((float)bridge.Progress);
            else if (dust.Building) dust.Clear();

            BridgeLevel next = bridge.Next;
            SetSign(bridge.Name + "\n" + Texts.Get("sign.level", bridge.Level) + "\n" +
                    (building ? Texts.Get(bridge.Level == 0 ? "sign.building" : "sign.upgrading")
                     : next == null ? Texts.Get("sign.max") : Texts.Get("sign.cost", NumberFormatter.Format(next.woodCost))));

            timerLabel.enabled = building;
            if (building) timerLabel.text = TimeFormatter.Format(bridge.RemainingBuildSeconds());
            UpdateBuilder();
        }

        // Letters as big as the field allows; never under the smallest size, even at the farthest zoom.
        void SetSign(string text)
        {
            if (signLabel.text == text) return;
            signLabel.text = text;
            Vector2 box = signLabel.rectTransform.sizeDelta;
            float perSize = signLabel.GetPreferredValues(text).x / Mathf.Max(0.01f, signLabel.fontSize);
            float min = Readability.MinWorldSize(UiSkin.MinTextPixels, SmoothWorld.Instance.Config.signFullSizeZoom);
            signLabel.fontSize = Readability.SignFontSize(box.x, box.y, perSize, min);
        }

        void ShowLevel(int level)
        {
            if (level == shownLevel) return;
            shownLevel = level;
            Sprite sprite = level > 0 ? SmoothWorld.Instance.BridgeSprite(level) : null;
            picture.enabled = sprite != null;
            if (sprite == null) return;
            picture.sprite = sprite;
            float scale = spot.BaseWidth / sprite.bounds.size.x;
            picture.transform.localScale = new Vector3(spot.Width / sprite.bounds.size.x, scale, 1f);
        }

        // The builder is visible while the construction runs (and the walking beaver has arrived).
        void UpdateBuilder()
        {
            bool shouldShow = bridge.Phase == BridgePhase.Building && bridge.BuilderCount > 0;
            if (!builderShown && shouldShow && builderWalkersComing == 0)
            {
                builderShown = true;
                builder.SetWorking(true);
            }
            else if (builderShown && !shouldShow)
            {
                HideBuilder();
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
            builder.SetWorking(false);
            builderCount.enabled = false;
        }

        void OnBuildStarted()
        {
            if (TripVisuals.Instance == null) return;
            builderWalkersComing++;
            StartCoroutine(Walk(TripVisuals.Instance.DoorPosition, builder.transform.position, true));
        }

        void OnBuilt(bool live)
        {
            if (!live) // finished while the game was closed: nothing to show
            {
                dust.Clear();
                return;
            }
            // The new level appears under a thick cloud, which then settles.
            dust.Finish();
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
            yield return BeaverWalk.Run(go.transform, smooth, BeaverState.Walk, from, to, toSite, BuilderWalkSeconds);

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
