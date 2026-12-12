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
        const float MaxWalkSeconds = 3f;
        const float BuilderWalkSeconds = 1.5f;
        const float SignGap = 0.25f;        // the sign stands this far right of the bridge
        const float BuilderGap = 0.25f;     // the builder stands this far left of it
        const float DefaultAspect = 0.167f; // height / width, when there is no picture

        static readonly Color Peg = new Color(0.3f, 0.18f, 0.08f, 1f);
        static readonly Color Plaque = new Color(0.82f, 0.68f, 0.42f, 1f);

        static readonly List<BridgeVisuals> all = new List<BridgeVisuals>();

        BridgeManager bridge;
        GameBalanceData balance;
        Transform root;
        BridgeSpot spot;
        float height;
        SpriteRenderer picture;
        BridgeDust dust;
        Text signLabel;
        Text timerLabel;
        Text popup;
        int shownLevel = -1;
        long animalStartedFor = -1;
        Coroutine popupRoutine;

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
            spot = art.Bridge(bridge.Index);
            Sprite first = art.BridgeSprite(1);
            height = spot.Width * (first != null ? first.bounds.size.y / first.bounds.size.x : DefaultAspect);

            root = new GameObject("Bridge" + (bridge.Index + 1)).transform;
            root.SetParent(world, false);
            root.position = new Vector3(spot.CenterX, spot.CenterY, 0f);

            picture = ShapeFactory.Create("Picture", root, first, Color.white, Vector2.zero, Vector2.one, BridgeOrder);
            picture.enabled = false;

            var dustObject = new GameObject("Dust");
            dustObject.transform.SetParent(root, false);
            dust = dustObject.AddComponent<BridgeDust>();
            dust.Init(art.Config.dust, art.DustSprites,
                      new Rect(spot.Left, spot.CenterY - height * 0.5f, spot.Width, height));

            BuildSign();
            BuildBuilder(world);

            timerLabel = WorldText.Create(root, "BridgeTimer", new Vector2(0f, -height * 0.5f - 0.04f), new Vector2(120f, 16f),
                new Vector2(0.5f, 1f), TextAnchor.UpperCenter, 12, "");
            popup = WorldText.Create(root, "TollText", new Vector2(0f, height * 0.5f), new Vector2(120f, 16f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
            popup.color = new Color(1f, 0.93f, 0.55f);
            popup.enabled = false;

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
            sign.localPosition = new Vector3(spot.Width * 0.5f + SignGap, -height * 0.5f, 0f);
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

            // At the end of the bridge that is nearer to the house.
            float door = TripVisuals.Instance != null ? TripVisuals.Instance.DoorPosition.x : spot.Left;
            bool atLeft = Mathf.Abs(door - spot.Left) <= Mathf.Abs(door - spot.Right);
            go.transform.position = new Vector3(atLeft ? spot.Left - BuilderGap : spot.Right + BuilderGap,
                                                spot.CenterY - height * 0.5f, 0f);

            BeaverSpriteAnimator smoothBuilder = BeaverSpriteAnimator.Create(go.transform, 7);
            if (smoothBuilder == null && sprite != null)
                ShapeFactory.Create("BeaverSprite", go.transform, sprite, Color.white, Vector2.zero, Vector2.one, 7);
            else if (smoothBuilder == null)
                ShapeFactory.Create("Body", go.transform, ShapeFactory.Circle, new Color(0.58f, 0.37f, 0.18f),
                    new Vector2(0f, 0.25f), new Vector2(0.5f, 0.4f), 7);

            builder = go.AddComponent<BeaverAnimator>();
            builder.Init(balance);
            if (smoothBuilder != null) builder.UseSmooth(smoothBuilder, atLeft ? Vector2.right : Vector2.left); // faces the bridge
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
                float bottom = v.spot.CenterY - v.height * 0.5f;
                bool onBridge = point.x >= v.spot.Left && point.x <= v.spot.Right
                             && point.y >= bottom - 0.2f && point.y <= bottom + v.height + 0.2f;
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
            if (bridge.Level > 0) UpdateAnimals(); // also during an upgrade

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
            float scale = spot.Width / sprite.bounds.size.x;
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

            float time = 0f;
            while (time < BuilderWalkSeconds)
            {
                time += Time.deltaTime;
                float t = Mathf.Clamp01(time / BuilderWalkSeconds);
                float hop = smooth != null ? 0f : Mathf.Abs(Mathf.Sin(t * Mathf.PI * 6f)) * 0.06f;
                go.transform.position = Vector3.Lerp(from, to, t) + new Vector3(0f, hop, 0f);
                yield return null;
            }

            Destroy(go);
            if (toSite) builderWalkersComing--;
        }

        // The animal starts to walk a few seconds BEFORE the crossing is counted, so it arrives
        // on the other side just when the toll is paid.
        void UpdateAnimals()
        {
            float walk = Mathf.Min(MaxWalkSeconds, bridge.CrossingInterval);
            long nextDue = bridge.LastCrossingUtc + (long)Mathf.Round(bridge.CrossingInterval);
            double now = TripManager.NowSeconds();
            if (animalStartedFor == nextDue || now >= nextDue || now < nextDue - walk) return;

            animalStartedFor = nextDue;
            TollAnimal[] animals = bridge.Animals;
            if (animals.Length == 0) return;
            StartCoroutine(Cross(animals[(int)(bridge.CrossingCount % animals.Length)].Name, (float)(nextDue - now)));
        }

        // A few circles for each kind of animal.
        static void BuildAnimal(Transform animal, string kind)
        {
            switch (kind)
            {
                case "mouse":
                    ShapeFactory.Create("Body", animal, ShapeFactory.Circle, new Color(0.62f, 0.62f, 0.65f),
                        new Vector2(0f, 0.1f), new Vector2(0.22f, 0.18f), 5);
                    break;
                case "hedgehog":
                    ShapeFactory.Create("Spikes", animal, ShapeFactory.Circle, new Color(0.3f, 0.22f, 0.16f),
                        new Vector2(0.03f, 0.13f), new Vector2(0.32f, 0.26f), 4);
                    ShapeFactory.Create("Face", animal, ShapeFactory.Circle, new Color(0.82f, 0.66f, 0.45f),
                        new Vector2(-0.1f, 0.08f), new Vector2(0.15f, 0.14f), 5);
                    break;
                case "hare":
                    ShapeFactory.Create("Body", animal, ShapeFactory.Circle, new Color(0.74f, 0.66f, 0.55f),
                        new Vector2(0f, 0.12f), new Vector2(0.26f, 0.22f), 5);
                    ShapeFactory.Create("EarLeft", animal, ShapeFactory.Circle, new Color(0.74f, 0.66f, 0.55f),
                        new Vector2(-0.06f, 0.3f), new Vector2(0.07f, 0.22f), 4);
                    ShapeFactory.Create("EarRight", animal, ShapeFactory.Circle, new Color(0.74f, 0.66f, 0.55f),
                        new Vector2(0.06f, 0.3f), new Vector2(0.07f, 0.22f), 4);
                    break;
                default: // the squirrel, and any new kind of animal
                    ShapeFactory.Create("Body", animal, ShapeFactory.Circle, new Color(0.9f, 0.5f, 0.12f),
                        new Vector2(0f, 0.12f), new Vector2(0.26f, 0.22f), 5);
                    ShapeFactory.Create("Tail", animal, ShapeFactory.Circle, new Color(0.75f, 0.38f, 0.08f),
                        new Vector2(0.15f, 0.2f), new Vector2(0.12f, 0.2f), 4);
                    break;
            }
        }

        // From the right bank to the village bank, on the walking line of the current level.
        IEnumerator Cross(string kind, float seconds)
        {
            var animal = new GameObject(kind).transform;
            animal.SetParent(root, false);
            BuildAnimal(animal, kind);

            float time = 0f;
            while (time < seconds)
            {
                time += Time.deltaTime;
                float t = Mathf.Clamp01(time / seconds);
                BridgeLevel level = bridge.Current;
                float line = level != null ? level.walkLine : 0.7f;
                float x = Mathf.Lerp(spot.Width * 0.46f, -spot.Width * 0.46f, t);
                float hop = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 14f)) * 0.04f;
                animal.localPosition = new Vector3(x, height * (Mathf.Clamp01(line) - 0.5f) + hop, 0f);
                yield return null;
            }
            Destroy(animal.gameObject);
        }

        void OnTollPaid(string animal, double[] amounts)
        {
            var parts = new List<string>();
            for (int i = 0; i < amounts.Length; i++)
            {
                if (amounts[i] > 0.0)
                    parts.Add("+" + NumberFormatter.Format(amounts[i]) + " " + ResourceNames.Word((ResourceType)i, amounts[i]));
            }
            if (parts.Count == 0) return;
            if (popupRoutine != null) StopCoroutine(popupRoutine);
            popupRoutine = StartCoroutine(RiseText(string.Join(", ", parts)));
        }

        // A short text over the bridge: it floats up for 1.5 seconds.
        IEnumerator RiseText(string text)
        {
            Vector3 start = new Vector3(0f, height * 0.5f, 0f);
            popup.transform.localPosition = start;
            popup.text = text;
            popup.enabled = true;
            float time = 0f;
            while (time < 1.5f)
            {
                time += Time.deltaTime;
                popup.transform.localPosition = start + new Vector3(0f, time * 0.25f, 0f);
                yield return null;
            }
            popup.enabled = false;
        }
    }
}
