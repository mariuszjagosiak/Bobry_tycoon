using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// Placeholder look of one dam (colored shapes made by code) across the river, and the animals
    /// that cross it. NotBuilt: only a small sign (the building site), from the unlock level on. Building: the dam
    /// grows stage by stage with a countdown, and the builders work at it. Built: the full dam; the animals cross
    /// in turns every few seconds and pay the toll. There is one DamVisuals for each dam.
    /// </summary>
    public class DamVisuals : MonoBehaviour
    {
        // Twig Dam: on the left of the river, far from the house (right) and the tree crown (x from -1.8 to 0.2).
        const float TwigDamX = -3.2f;
        // Log Dam: between the tree and the house, so the buttons at the bottom left do not cover it.
        const float LogDamX = 0.8f;
        const float RiverTop = -1.62f;     // where the animals come from (the river bank)
        const float RiverBottom = -2.85f;  // the other side (below the bottom edge of the view)
        const float MaxWalkSeconds = 3f;
        const float BuilderWalkSeconds = 1.5f;

        static readonly Color Twig = new Color(0.45f, 0.28f, 0.12f, 1f);
        static readonly Color TwigLight = new Color(0.55f, 0.36f, 0.16f, 1f);
        static readonly Color Peg = new Color(0.3f, 0.18f, 0.08f, 1f);
        static readonly Color Plaque = new Color(0.82f, 0.68f, 0.42f, 1f);
        static readonly Color Log = new Color(0.4f, 0.24f, 0.1f, 1f);
        static readonly Color LogLight = new Color(0.5f, 0.31f, 0.13f, 1f);
        static readonly Color LogEnd = new Color(0.78f, 0.6f, 0.35f, 1f);

        static readonly List<DamVisuals> all = new List<DamVisuals>();

        DamManager dam;
        bool isLog;
        float damX;
        float halfWidth; // of the tap area
        GameBalanceData balance;
        Transform root;
        Transform marker;
        StagedBuilding building;
        Text markerLabel;
        Text timerLabel;
        Text popup;
        DamPhase shownPhase = (DamPhase)(-1);
        int lastStage = -1;
        long animalStartedFor = -1;
        Coroutine popupRoutine;

        // The builder beaver at the dam (the same picture and rocking as the beaver at the tree).
        BeaverAnimator builder;
        Text builderCount;
        bool builderShown;
        int builderWalkersComing;

        public void Init(DamManager damManager, Transform world, GameBalanceData balanceData)
        {
            dam = damManager;
            balance = balanceData;
            all.Add(this);
            isLog = dam.Id == DamIds.Log;
            damX = isLog ? LogDamX : TwigDamX;
            halfWidth = isLog ? 0.65f : 0.75f;

            root = new GameObject(isLog ? "LogDam" : "TwigDam").transform;
            root.SetParent(world, false);
            root.localPosition = new Vector3(damX, 0f, 0f);

            BuildMarker();
            BuildStages();
            BuildBuilder(world);

            timerLabel = WorldText.Create(root, "DamTimer", new Vector2(0f, -1.5f), new Vector2(120f, 16f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
            popup = WorldText.Create(root, "TollText", new Vector2(0f, -1.5f), new Vector2(120f, 16f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
            popup.color = new Color(1f, 0.93f, 0.55f);
            popup.enabled = false;

            dam.TollPaid += OnTollPaid;
            dam.BuildStarted += OnBuildStarted;
            dam.Built += OnBuilt;
        }

        void OnDestroy()
        {
            if (dam != null)
            {
                dam.TollPaid -= OnTollPaid;
                dam.BuildStarted -= OnBuildStarted;
                dam.Built -= OnBuilt;
            }
            all.Remove(this);
        }

        // The sign of the building site: a post with a plaque. It is the only thing before the construction.
        void BuildMarker()
        {
            marker = new GameObject("BuildingSite").transform;
            marker.SetParent(root, false);
            ShapeFactory.Create("SignPost", marker, ShapeFactory.Square, Peg, new Vector2(0f, -1.25f), new Vector2(0.07f, 0.8f), 3);
            ShapeFactory.Create("SignPlaque", marker, ShapeFactory.Square, Plaque, new Vector2(0f, -0.95f), new Vector2(0.8f, 0.5f), 4);
            markerLabel = WorldText.Create(marker, "SiteLabel", new Vector2(0f, -0.64f), new Vector2(110f, 28f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, dam.Name + "\n" + NumberFormatter.Format(dam.Cost) + " wood");
        }

        // The dam is a ladder of twigs across the river, from one bank to the other: one twig (with two pegs) per stage.
        // To use pictures later, replace the shapes inside each stage object.
        void BuildStages()
        {
            int count = dam.Stages;
            var stages = new List<Transform>();
            for (int k = 0; k < count; k++)
            {
                float y = count == 1 ? -2.25f : -1.78f - k * (0.96f / (count - 1));
                var stage = new GameObject("Stage" + (k + 1)).transform;
                stage.SetParent(root, false);
                stage.localPosition = new Vector3(0f, y, 0f);
                stage.localRotation = Quaternion.Euler(0f, 0f, k % 2 == 0 ? 2f : -2f);

                stages.Add(stage);
                if (isLog)
                {
                    // A thick log with its two cut ends.
                    ShapeFactory.Create("Log", stage, ShapeFactory.Square, k % 2 == 0 ? Log : LogLight,
                        Vector2.zero, new Vector2(1.0f, 0.17f), 3);
                    ShapeFactory.Create("EndLeft", stage, ShapeFactory.Circle, LogEnd, new Vector2(-0.5f, 0f), new Vector2(0.13f, 0.18f), 4);
                    ShapeFactory.Create("EndRight", stage, ShapeFactory.Circle, LogEnd, new Vector2(0.5f, 0f), new Vector2(0.13f, 0.18f), 4);
                    continue;
                }

                ShapeFactory.Create("Twig", stage, ShapeFactory.Square, k % 2 == 0 ? Twig : TwigLight,
                    new Vector2(k % 2 == 0 ? -0.03f : 0.04f, 0f), new Vector2(0.95f + (k % 3) * 0.05f, 0.1f), 3);
                ShapeFactory.Create("PegLeft", stage, ShapeFactory.Square, Peg, new Vector2(-0.5f, 0f), new Vector2(0.09f, 0.2f), 4);
                ShapeFactory.Create("PegRight", stage, ShapeFactory.Square, Peg, new Vector2(0.5f, 0f), new Vector2(0.09f, 0.2f), 4);
            }

            building = root.gameObject.AddComponent<StagedBuilding>();
            building.SetStages(stages);
        }

        void BuildBuilder(Transform world)
        {
            Sprite sprite = TripVisuals.Instance != null ? TripVisuals.Instance.BeaverSprite : null;
            var go = new GameObject("DamBuilder");
            go.transform.SetParent(world, false);
            go.transform.localPosition = new Vector3(damX + (isLog ? 0.7f : 0.85f), -1.66f, 0f);
            if (sprite != null)
                ShapeFactory.Create("BeaverSprite", go.transform, sprite, Color.white, Vector2.zero, Vector2.one, 7);
            else
                ShapeFactory.Create("Body", go.transform, ShapeFactory.Circle, new Color(0.58f, 0.37f, 0.18f),
                    new Vector2(0f, 0.25f), new Vector2(0.5f, 0.4f), 7);

            builder = go.AddComponent<BeaverAnimator>();
            builder.Init(balance);
            builder.SetWorking(false);

            builderCount = WorldText.Create(world, "DamWorkerCountText", Vector2.zero, new Vector2(40f, 14f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
            builderCount.enabled = false;
        }

        /// <summary>The dam (or its sign) at this world point, or null.</summary>
        public static DamManager DamAt(Vector2 point)
        {
            foreach (DamVisuals v in all)
            {
                if (v.Contains(point)) return v.dam;
            }
            return null;
        }

        bool Contains(Vector2 point)
        {
            return dam.IsUnlocked && Mathf.Abs(point.x - damX) <= halfWidth && point.y >= RiverBottom
                   && point.y <= (dam.Phase == DamPhase.NotBuilt ? -0.1f : -0.6f);
        }

        void Update()
        {
            if (dam == null) return;

            if (dam.Phase != shownPhase)
            {
                bool wasBuilding = shownPhase == DamPhase.Building;
                shownPhase = dam.Phase;
                ApplyPhase(wasBuilding);
            }

            // The level can change at any time, so the building site is checked every frame.
            bool showSite = shownPhase == DamPhase.NotBuilt && dam.IsUnlocked;
            if (marker.gameObject.activeSelf != showSite) marker.gameObject.SetActive(showSite);

            if (shownPhase == DamPhase.Building)
            {
                timerLabel.text = TimeFormatter.Format(dam.RemainingBuildSeconds());
                int stage = dam.Stage;
                if (stage != lastStage)
                {
                    building.SetStage(stage, true);
                    lastStage = stage;
                }
            }
            else if (shownPhase == DamPhase.Built)
            {
                UpdateAnimals();
            }

            UpdateBuilder();
        }

        void ApplyPhase(bool wasBuilding)
        {
            timerLabel.enabled = shownPhase == DamPhase.Building;

            // At the start of the game (or after being away) the dam jumps to the right stage without the pop effect.
            if (shownPhase == DamPhase.NotBuilt) building.SetStage(0, false);
            else if (shownPhase == DamPhase.Built) building.SetStage(building.StageCount, wasBuilding);
            else
            {
                lastStage = dam.Stage;
                building.SetStage(lastStage, false);
            }
        }

        // The builder is visible while the construction runs (and the walking beaver has arrived).
        void UpdateBuilder()
        {
            bool shouldShow = shownPhase == DamPhase.Building && dam.BuilderCount > 0;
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
                builderCount.text = dam.BuilderCount.ToString();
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

        // One beaver walks for the whole group. toSite = true: it joins the builder at the dam.
        IEnumerator Walk(Vector3 from, Vector3 to, bool toSite)
        {
            var go = new GameObject("WalkingBuilder");
            Sprite sprite = TripVisuals.Instance != null ? TripVisuals.Instance.BeaverSprite : null;
            if (sprite != null)
                ShapeFactory.Create("Sprite", go.transform, sprite, Color.white, Vector2.zero, Vector2.one, 8);
            else
                ShapeFactory.Create("Body", go.transform, ShapeFactory.Circle, new Color(0.58f, 0.37f, 0.18f),
                    new Vector2(0f, 0.25f), new Vector2(0.5f, 0.4f), 8);

            float time = 0f;
            while (time < BuilderWalkSeconds)
            {
                time += Time.deltaTime;
                float t = Mathf.Clamp01(time / BuilderWalkSeconds);
                float hop = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 6f)) * 0.06f;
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
            float walk = Mathf.Min(MaxWalkSeconds, dam.CrossingInterval);
            long nextDue = dam.LastCrossingUtc + (long)Mathf.Round(dam.CrossingInterval);
            double now = TripManager.NowSeconds();
            if (animalStartedFor == nextDue || now >= nextDue || now < nextDue - walk) return;

            animalStartedFor = nextDue;
            TollAnimal[] animals = dam.Spec.Animals;
            StartCoroutine(Cross(animals[(int)(dam.CrossingCount % animals.Length)].Name, (float)(nextDue - now)));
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
                default: // squirrel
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

        void OnTollPaid(int animal, double[] amounts)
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

        // A short text over the dam: it floats up for 1.5 seconds.
        IEnumerator RiseText(string text)
        {
            Vector3 start = new Vector3(0f, -1.5f, 0f);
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
