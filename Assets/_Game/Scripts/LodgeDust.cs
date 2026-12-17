using UnityEngine;
using UnityEngine.UI;

namespace BeaverTown
{
    /// <summary>
    /// The dust over a chamber of the Great Lodge while it is built: the same puffs, pictures and curves as over a bridge on the map (DustSettings, dust.png),
    /// born inside the area of the building and rising slowly. The puffs are a pool: none is made or destroyed while the game runs.
    /// </summary>
    public class LodgeDust
    {
        class Puff
        {
            public Image picture;
            public bool alive;
            public int chamber;
            public float age, size, alpha, x, y, killAt = -1f, killAfter = 1f;
        }

        readonly DustSettings settings;
        readonly Sprite[] sprites;
        readonly Puff[] pool;
        readonly RectTransform parent;
        readonly float unit, settleSeconds;
        readonly ScreenBox[] areas = new ScreenBox[4];
        readonly float[] owed = new float[4];
        float now;
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        public int DevOutside; // puffs seen outside their area or the screen frame
#endif

        public LodgeDust(RectTransform parentRect, DustSettings dust, Sprite[] dustSprites, int maxPuffs, float canvasUnit, float settle)
        {
            parent = parentRect;
            settings = dust;
            sprites = dustSprites;
            pool = new Puff[Mathf.Max(1, maxPuffs)];
            unit = canvasUnit;
            settleSeconds = settle;
        }

        public int Active
        {
            get { int n = 0; foreach (Puff p in pool) if (p != null && p.alive) n++; return n; }
        }

        public void Clear()
        {
            foreach (Puff p in pool) if (p != null) { p.alive = false; p.picture.enabled = false; }
            for (int i = 0; i < owed.Length; i++) owed[i] = 0f;
        }

        /// <summary>The work goes on: new puffs inside the area, as many as the progress asks for.</summary>
        public void Emit(int chamber, ScreenBox area, float progress, float dt)
        {
            if (sprites == null || chamber < 0 || chamber >= areas.Length) return;
            areas[chamber] = area;
            owed[chamber] = Mathf.Min(owed[chamber] + LodgeDustMath.Rate(settings, progress) * dt, 3f);
            for (; owed[chamber] >= 1f; owed[chamber] -= 1f) Spawn(chamber, progress, 0f);
        }

        /// <summary>The building is finished: one thick cloud on its area, then all of it fades in settleSeconds.</summary>
        public void Burst(int chamber, ScreenBox area, int count)
        {
            if (sprites == null || chamber < 0 || chamber >= areas.Length) return;
            areas[chamber] = area;
            for (int i = 0; i < count; i++) Spawn(chamber, 1f, 0.2f);
            foreach (Puff p in pool)
                if (p != null && p.alive && p.chamber == chamber) { p.killAt = now; p.killAfter = settleSeconds; p.age = Mathf.Min(p.age, 0.4f); }
        }

        /// <summary>No more work on this chamber: its puffs fade out.</summary>
        public void Release(int chamber)
        {
            foreach (Puff p in pool)
                if (p != null && p.alive && p.chamber == chamber && p.killAt < 0f) { p.killAt = now; p.killAfter = settleSeconds; }
        }

        void Spawn(int chamber, float progress, float age)
        {
            ScreenBox a = areas[chamber];
            for (int i = 0; i < pool.Length; i++)
            {
                Puff p = pool[i];
                if (p == null)
                {
                    Image image = UiKit.MakePicture("Dust" + i, parent, sprites[0], new Vector2(10f, 10f), Vector2.zero);
                    image.raycastTarget = false;
                    p = pool[i] = new Puff { picture = image };
                }
                if (p.alive) continue;
                p.alive = true;
                p.chamber = chamber;
                p.age = age;
                p.killAt = -1f;
                p.x = a.X + Random.value * a.Width;
                p.y = a.Y + Random.Range(0.1f, 0.7f) * a.Height; // the lower part: it rises
                p.size = DustMath.Size(settings, progress) * Random.Range(0.85f, 1.15f) * unit;
                p.alpha = DustMath.Alpha(settings, progress);
                p.picture.sprite = sprites[Random.Range(0, sprites.Length)];
                p.picture.enabled = true;
                return;
            }
        }

        /// <summary>Every frame (real time).</summary>
        public void Tick(float dt)
        {
            now += dt;
            float life = Mathf.Max(0.1f, settings.lifetime);
            foreach (Puff p in pool)
            {
                if (p == null || !p.alive) continue;
                float fade = 1f;
                if (p.killAt >= 0f)
                {
                    fade = DustMath.SettleFade(now - p.killAt, p.killAfter);
                    if (fade <= 0f) { p.alive = false; p.picture.enabled = false; continue; }
                }
                else
                {
                    p.age += dt / life;
                    if (p.age >= 1f) { p.alive = false; p.picture.enabled = false; continue; }
                }
                ScreenBox a = areas[p.chamber];
                p.x = Mathf.Clamp(p.x + settings.driftSpeed * unit * dt, a.X, a.X + a.Width); // slowly up and a little to the right, but never out of the area
                p.y = Mathf.Clamp(p.y + settings.riseSpeed * unit * dt, a.Y, a.Y + a.Height);
                float age = p.killAt >= 0f ? Mathf.Min(p.age, 0.4f) : p.age;
                p.picture.color = new Color(1f, 1f, 1f, p.alpha * DustMath.LifeAlpha(age) * fade);
                float size = p.size * DustMath.LifeScale(age);
                p.picture.rectTransform.sizeDelta = new Vector2(size, size);
                p.picture.rectTransform.anchoredPosition = new Vector2(p.x, p.y);
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
                if (!LodgeDustMath.Inside(a, p.x, p.y) || Mathf.Abs(p.x) > LodgeScreen.Width * 0.5f || Mathf.Abs(p.y) > LodgeScreen.FrameHeight * 0.5f) DevOutside++;
#endif
            }
        }
    }
}
