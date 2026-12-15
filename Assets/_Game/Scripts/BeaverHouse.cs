using UnityEngine;

namespace BeaverTown
{
    /// <summary>The house of the beavers: the door opens when a beaver goes in or out, smoke comes from the chimney.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class BeaverHouse : MonoBehaviour
    {
        const int HouseOrder = 2; // behind the tree (3)
        const int SmokeOrder = 5;

        class Puff
        {
            public SpriteRenderer Picture;
            public float Seconds;
            public bool Alive;
        }

        public static BeaverHouse Instance { get; private set; }

        readonly DoorState door = new DoorState();
        HouseSettings settings;
        SpriteRenderer picture;
        Sprite closed, open;
        Sprite[] smoke;
        Puff[] puffs;
        Vector3 chimney; // from the feet of the house
        float waiting = 1f;

        /// <summary>Where beavers leave and arrive (world position).</summary>
        public Vector3 DoorPosition { get; private set; }

        /// <summary>A beaver goes in or out now (nothing without the smooth house).</summary>
        public static void Pass()
        {
            if (Instance != null) Instance.door.Pass(Time.time, Instance.settings.doorSeconds);
        }

        /// <summary>Builds the house at its feet, this high. Null if a picture is missing.</summary>
        public static BeaverHouse Build(Transform parent, Vector3 feet, float height, HouseSettings houseSettings)
        {
            Texture2D shut = SmoothSprites.Load("house_closed");
            Texture2D ajar = SmoothSprites.Load("house_open");
            byte[] alpha = SmoothSprites.Alpha(shut);
            if (alpha == null || ajar == null) return null;
            if (!SpriteCuts.TryBox(alpha, shut.width, shut.height, 0, shut.width, 40, out PixelBox box)) return null;

            var go = new GameObject("SmoothHouse");
            go.transform.SetParent(parent, false);
            go.transform.position = feet;
            var house = go.AddComponent<BeaverHouse>();
            house.settings = houseSettings;

            // Both pictures have the same frame: the whole picture, with the foot of the house as pivot.
            float ppu = box.Height / Mathf.Max(0.1f, height);
            var whole = new Rect(0, 0, shut.width, shut.height);
            var pivot = new Vector2((box.X + box.Width * 0.5f) / shut.width, (float)box.Y / shut.height);
            house.closed = SmoothSprites.Cut(shut, whole, pivot, ppu);
            house.open = SmoothSprites.Cut(ajar, new Rect(0, 0, ajar.width, ajar.height), pivot, ppu);
            house.picture = ShapeFactory.Create("HousePicture", go.transform, house.closed, Color.white, Vector2.zero, Vector2.one, HouseOrder);

            house.chimney = new Vector3((houseSettings.chimneyX - pivot.x) * shut.width / ppu,
                                        (houseSettings.chimneyY - pivot.y) * shut.height / ppu, 0f);
            house.DoorPosition = feet + new Vector3((houseSettings.doorX - pivot.x) * shut.width / ppu, -0.1f, 0f);
            house.smoke = SmoothSprites.Row("smoke", 4);
            house.puffs = new Puff[Mathf.Max(0, houseSettings.maxSmoke)];
            Instance = house;
            return house;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (picture == null) return;
            Sprite wanted = door.IsOpen(Time.time) ? open : closed;
            if (picture.sprite != wanted) picture.sprite = wanted;

            if (smoke == null) return;
            int active = 0;
            foreach (Puff p in puffs)
            {
                if (p == null || !p.Alive) continue;
                p.Seconds += Time.deltaTime;
                if (p.Seconds >= settings.smokeSeconds)
                {
                    p.Alive = false;
                    p.Picture.enabled = false;
                    continue;
                }
                active++;
                Draw(p);
            }
            if (EffectsMath.SmokeDue(settings, ref waiting, Time.deltaTime, active)) Spawn();
        }

        void Spawn()
        {
            for (int i = 0; i < puffs.Length; i++)
            {
                if (puffs[i] == null)
                {
                    puffs[i] = new Puff
                    {
                        Picture = ShapeFactory.Create("Smoke", transform, smoke[0], Color.white, Vector2.zero, Vector2.one, SmokeOrder)
                    };
                }
                Puff p = puffs[i];
                if (p.Alive) continue;
                p.Alive = true;
                p.Seconds = 0f;
                p.Picture.enabled = true;
                Draw(p);
                return;
            }
        }

        void Draw(Puff p)
        {
            float age = p.Seconds / Mathf.Max(0.1f, settings.smokeSeconds);
            EffectsMath.SmokeOffset(settings, p.Seconds, out float x, out float y);
            float size = EffectsMath.SmokeSize(settings, age);
            p.Picture.sprite = smoke[EffectsMath.SmokeFrame(age, smoke.Length)];
            p.Picture.transform.localPosition = chimney + new Vector3(x, y, 0f);
            p.Picture.transform.localScale = new Vector3(size, size, 1f);
            p.Picture.color = new Color(1f, 1f, 1f, EffectsMath.SmokeAlpha(settings, age));
        }
    }
}
