using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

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
        const float SignGap = 0.2f;         // the sign stands this far right of the bridge
        const float BuilderFeetLift = 0.3f; // of the bridge height: where the ramp meets the land
        const float DefaultAspect = 0.167f; // height / width, when there is no picture

        static readonly Color Peg = new Color(0.3f, 0.18f, 0.08f, 1f);
        static readonly Color Plaque = new Color(0.82f, 0.68f, 0.42f, 1f);

        static readonly List<BridgeVisuals> all = new List<BridgeVisuals>();

        BridgeManager bridge;
        GameBalanceData balance;
        Transform root;
        BridgeSpot spot;
        float height;
        float rise; // how much higher the right end is than the left one
        SpriteRenderer picture;
        BridgeDust dust;
        Text signLabel;
        Text timerLabel;
        TollAnimals animals;
        int shownLevel = -1;

        // The builder beaver at the bridge (the same picture as the beaver at the tree).
        BeaverAnimator builder;
        Text builderCount;
        bool builderShown;
        int builderWalkersComing;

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
            picture.transform.localRotation = Quaternion.Euler(0f, 0f, spot.Tilt);

            var dustObject = new GameObject("Dust");
            dustObject.transform.SetParent(root, false);
            dust = dustObject.AddComponent<BridgeDust>();
            dust.Init(art.Config.dust, art.DustSprites,
                      new Rect(spot.Left, spot.CenterY - height * 0.5f, spot.Width, height));

            BuildSign();
            BuildBuilder(world);

            timerLabel = WorldText.Create(root, "BridgeTimer", new Vector2(0f, -height * 0.5f - 0.04f), new Vector2(120f, 16f),
                new Vector2(0.5f, 1f), TextAnchor.UpperCenter, 12, "");
            var animalsObject = new GameObject("Animals");
            animalsObject.transform.SetParent(root, false);
            animals = animalsObject.AddComponent<TollAnimals>();
            animals.Init(art.Config, bridge, spot.Width, height, spot.Tilt);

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

        // The sign on the right bank: a post with a plaque, and over it the name, the level and the next cost.
        void BuildSign()
        {
            var sign = new GameObject("Sign").transform;
            sign.SetParent(root, false);
            sign.localPosition = new Vector3(spot.Width * 0.5f + SignGap, -height * 0.5f + rise * 0.5f, 0f);
            ShapeFactory.Create("SignPost", sign, ShapeFactory.Square, Peg, new Vector2(0f, 0.18f), new Vector2(0.07f, 0.36f), 3);
            ShapeFactory.Create("SignPlaque", sign, ShapeFactory.Square, Plaque, new Vector2(0f, 0.43f), new Vector2(0.7f, 0.36f), 4);
            signLabel = WorldText.Create(sign, "SignLabel", new Vector2(0f, 0.66f), new Vector2(110f, 42f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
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

            builderCount = WorldText.Create(world, "BridgeWorkerCountText", Vector2.zero, new Vector2(40f, 14f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
            builderCount.enabled = false;
        }

        /// <summary>The bridge (or its sign) at this world point, or null.</summary>
        public static BridgeManager BridgeAt(Vector2 point)
        {
            foreach (BridgeVisuals v in all)
            {
                // The middle line of a tilted bridge climbs from the left to the right.
                float along = Mathf.Clamp01((point.x - v.spot.Left) / v.spot.Width) - 0.5f;
                float low = v.spot.CenterY - v.height * 0.5f + v.rise * along;
                bool onBridge = point.x >= v.spot.Left && point.x <= v.spot.Right
                             && point.y >= low - 0.2f && point.y <= low + v.height + 0.2f;
                float bottom = v.spot.CenterY - v.height * 0.5f + v.rise * 0.5f;
                float signX = v.spot.Right + SignGap;
                bool onSign = Mathf.Abs(point.x - signX) <= 0.5f && point.y >= bottom && point.y <= bottom + 1.6f;
                if (onBridge || onSign) return v.bridge;
            }
            return null;
        }

        void Update()
        {
            if (bridge == null) return;

            ShowLevel(bridge.Level);
            bool building = bridge.Phase == BridgePhase.Building;
            if (building) dust.Build((float)bridge.Progress);
            else if (dust.Building) dust.Clear();

            BridgeLevel next = bridge.Next;
            signLabel.text = bridge.Name + "\nLevel " + bridge.Level + "\n" +
                             (building ? (bridge.Level == 0 ? "Building" : "Upgrading")
                              : next == null ? "Max level" : NumberFormatter.Format(next.woodCost) + " wood");

            timerLabel.enabled = building;
            if (building) timerLabel.text = TimeFormatter.Format(bridge.RemainingBuildSeconds());
            UpdateBuilder();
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
                builderCount.enabled = true;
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
            Sprite sprite = TripVisuals.Instance != null ? TripVisuals.Instance.BeaverSprite : null;
            BeaverSpriteAnimator smooth = BeaverSpriteAnimator.Create(go.transform, 8);
            if (smooth != null) smooth.Play(BeaverState.Walk, to - from);
            else if (sprite != null)
                ShapeFactory.Create("Sprite", go.transform, sprite, Color.white, Vector2.zero, Vector2.one, 8);
            else
                ShapeFactory.Create("Body", go.transform, ShapeFactory.Circle, new Color(0.58f, 0.37f, 0.18f),
                    new Vector2(0f, 0.25f), new Vector2(0.5f, 0.4f), 8);

            if (toSite) BeaverHouse.Pass(); // out of the door
            bool knocked = toSite;

            float time = 0f;
            while (time < BuilderWalkSeconds)
            {
                time += Time.deltaTime;
                if (!knocked && time >= BuilderWalkSeconds - 0.3f)
                {
                    knocked = true;
                    BeaverHouse.Pass();
                }
                float t = Mathf.Clamp01(time / BuilderWalkSeconds);
                float hop = smooth != null ? 0f : Mathf.Abs(Mathf.Sin(t * Mathf.PI * 6f)) * 0.06f;
                go.transform.position = Vector3.Lerp(from, to, t) + new Vector3(0f, hop, 0f);
                yield return null;
            }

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
