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
        readonly DustGate dustGate = new DustGate(); // dust only from the first hit of the builder's axe
        TMP_Text signLabel;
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
            Sprite first = art.BridgeSprite(1);
            float aspect = first != null ? first.bounds.size.y / first.bounds.size.x : DefaultAspect;
            spot = art.Bridge(bridge.Index, aspect);
            height = spot.Width * aspect; // the whole picture is scaled to its river, never only one side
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
            animals.Init(art, bridge, spot, height);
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
                new Vector2(0.5f, 0.5f), TextAnchor.MiddleCenter, 10, "", false); // it belongs to the sign, so it zooms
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
            float bottom = spot.CenterY - height * 0.5f;
            if (!BridgeUi.InBand(point.x, point.y, spot.Left, spot.Right, bottom, height, reach)) return false;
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
            float y = (point.y - bottom) / height * box.Height;
            return TapPick.OnPicture(alpha, sprite.texture.width, box, x, y, reach / height * box.Height);
        }

        void Update()
        {
            if (bridge == null) return;
            BridgePhase phase = bridge.Phase;
            ShowSign(BridgeUi.SignShown(phase));
            BridgeLevel next = bridge.Next;
            if (signShown)
            {
                SetSign(bridge.Name + "\n" + Texts.Get("sign.level", bridge.Level) + "\n" +
                        (next == null ? Texts.Get("sign.max") : Texts.Get("sign.cost", NumberFormatter.Format(next.woodCost))));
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
            float y = size.Word ? spot.CenterY + height * 0.5f + WorldLabel.Above : spot.CenterY;
            statusLabel.transform.position = new Vector3(spot.CenterX, y, statusLabel.transform.position.z);

            string time = TimeFormatter.Format(bridge.RemainingBuildSeconds());
            statusLabel.text = size.Word ? Texts.Get(key) + "\n" + time : time;
        }

        // Letters as big as the field allows; never under the smallest size, even at the farthest zoom.
        void SetSign(string text)
        {
            if (signLabel.text == text) return;
            signLabel.text = text;
            Vector2 box = signLabel.rectTransform.sizeDelta;
            float perSize = signLabel.GetPreferredValues(text).x / Mathf.Max(0.01f, signLabel.fontSize);
            float min = Readability.MinWorldSize(UiSkin.MinTextPixels, Readability.SignTextZoom);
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
            float scale = BridgeRows.PictureScale(spot.Width, sprite.bounds.size.x);
            picture.transform.localScale = new Vector3(scale, scale, 1f);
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
