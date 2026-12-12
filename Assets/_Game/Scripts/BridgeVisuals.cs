using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// Placeholder look of one bridge (colored shapes made by code) across the river, its sign, and the animals
    /// that cross it. Every level has its own look. While building or upgrading, the new level grows stage by stage
    /// over the old one, with a countdown and the builders. There is one BridgeVisuals for each bridge.
    /// </summary>
    public class BridgeVisuals : MonoBehaviour
    {
        // Bridge 1 on the left of the river, bridge 2 between the tree and the house (the buttons at the bottom left
        // do not cover it). More bridges continue to the right.
        static readonly float[] Positions = { -3.2f, 0.8f, 2.6f, 4.2f };
        const float HalfWidth = 0.7f;      // of the tap area
        const float SignTop = 0.35f;
        const float RiverTop = -1.62f;     // where the animals come from (the river bank)
        const float RiverBottom = -2.85f;  // the other side (below the bottom edge of the view)
        const float MaxWalkSeconds = 3f;
        const float BuilderWalkSeconds = 1.5f;

        static readonly Color Twig = new Color(0.45f, 0.28f, 0.12f, 1f);
        static readonly Color TwigLight = new Color(0.55f, 0.36f, 0.16f, 1f);
        static readonly Color Peg = new Color(0.3f, 0.18f, 0.08f, 1f);
        static readonly Color Plaque = new Color(0.82f, 0.68f, 0.42f, 1f);
        static readonly Color Plank = new Color(0.78f, 0.6f, 0.35f, 1f);
        static readonly Color PlankLight = new Color(0.86f, 0.7f, 0.45f, 1f);
        static readonly Color Log = new Color(0.4f, 0.24f, 0.1f, 1f);
        static readonly Color LogLight = new Color(0.5f, 0.31f, 0.13f, 1f);
        static readonly Color Stone = new Color(0.55f, 0.56f, 0.6f, 1f);
        static readonly Color StoneLight = new Color(0.68f, 0.69f, 0.72f, 1f);

        static readonly List<BridgeVisuals> all = new List<BridgeVisuals>();

        BridgeManager bridge;
        float bridgeX;
        GameBalanceData balance;
        Transform root;
        Text signLabel;
        Text timerLabel;
        Text popup;
        StagedBuilding current;      // the finished level (null while not built)
        StagedBuilding construction; // the level being built (null otherwise)
        int currentLevel = -1;
        int constructionLevel = -1;
        int lastStage = -1;
        long animalStartedFor = -1;
        Coroutine popupRoutine;

        // The builder beaver at the bridge (the same picture and rocking as the beaver at the tree).
        BeaverAnimator builder;
        Text builderCount;
        bool builderShown;
        int builderWalkersComing;

        public void Init(BridgeManager bridgeManager, Transform world, GameBalanceData balanceData)
        {
            bridge = bridgeManager;
            balance = balanceData;
            all.Add(this);
            bridgeX = bridge.Index < Positions.Length ? Positions[bridge.Index] : Positions[Positions.Length - 1];

            root = new GameObject("Bridge" + (bridge.Index + 1)).transform;
            root.SetParent(world, false);
            root.localPosition = new Vector3(bridgeX, 0f, 0f);

            BuildSign();
            BuildBuilder(world);

            timerLabel = WorldText.Create(root, "BridgeTimer", new Vector2(0f, -1.56f), new Vector2(120f, 16f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
            popup = WorldText.Create(root, "TollText", new Vector2(0f, -1.56f), new Vector2(120f, 16f),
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

        // The sign: a post with a plaque, and over it the name, the level and the cost of the next level.
        void BuildSign()
        {
            var sign = new GameObject("Sign").transform;
            sign.SetParent(root, false);
            ShapeFactory.Create("SignPost", sign, ShapeFactory.Square, Peg, new Vector2(0f, -1.05f), new Vector2(0.07f, 0.36f), 3);
            ShapeFactory.Create("SignPlaque", sign, ShapeFactory.Square, Plaque, new Vector2(0f, -0.8f), new Vector2(0.7f, 0.36f), 4);
            signLabel = WorldText.Create(sign, "SignLabel", new Vector2(0f, -0.56f), new Vector2(110f, 42f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
        }

        // The look of one level: a ladder across the river, one rung per stage. Levels 1..4 look different,
        // then the looks repeat. To use pictures later, replace the shapes inside each stage object.
        StagedBuilding BuildLook(int level, int order)
        {
            int count = bridge.Stages;
            var holder = new GameObject("Level" + level).transform;
            holder.SetParent(root, false);
            var stages = new List<Transform>();
            int look = (level - 1) % 4;
            for (int k = 0; k < count; k++)
            {
                float y = count == 1 ? -2.25f : -1.78f - k * (0.96f / (count - 1));
                var stage = new GameObject("Stage" + (k + 1)).transform;
                stage.SetParent(holder, false);
                stage.localPosition = new Vector3(0f, y, 0f);
                stage.localRotation = Quaternion.Euler(0f, 0f, look == 0 ? (k % 2 == 0 ? 2f : -2f) : 0f);
                stages.Add(stage);

                bool odd = k % 2 == 0;
                if (look == 0) // twigs with pegs
                {
                    Shape(stage, odd ? Twig : TwigLight, new Vector2(odd ? -0.03f : 0.04f, 0f), new Vector2(0.95f + (k % 3) * 0.05f, 0.1f), order);
                    Shape(stage, Peg, new Vector2(-0.5f, 0f), new Vector2(0.09f, 0.2f), order + 1);
                    Shape(stage, Peg, new Vector2(0.5f, 0f), new Vector2(0.09f, 0.2f), order + 1);
                }
                else if (look == 1) // light planks
                {
                    Shape(stage, odd ? Plank : PlankLight, Vector2.zero, new Vector2(1.05f, 0.17f), order);
                    Shape(stage, Peg, new Vector2(-0.55f, 0f), new Vector2(0.08f, 0.2f), order + 1);
                    Shape(stage, Peg, new Vector2(0.55f, 0f), new Vector2(0.08f, 0.2f), order + 1);
                }
                else if (look == 2) // thick logs with cut ends
                {
                    Shape(stage, odd ? Log : LogLight, Vector2.zero, new Vector2(1.05f, 0.19f), order);
                    ShapeFactory.Create("EndLeft", stage, ShapeFactory.Circle, Plank, new Vector2(-0.53f, 0f), new Vector2(0.13f, 0.2f), order + 1);
                    ShapeFactory.Create("EndRight", stage, ShapeFactory.Circle, Plank, new Vector2(0.53f, 0f), new Vector2(0.13f, 0.2f), order + 1);
                }
                else // stone slabs
                {
                    Shape(stage, odd ? Stone : StoneLight, Vector2.zero, new Vector2(1.1f, 0.2f), order);
                }
            }

            StagedBuilding building = holder.gameObject.AddComponent<StagedBuilding>();
            building.SetStages(stages);
            return building;
        }

        static void Shape(Transform parent, Color color, Vector2 position, Vector2 size, int order)
        {
            ShapeFactory.Create("Part", parent, ShapeFactory.Square, color, position, size, order);
        }

        void BuildBuilder(Transform world)
        {
            Sprite sprite = TripVisuals.Instance != null ? TripVisuals.Instance.BeaverSprite : null;
            var go = new GameObject("BridgeBuilder");
            go.transform.SetParent(world, false);
            go.transform.localPosition = new Vector3(bridgeX + 0.8f, -1.66f, 0f);
            BeaverSpriteAnimator smoothBuilder = BeaverSpriteAnimator.Create(go.transform, 7);
            if (smoothBuilder == null && sprite != null)
                ShapeFactory.Create("BeaverSprite", go.transform, sprite, Color.white, Vector2.zero, Vector2.one, 7);
            else if (smoothBuilder == null)
                ShapeFactory.Create("Body", go.transform, ShapeFactory.Circle, new Color(0.58f, 0.37f, 0.18f),
                    new Vector2(0f, 0.25f), new Vector2(0.5f, 0.4f), 7);

            builder = go.AddComponent<BeaverAnimator>();
            builder.Init(balance);
            if (smoothBuilder != null) builder.UseSmooth(smoothBuilder, Vector2.left); // the bridge is left of the builder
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
                if (Mathf.Abs(point.x - v.bridgeX) <= HalfWidth && point.y >= RiverBottom && point.y <= SignTop) return v.bridge;
            }
            return null;
        }

        void Update()
        {
            if (bridge == null) return;

            UpdateLooks();
            BridgeLevel next = bridge.Next;
            signLabel.text = bridge.Name + "\nLevel " + bridge.Level + "\n" +
                             (bridge.Phase == BridgePhase.Building ? (bridge.Level == 0 ? "Building" : "Upgrading")
                              : next == null ? "Max level" : NumberFormatter.Format(next.woodCost) + " wood");

            timerLabel.enabled = bridge.Phase == BridgePhase.Building;
            if (timerLabel.enabled) timerLabel.text = TimeFormatter.Format(bridge.RemainingBuildSeconds());
            if (bridge.Level > 0) UpdateAnimals(); // also during an upgrade

            UpdateBuilder();
        }

        // Keeps the two looks in step with the state: the finished level, and the one growing over it.
        void UpdateLooks()
        {
            int building = bridge.Phase == BridgePhase.Building ? bridge.TargetLevel : 0;
            if (bridge.Level != currentLevel)
            {
                bool finishedNow = currentLevel >= 0 && construction != null && bridge.Level == constructionLevel;
                if (current != null) Destroy(current.gameObject);
                current = bridge.Level > 0 ? BuildLook(bridge.Level, 3) : null;
                currentLevel = bridge.Level;
                // A level finished in front of the player gets its last parts with the pop effect.
                if (current != null)
                {
                    current.SetStage(finishedNow ? construction.ShownStages : current.StageCount, false);
                    current.SetStage(current.StageCount, finishedNow);
                }
            }
            if (building != constructionLevel)
            {
                if (construction != null) Destroy(construction.gameObject);
                construction = building > 0 ? BuildLook(building, 5) : null;
                constructionLevel = building;
                if (construction != null)
                {
                    lastStage = bridge.Stage;
                    construction.SetStage(lastStage, false);
                }
            }
            else if (construction != null && bridge.Stage != lastStage)
            {
                lastStage = bridge.Stage;
                construction.SetStage(lastStage, true);
            }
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
            // Finished while the game runs: the builder leaves and walks home. (Offline: nobody is shown.)
            if (!live || !builderShown || TripVisuals.Instance == null) return;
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
                        new Vector2(0f, 0.1f), new Vector2(0.22f, 0.18f), 9);
                    break;
                case "hedgehog":
                    ShapeFactory.Create("Spikes", animal, ShapeFactory.Circle, new Color(0.3f, 0.22f, 0.16f),
                        new Vector2(0.03f, 0.13f), new Vector2(0.32f, 0.26f), 8);
                    ShapeFactory.Create("Face", animal, ShapeFactory.Circle, new Color(0.82f, 0.66f, 0.45f),
                        new Vector2(-0.1f, 0.08f), new Vector2(0.15f, 0.14f), 9);
                    break;
                case "hare":
                    ShapeFactory.Create("Body", animal, ShapeFactory.Circle, new Color(0.74f, 0.66f, 0.55f),
                        new Vector2(0f, 0.12f), new Vector2(0.26f, 0.22f), 9);
                    ShapeFactory.Create("EarLeft", animal, ShapeFactory.Circle, new Color(0.74f, 0.66f, 0.55f),
                        new Vector2(-0.06f, 0.3f), new Vector2(0.07f, 0.22f), 8);
                    ShapeFactory.Create("EarRight", animal, ShapeFactory.Circle, new Color(0.74f, 0.66f, 0.55f),
                        new Vector2(0.06f, 0.3f), new Vector2(0.07f, 0.22f), 8);
                    break;
                default: // the squirrel, and any new kind of animal
                    ShapeFactory.Create("Body", animal, ShapeFactory.Circle, new Color(0.9f, 0.5f, 0.12f),
                        new Vector2(0f, 0.12f), new Vector2(0.26f, 0.22f), 9);
                    ShapeFactory.Create("Tail", animal, ShapeFactory.Circle, new Color(0.75f, 0.38f, 0.08f),
                        new Vector2(0.15f, 0.2f), new Vector2(0.12f, 0.2f), 8);
                    break;
            }
        }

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
                float y = Mathf.Lerp(RiverTop, RiverBottom, t);
                float hop = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 8f)) * 0.04f;
                animal.localPosition = new Vector3(Mathf.Sin(t * 9f) * 0.03f, y + hop, 0f);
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
            Vector3 start = new Vector3(0f, -1.56f, 0f);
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
