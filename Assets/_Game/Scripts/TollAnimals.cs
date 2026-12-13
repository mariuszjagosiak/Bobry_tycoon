using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// The animals on one bridge. For each toll paid while the game runs one walks in from the right, stops in the
    /// middle, pays (an icon and "+N" float up) and walks off to the left. At most three at once.
    /// </summary>
    public class TollAnimals : MonoBehaviour
    {
        const int AnimalOrder = 4; // over the bridge (3), under the dust (6)
        const int IconOrder = DepthOrder.Floating;

        class Walker
        {
            public SpriteRenderer Picture;
            public AnimalKind Kind;
            public double[] Amounts;
            public float Time;
            public bool Alive, Paid;
        }

        class Popup
        {
            public SpriteRenderer Icon;
            public TMP_Text Label;
            public Vector3 Start;
            public float Time;
            public bool Alive;
        }

        // The sheets are cut once for all bridges.
        static readonly Sprite[][] sheets = new Sprite[4][];
        static readonly string[] Files = { "animal_mouse", "animal_squirrel", "animal_hedgehog", "animal_hare" }; // order of AnimalKind

        readonly List<Walker> walkers = new List<Walker>();
        readonly List<Popup> popups = new List<Popup>();
        AnimalSettings settings;
        BridgeRamp[] ramps;
        BridgeManager bridge;
        float half, width, height, slope;

        /// <summary>The object of this component lies in the middle of the bridge.</summary>
        public void Init(WorldConfig config, BridgeManager bridgeManager, float bridgeWidth, float bridgeHeight, float tilt)
        {
            settings = config.animals;
            ramps = config.ramps;
            bridge = bridgeManager;
            width = bridgeWidth;
            half = bridgeWidth * 0.48f;
            height = bridgeHeight;
            slope = Mathf.Tan(tilt * Mathf.Deg2Rad);
        }

        // The icons and numbers live next to the bridge object, so they are not sorted with it.
        Transform floating;
        Transform Floating
        {
            get
            {
                if (floating == null)
                {
                    floating = new GameObject("TollPopups").transform;
                    floating.position = transform.position;
                }
                return floating;
            }
        }

        /// <summary>A toll was paid right now by this guest.</summary>
        public void Show(string guest, double[] amounts)
        {
            if (!bridge.IsUsable) return;
            int active = 0;
            foreach (Walker w in walkers) if (w.Alive) active++;
            if (!AnimalMath.MayAppear(active)) return; // the toll is counted anyway

            AnimalKind kind = AnimalMath.KindFor(guest);
            if (Sheet(kind, settings) == null) return;

            Walker walker = walkers.Find(w => !w.Alive);
            if (walker == null)
            {
                walker = new Walker
                {
                    Picture = ShapeFactory.Create("Animal", transform, null, Color.white, Vector2.zero, Vector2.one, AnimalOrder)
                };
                walkers.Add(walker);
            }
            walker.Kind = kind;
            walker.Amounts = (double[])amounts.Clone();
            walker.Time = 0f;
            walker.Alive = true;
            walker.Paid = false;
            walker.Picture.flipX = true; // the sheets look right, the animals walk left
            walker.Picture.enabled = true;
            TollDisplay.Hold(walker.Amounts); // the counter waits until it has paid
            Place(walker);
        }

        void Update()
        {
            if (bridge != null && !bridge.IsUsable) Clear(); // the upgrade started: nobody is on the bridge
            foreach (Walker w in walkers)
            {
                if (!w.Alive) continue;
                w.Time += UnityEngine.Time.deltaTime;
                Place(w);
            }
            foreach (Popup p in popups)
            {
                if (p.Alive) Float(p);
            }
        }

        // Whatever has not been paid on screen is shown in the counter at once.
        void OnDisable() => Clear();

        void Clear()
        {
            foreach (Walker w in walkers)
            {
                if (w.Alive && !w.Paid) TollDisplay.Release(w.Amounts);
                w.Alive = false;
                if (w.Picture != null) w.Picture.enabled = false;
            }
        }

        void Place(Walker walker)
        {
            AnimalStep step = AnimalMath.At(settings, half, walker.Time);
            if (step.Done)
            {
                if (!walker.Paid) TollDisplay.Release(walker.Amounts); // a very long frame skipped the stop
                walker.Alive = false;
                walker.Picture.enabled = false;
                return;
            }

            float line = bridge.Current != null ? Mathf.Clamp01(bridge.Current.walkLine) : 0.7f;
            // Up the ramp, over the deck and down the other ramp, on the tilted bridge.
            float surface = DeckProfile.Height(line, DeckProfile.ForLevel(ramps, bridge.Level), 0.5f + step.X / width);
            float feet = height * (surface - 0.5f) - settings.feetDrop + step.X * slope;
            walker.Picture.sprite = Sheet(walker.Kind, settings)[step.Cell];
            walker.Picture.color = new Color(1f, 1f, 1f, step.Alpha);
            walker.Picture.transform.localPosition = new Vector3(step.X, feet, 0f);

            if (step.Paying && !walker.Paid)
            {
                walker.Paid = true;
                TollDisplay.Release(walker.Amounts);
                Pay(walker, feet + (float)(AnimalMath.HeightInBeavers(settings, walker.Kind) * SpriteSheetMath.BeaverHeight));
            }
        }

        // One icon with "+N" for each resource, side by side over the head.
        void Pay(Walker walker, float headHeight)
        {
            var paid = new List<int>();
            for (int i = 0; i < walker.Amounts.Length; i++)
            {
                if (walker.Amounts[i] > 0.0) paid.Add(i);
            }
            for (int n = 0; n < paid.Count; n++)
            {
                Popup popup = popups.Find(p => !p.Alive);
                if (popup == null)
                {
                    popup = new Popup
                    {
                        Icon = ShapeFactory.Create("TollIcon", Floating, null, Color.white, Vector2.zero, Vector2.one, IconOrder),
                        Label = WorldText.Create(Floating, "TollAmount", Vector2.zero, new Vector2(40f, 16f),
                                                 new Vector2(0f, 0.5f), TextAnchor.MiddleLeft, 12, "")
                    };
                    popups.Add(popup);
                }
                popup.Alive = true;
                popup.Time = 0f;
                popup.Start = new Vector3((n - (paid.Count - 1) * 0.5f) * (settings.iconSize + 0.4f) - 0.12f,
                                          headHeight + settings.iconSize * 0.5f + 0.05f, 0f);
                popup.Icon.sprite = ResourceIcons.Get((ResourceType)paid[n]);
                popup.Icon.transform.localScale = new Vector3(settings.iconSize, settings.iconSize, 1f);
                popup.Label.text = "+" + NumberFormatter.Format(walker.Amounts[paid[n]]);
                popup.Icon.enabled = true;
                popup.Label.enabled = true;
                Float(popup);
            }
        }

        void Float(Popup popup)
        {
            popup.Time += UnityEngine.Time.deltaTime;
            float age = popup.Time / Mathf.Max(0.1f, settings.iconSeconds);
            if (age >= 1f)
            {
                popup.Alive = false;
                popup.Icon.enabled = false;
                popup.Label.enabled = false;
                return;
            }
            var alpha = Mathf.Clamp01((1f - age) / 0.4f);
            Vector3 at = popup.Start + new Vector3(0f, settings.iconRise * age, 0f);
            popup.Icon.transform.localPosition = at;
            popup.Icon.color = new Color(1f, 1f, 1f, alpha);
            popup.Label.transform.localPosition = at + new Vector3(settings.iconSize * 0.5f + 0.02f, 0f, 0f);
            popup.Label.color = new Color(1f, 0.93f, 0.55f, alpha);
        }

        // Cut into four parts, each trimmed to what is visible, with the feet as pivot.
        static Sprite[] Sheet(AnimalKind kind, AnimalSettings settings)
        {
            int k = (int)kind;
            if (sheets[k] != null && sheets[k][0] != null) return sheets[k];

            Texture2D texture = SmoothSprites.Load(Files[k]);
            byte[] alpha = SmoothSprites.Alpha(texture);
            if (alpha == null) return null;
            int[] borders = SpriteCuts.Borders(alpha, texture.width, texture.height, AnimalMath.Cells, 40, 40);
            var boxes = new PixelBox[AnimalMath.Cells];
            for (int i = 0; i < boxes.Length; i++)
            {
                if (!SpriteCuts.TryBox(alpha, texture.width, texture.height, borders[i], borders[i + 1], 40, out boxes[i])) return null;
            }

            PixelBox stand = boxes[AnimalMath.StandCell];
            float units = (float)(AnimalMath.HeightInBeavers(settings, kind) * SpriteSheetMath.BeaverHeight);
            float ppu = stand.Height / Mathf.Max(0.05f, units);
            var cut = new Sprite[boxes.Length];
            for (int i = 0; i < boxes.Length; i++)
            {
                PixelBox b = boxes[i];
                // The back of the animal is at the same place in every pose (the gift sticks out in front).
                cut[i] = SmoothSprites.Cut(texture, new Rect(b.X, b.Y, b.Width, b.Height),
                                           new Vector2(stand.Width * 0.5f / b.Width, 0f), ppu);
            }
            sheets[k] = cut;
            return cut;
        }
    }
}
