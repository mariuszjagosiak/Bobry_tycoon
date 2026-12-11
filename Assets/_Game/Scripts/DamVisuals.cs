using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// Placeholder look of the Twig Dam (colored shapes made by code) across the river, and the animals
    /// that cross it. NotBuilt: a faint sketch with the name and the price. Building: the frame with a
    /// countdown. Built: the full dam; a mouse or a squirrel crosses every few seconds and pays the toll.
    /// </summary>
    public class DamVisuals : MonoBehaviour
    {
        // On the left of the river, far from the house (right) and the tree crown (x from -1.8 to 0.2).
        const float DamX = -3.2f;
        const float RiverTop = -1.62f;     // where the animals come from (the river bank)
        const float RiverBottom = -2.85f;  // the other side (below the bottom edge of the view)
        const float MaxWalkSeconds = 3f;

        static readonly Color Sketch = new Color(0.9f, 0.8f, 0.55f, 0.45f);
        static readonly Color Twig = new Color(0.45f, 0.28f, 0.12f, 1f);
        static readonly Color TwigLight = new Color(0.55f, 0.36f, 0.16f, 1f);
        static readonly Color Post = new Color(0.3f, 0.18f, 0.08f, 1f);

        public static DamVisuals Instance { get; private set; }

        DamManager dam;
        Transform root;
        SpriteRenderer[] twigs;
        SpriteRenderer[] posts;
        Text label;
        Text popup;
        DamPhase shownPhase = (DamPhase)(-1);
        long animalStartedFor = -1;
        Coroutine popupRoutine;

        public void Init(DamManager damManager, Transform world)
        {
            dam = damManager;
            Instance = this;

            root = new GameObject("TwigDam").transform;
            root.SetParent(world, false);
            root.localPosition = new Vector3(DamX, 0f, 0f);

            // Branches across the river (the river is horizontal: the dam is a ladder of twigs).
            twigs = new SpriteRenderer[6];
            for (int i = 0; i < twigs.Length; i++)
            {
                float jitter = (i % 2 == 0 ? -0.04f : 0.05f);
                twigs[i] = ShapeFactory.Create("Twig" + (i + 1), root, ShapeFactory.Square, Twig,
                    new Vector2(jitter, -1.85f - i * 0.17f), new Vector2(0.95f + (i % 3) * 0.05f, 0.09f), 3);
                twigs[i].transform.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 2f : -2f));
            }
            posts = new[]
            {
                ShapeFactory.Create("PostLeft", root, ShapeFactory.Square, Post, new Vector2(-0.5f, -2.28f), new Vector2(0.1f, 1.05f), 4),
                ShapeFactory.Create("PostRight", root, ShapeFactory.Square, Post, new Vector2(0.5f, -2.28f), new Vector2(0.1f, 1.05f), 4),
            };

            // Name and price / countdown, on the bank above the dam.
            label = WorldText.Create(root, "DamLabel", new Vector2(0f, -1.5f), new Vector2(120f, 28f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
            popup = WorldText.Create(root, "TollText", new Vector2(0f, -1.5f), new Vector2(120f, 16f),
                new Vector2(0.5f, 0f), TextAnchor.LowerCenter, 12, "");
            popup.color = new Color(1f, 0.93f, 0.55f);
            popup.enabled = false;

            dam.TollPaid += OnTollPaid;
        }

        void OnDestroy()
        {
            if (dam != null) dam.TollPaid -= OnTollPaid;
            if (Instance == this) Instance = null;
        }

        /// <summary>True if the world point is on the dam (or its label).</summary>
        public bool Contains(Vector2 point)
        {
            return Mathf.Abs(point.x - DamX) <= 0.75f && point.y >= RiverBottom && point.y <= -1.0f;
        }

        void Update()
        {
            if (dam == null) return;

            if (dam.Phase != shownPhase)
            {
                shownPhase = dam.Phase;
                ApplyPhase();
            }

            if (shownPhase == DamPhase.Building)
                label.text = TimeFormatter.Format(dam.RemainingBuildSeconds());
            else if (shownPhase == DamPhase.Built)
                UpdateAnimals();
        }

        void ApplyPhase()
        {
            for (int i = 0; i < twigs.Length; i++)
            {
                bool even = i % 2 == 0;
                switch (shownPhase)
                {
                    case DamPhase.NotBuilt: // a faint sketch: 3 twigs
                        twigs[i].enabled = even;
                        twigs[i].color = Sketch;
                        break;
                    case DamPhase.Building: // the frame: 3 twigs and the posts
                        twigs[i].enabled = even;
                        twigs[i].color = Twig;
                        break;
                    default: // built: all twigs
                        twigs[i].enabled = true;
                        twigs[i].color = even ? Twig : TwigLight;
                        break;
                }
            }
            foreach (SpriteRenderer post in posts) post.enabled = shownPhase != DamPhase.NotBuilt;

            label.enabled = shownPhase != DamPhase.Built;
            if (shownPhase == DamPhase.NotBuilt)
                label.text = "Twig Dam\n" + NumberFormatter.Format(dam.Cost) + " wood";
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
            bool mouse = dam.CrossingCount % 2 == 0;
            StartCoroutine(Cross(mouse, (float)(nextDue - now)));
        }

        IEnumerator Cross(bool mouse, float seconds)
        {
            var animal = new GameObject(mouse ? "Mouse" : "Squirrel").transform;
            animal.SetParent(root, false);
            if (mouse)
            {
                ShapeFactory.Create("Body", animal, ShapeFactory.Circle, new Color(0.62f, 0.62f, 0.65f),
                    new Vector2(0f, 0.1f), new Vector2(0.22f, 0.18f), 9);
            }
            else
            {
                ShapeFactory.Create("Body", animal, ShapeFactory.Circle, new Color(0.9f, 0.5f, 0.12f),
                    new Vector2(0f, 0.12f), new Vector2(0.26f, 0.22f), 9);
                ShapeFactory.Create("Tail", animal, ShapeFactory.Circle, new Color(0.75f, 0.38f, 0.08f),
                    new Vector2(0.15f, 0.2f), new Vector2(0.12f, 0.2f), 8);
            }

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

        void OnTollPaid(bool mouse, ResourceType type, double amount)
        {
            string word = type == ResourceType.Acorns ? "Acorn" : "Nut";
            if (popupRoutine != null) StopCoroutine(popupRoutine);
            popupRoutine = StartCoroutine(RiseText("+" + NumberFormatter.Format(amount) + " " + word + (amount == 1.0 ? "" : "s")));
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
