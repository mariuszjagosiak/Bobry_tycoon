using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// The animals of one bridge. For each toll paid while the game runs one comes from the edge of the world
    /// along the right bank, walks up the ramp, stops in the middle, pays (an icon and "+N" float up), walks
    /// down to the left and goes on along the left bank to the edge of the world. At full speed at most three for one
    /// bridge and as many on the whole map as WorldConfig says (more when they walk slower, AnimalMath.Places).
    /// </summary>
    public class BridgeAnimals : MonoBehaviour
    {
        const int AnimalOrder = 4; // over the bridge (3), under the dust (6)
        const int IconOrder = DepthOrder.Floating;

        class Walker
        {
            public SpriteRenderer Picture;
            public AnimalKind Kind;
            public AnimalPath Path;
            public AnimalStep Step;
            public double[] Amounts;
            public float Time;
            public float Leaving; // seconds since it started to vanish on its way; under 0 = it walks on
            public float Stop; // while the bridge is upgraded: how far along the way it waits; under 0 = it does not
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

        static readonly List<BridgeAnimals> everywhere = new List<BridgeAnimals>();
        readonly List<Walker> walkers = new List<Walker>();
        readonly List<Popup> popups = new List<Popup>();
        AnimalSettings settings;
        BridgeRamp[] ramps;
        BridgeManager bridge;
        SmoothWorld art;
        BridgeSpot spot;
        float height;

        /// <summary>The object of this component lies in the middle of the bridge.</summary>
        public void Init(SmoothWorld world, BridgeManager bridgeManager, BridgeSpot bridgeSpot, float bridgeHeight)
        {
            art = world;
            settings = world.Config.animals;
            ramps = world.Config.ramps;
            bridge = bridgeManager;
            spot = bridgeSpot;
            height = bridgeHeight;
            everywhere.Add(this);
        }

        void OnDestroy() => everywhere.Remove(this);

        int Active()
        {
            int active = 0;
            foreach (Walker w in walkers) if (w.Alive) active++;
            return active;
        }

        float SpeedFactor => art.Config.walkSpeedMultiplier;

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
            int onMap = 0;
            foreach (BridgeAnimals other in everywhere) onMap += other.Active();
            if (!AnimalMath.MayAppear(Active(), onMap, settings.maxOnMap, SpeedFactor)) return; // the toll is counted anyway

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
            walker.Path = MakePath(kind);
            walker.Time = 0f;
            walker.Leaving = -1f;
            walker.Stop = -1f;
            walker.Alive = true;
            walker.Paid = false;
            walker.Picture.enabled = true;
            TollDisplay.Hold(walker.Amounts); // the counter waits until it has paid
            Place(walker);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DevEdge?.Invoke(walker.Picture, "appears");
#endif
        }

        void Update()
        {
            foreach (Walker w in walkers)
            {
                if (!w.Alive) continue;
                if (w.Leaving >= 0f)
                {
                    Vanish(w);
                    continue;
                }
                if (w.Stop >= 0f)
                {
                    if (!bridge.IsUsable)
                    {
                        WalkToWait(w);
                        continue;
                    }
                    GoOn(w);
                }
                w.Time += UnityEngine.Time.deltaTime;
                Place(w);
            }
            foreach (Popup p in popups)
            {
                if (p.Alive) Float(p);
            }
        }

        /// <summary>How many animals are on the bridge or a ramp now.</summary>
        public int OnDeck()
        {
            int count = 0;
            foreach (Walker w in walkers) if (w.Alive && w.Step.OnBridge) count++;
            return count;
        }

        /// <summary>
        /// An upgrade starts: the animals that have not reached the bridge yet walk up to it and wait there (at
        /// most animalWaitMax, the others vanish).
        /// </summary>
        public void StopBeforeBridge()
        {
            var coming = new List<Walker>();
            var toRamp = new List<float>();
            foreach (Walker w in walkers)
            {
                if (!w.Alive || w.Leaving >= 0f || !AnimalMath.TurnsBack(w.Step.Distance, w.Path.DeckStart)) continue;
                coming.Add(w);
                toRamp.Add(w.Path.DeckStart - w.Step.Distance);
            }
            float[] stops = AnimalMath.WaitStops(toRamp, settings.animalWaitGap / art.Config.mapPixelsPerUnit, settings.animalWaitMax);
            for (int i = 0; i < coming.Count; i++)
            {
                Walker w = coming[i];
                if (stops[i] < 0f) Leave(w);
                else
                {
                    Release(w); // a waiting animal does not hold the counter back
                    w.Stop = w.Path.DeckStart - stops[i];
                }
            }
        }

        // On to its place before the ramp, and there it stands.
        void WalkToWait(Walker walker)
        {
            float speed = Mathf.Max(0.05f, settings.walkSpeed * SpeedFactor);
            walker.Time = AnimalMath.WalkOn(walker.Time, UnityEngine.Time.deltaTime, walker.Stop, speed);
            Place(walker);
            if (walker.Alive && walker.Time * speed >= walker.Stop - 0.0001f)
                walker.Picture.sprite = Sheet(walker.Kind, settings)[AnimalMath.StandCell];
        }

        // The upgrade is done: over the new bridge, as far from its ramp as it stands.
        void GoOn(Walker walker)
        {
            float toRamp = walker.Path.DeckStart - walker.Step.Distance;
            walker.Path = MakePath(walker.Kind);
            walker.Time = Mathf.Max(0f, walker.Path.DeckStart - toRamp) / Mathf.Max(0.05f, settings.walkSpeed * SpeedFactor);
            walker.Stop = -1f;
        }

        // Its toll is in the store already, so the counter shows it now.
        void Release(Walker walker)
        {
            if (!walker.Paid) TollDisplay.Release(walker.Amounts);
            walker.Paid = true;
        }

        /// <summary>The animals on the bridge vanish (they stayed too long).</summary>
        public void ClearDeck()
        {
            foreach (Walker w in walkers)
                if (w.Alive && w.Step.OnBridge) Leave(w);
        }

        void Leave(Walker walker)
        {
            if (walker.Leaving >= 0f) return;
            Release(walker);
            walker.Leaving = 0f;
        }

        // It stands still and fades away.
        void Vanish(Walker walker)
        {
            walker.Leaving += UnityEngine.Time.deltaTime;
            float left = 1f - walker.Leaving / Mathf.Max(0.01f, settings.animalFadeSeconds);
            if (left <= 0f)
            {
                walker.Alive = false;
                walker.Picture.enabled = false;
                return;
            }
            walker.Picture.color = new Color(1f, 1f, 1f, walker.Step.Alpha * left);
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

        // From beyond the edge of the world on the right bank, over the bridge, and beyond the edge on the left one.
        AnimalPath MakePath(AnimalKind kind)
        {
            float line = bridge.Current != null ? Mathf.Clamp01(bridge.Current.walkLine) : 0.7f;
            BridgeRamp ramp = DeckProfile.ForLevel(ramps, bridge.Level);
            float slope = Mathf.Tan(spot.Tilt * Mathf.Deg2Rad);
            var x = new List<float>();
            var y = new List<float>();
            const int Parts = 48;
            var deckX = new float[Parts + 1];
            var deckY = new float[Parts + 1];
            for (int i = 0; i <= Parts; i++) // from the right end to the left one
            {
                float u = 1f - (float)i / Parts;
                deckX[i] = (u - 0.5f) * spot.Width;
                deckY[i] = height * (DeckProfile.Height(line, ramp, u) - 0.5f) - settings.feetDrop + deckX[i] * slope;
            }

            // The land way goes away from the other bridges: up for the top bridge, down for the others.
            int direction = bridge.Index == 0 ? -1 : 1;
            List<Vector2> before = Lead(deckX[0], deckY[0], true, direction, kind);
            for (int i = before.Count - 1; i > 0; i--)
            {
                x.Add(before[i].x);
                y.Add(before[i].y);
            }
            int deckFrom = x.Count;
            x.AddRange(deckX);
            y.AddRange(deckY);
            int deckTo = x.Count - 1;
            List<Vector2> after = Lead(deckX[Parts], deckY[Parts], false, direction, kind);
            for (int i = 1; i < after.Count; i++)
            {
                x.Add(after[i].x);
                y.Add(after[i].y);
            }
            return new AnimalPath(x, y, deckFrom, deckTo);
        }

        // The way on land from an end of the bridge (units from its middle), the end of the bridge first.
        List<Vector2> Lead(float x, float y, bool right, int direction, AnimalKind kind)
        {
            Vector3 middle = transform.position;
            float ppu = art.Config.mapPixelsPerUnit, gap = art.Config.treeWaterMargin;
            NavPoint end = art.ToMap(middle + new Vector3(x, y, 0f));
            float tall = (float)(AnimalMath.HeightInBeavers(settings, kind) * SpriteSheetMath.BeaverHeight) * ppu;
            float edge = AnimalMath.EdgeRow(direction, art.MapRows, tall, settings.animalEdgeMargin,
                                            settings.walkSpeed * SpeedFactor * settings.animalFadeSeconds * ppu);
            var way = new List<Vector2>();
            foreach (NavPoint p in AnimalMath.ToEdge(art.AnimalNav(gap), row => art.BankColumn(right, row), end, right, gap, direction, edge))
                way.Add((Vector2)(art.WorldPoint(p.X, p.Y) - middle));
            way[0] = new Vector2(x, y);
            return way;
        }

        void Place(Walker walker)
        {
            AnimalStep step = AnimalMath.At(settings, walker.Path, walker.Time, SpeedFactor, bridge.TollEnabled);
            walker.Step = step;
            if (step.Done)
            {
                if (!walker.Paid) TollDisplay.Release(walker.Amounts); // a very long frame skipped the stop
                walker.Alive = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                DevEdge?.Invoke(walker.Picture, "vanishes");
#endif
                walker.Picture.enabled = false;
                return;
            }

            walker.Picture.sprite = Sheet(walker.Kind, settings)[step.Cell];
            walker.Picture.color = new Color(1f, 1f, 1f, step.Alpha);
            walker.Picture.transform.localPosition = new Vector3(step.X, step.Y, 0f);
            if (step.Dx != 0f) walker.Picture.flipX = step.Dx < 0f; // the sheets look right
            // On the bridge it is drawn over the deck; on land it is sorted by its own feet.
            float feet = step.OnBridge ? transform.position.y : transform.position.y + step.Y;
            walker.Picture.sortingOrder = DepthOrder.Of(feet, AnimalOrder);

            if (!walker.Paid && step.Distance >= walker.Path.PayAt)
            {
                walker.Paid = true;
                TollDisplay.Release(walker.Amounts);
                Pay(walker, step.Y + (float)(AnimalMath.HeightInBeavers(settings, walker.Kind) * SpriteSheetMath.BeaverHeight));
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>An animal appears or vanishes right now (for the development checks).</summary>
        public static event System.Action<SpriteRenderer, string> DevEdge;

        /// <summary>The animals that are fading now.</summary>
        public void DevFading(List<SpriteRenderer> found)
        {
            foreach (Walker w in walkers)
                if (w.Alive && w.Step.Alpha < 0.999f) found.Add(w.Picture);
        }

        /// <summary>The animals on the bridge and its ramps now (for the development checks).</summary>
        public void DevOnBridge(List<Transform> found)
        {
            foreach (Walker w in walkers)
                if (w.Alive && w.Step.OnBridge) found.Add(w.Picture.transform);
        }
#endif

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
                popup.Label.text = "+" + NumberFormatter.Amount(walker.Amounts[paid[n]]);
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
        /// <summary>The standing picture of an animal (for its order card), or null without the pictures.</summary>
        public static Sprite Standing(AnimalKind kind, AnimalSettings settings)
        {
            Sprite[] sheet = Sheet(kind, settings);
            return sheet == null ? null : sheet[AnimalMath.StandCell];
        }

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
