using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Dust clouds over one bridge while it is built. The puffs are reused (a pool). The thickness follows the
    /// progress; when the construction is done the dust drifts on and fades away. It is drawn
    /// under all texts, so it never hides the "Building" label.
    /// </summary>
    public class BridgeDust : MonoBehaviour
    {
        const int Order = 9; // over the bridge, the walkers and the front rail

        class Puff
        {
            public SpriteRenderer Picture;
            public float Age, Size, Alpha, X, Y;
            public bool Alive;
        }

        DustSettings settings;
        Sprite[] sprites;
        Puff[] puffs;
        Vector2 min, max;
        float progress;
        float toSpawn;
        float settleTime;
        int slot;
        bool building;
        bool settling;

        /// <summary>area = the outline of the bridge (world units).</summary>
        public void Init(DustSettings dustSettings, Sprite[] dustSprites, Rect area)
        {
            settings = dustSettings;
            sprites = dustSprites;
            Area(area);
            puffs = new Puff[DustMath.MaxPuffs(settings)];
        }

        /// <summary>Call every frame while there is building dust (DustGate).</summary>
        /// <summary>Where the puffs start: the picture of the bridge.</summary>
        public void Area(Rect area)
        {
            // The same for every building: the box of the building, made bigger around its middle.
            ScreenBox grown = BuildDustMath.Grow(new ScreenBox(area.xMin, area.yMin, area.width, area.height), settings != null ? settings.dustAreaScale : BuildDustMath.AreaScale);
            min = new Vector2(grown.X, grown.Y);
            max = new Vector2(grown.X + grown.Width, grown.Y + grown.Height);
        }

        public int Active
        {
            get { int n = 0; if (puffs != null) foreach (Puff p in puffs) if (p != null && p.Alive) n++; return n; }
        }
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        public int DevOutside; // puffs seen outside the area of the building
#endif

        public void Build(float buildProgress)
        {
            if (!building)
            {
                Clear();
                building = true;
                progress = buildProgress;
                // A few at once, so the dust is seen with the hit; then they come one after another.
                for (int i = 0; i < 3; i++) Spawn(0.1f);
                Draw();
            }
            progress = buildProgress;
        }

        /// <summary>The construction is done: a thick cloud hides the change, then it settles.</summary>
        public void Finish()
        {
            progress = 1f;
            if (puffs == null) return;
            for (int i = 0; i < puffs.Length; i++) Spawn(0.2f);
            for (int i = 0; i < puffs.Length; i++)
            {
                if (puffs[i] != null && puffs[i].Alive) puffs[i].Age = Mathf.Min(puffs[i].Age, 0.4f); // all fully visible
            }
            building = false;
            settling = true;
            settleTime = 0f;
            Draw();
        }

        /// <summary>The builders left: no new puffs, the rest fade away.</summary>
        public void Settle()
        {
            if (!building) return;
            building = false;
            settling = true;
            settleTime = 0f;
        }

        public void Clear()
        {
            building = settling = false;
            toSpawn = 0f;
            if (puffs == null) return;
            foreach (Puff p in puffs)
            {
                if (p == null) continue;
                p.Alive = false;
                p.Picture.enabled = false;
            }
        }

        public bool Building => building;

        // Takes a free puff. They go along the bridge in turns, so there are no holes.
        void Spawn(float age)
        {
            if (sprites == null || puffs.Length == 0) return;
            for (int i = 0; i < puffs.Length; i++)
            {
                if (puffs[i] == null)
                {
                    puffs[i] = new Puff
                    {
                        Picture = ShapeFactory.Create("Dust", transform, sprites[0], Color.white, Vector2.zero, Vector2.one, Order)
                    };
                }
                Puff p = puffs[i];
                if (p.Alive) continue;

                slot = (slot + 5) % 12;
                p.Alive = true;
                p.Age = age;
                p.X = Mathf.Lerp(min.x, max.x, (slot + Random.value) / 12f);
                p.Y = Mathf.Lerp(min.y, max.y, Random.Range(0.25f, 0.85f));
                p.Size = DustMath.Size(settings, progress) * Random.Range(0.85f, 1.15f);
                p.Alpha = DustMath.Alpha(settings, progress);
                p.Picture.sprite = sprites[Random.Range(0, sprites.Length)];
                p.Picture.flipX = Random.value < 0.5f;
                p.Picture.enabled = true;
                return;
            }
        }

        void Update()
        {
            if (puffs == null || (!building && !settling)) return;
            float dt = Time.deltaTime;

            if (settling)
            {
                settleTime += dt;
                if (settleTime >= settings.settleSeconds) { Clear(); return; }
                foreach (Puff p in puffs)
                {
                    if (p != null && p.Alive) Drift(p, settings.riseSpeed - settings.fallSpeed, dt);
                }
            }
            else
            {
                toSpawn = Mathf.Min(toSpawn + BuildDustMath.Rate(settings, progress) * dt, 3f); // thin, thickest in the middle, thinner at the end
                for (; toSpawn >= 1f; toSpawn -= 1f) Spawn(0f);
                foreach (Puff p in puffs)
                {
                    if (p == null || !p.Alive) continue;
                    p.Age += dt / Mathf.Max(0.1f, settings.lifetime);
                    Drift(p, settings.riseSpeed, dt);
                    if (p.Age >= 1f)
                    {
                        p.Alive = false;
                        p.Picture.enabled = false;
                    }
                }
            }
            Draw();
        }

        // Up and a little to the right, like smoke from a chimney.
        void Drift(Puff p, float rise, float dt)
        {
            p.X = Mathf.Clamp(p.X + settings.driftSpeed * dt, min.x, max.x); // never out of the area of the building
            p.Y = Mathf.Clamp(p.Y + rise * dt, min.y, max.y);
        }

        void Draw()
        {
            float fade = settling ? DustMath.SettleFade(settleTime, settings.settleSeconds) : 1f;
            foreach (Puff p in puffs)
            {
                if (p == null || !p.Alive) continue;
                p.Picture.color = new Color(1f, 1f, 1f, p.Alpha * DustMath.LifeAlpha(p.Age) * fade);
                float scale = p.Size * DustMath.LifeScale(p.Age);
                p.Picture.transform.position = new Vector3(p.X, p.Y, 0f);
                p.Picture.transform.localScale = new Vector3(scale, scale, 1f);
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                if (p.X < min.x - 0.001f || p.X > max.x + 0.001f || p.Y < min.y - 0.001f || p.Y > max.y + 0.001f) DevOutside++;
#endif
            }
        }
    }
}
