using UnityEngine;

namespace BeaverTown
{
    /// <summary>The smooth beaver sprites, cut from the sheets in Resources when first needed.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SmoothBeaverArt
    {
        const string Folder = "Art/Smooth/";
        const int Threshold = 128; // a pixel is visible from half opacity on

        static readonly string[] Files = { "beaver_side", "beaver_front", "beaver_back" }; // order of BeaverSheet
        static Sprite[][] sprites;
        static float[] heads;
        static Sprite[][] carry; // null until loaded, empty if missing
        static bool failed;

        /// <summary>False if a picture is missing: the old beaver stays then.</summary>
        public static bool TryLoad()
        {
            if (sprites != null && sprites[0][0] != null) return true;
            if (failed) return false;

            var loaded = new Sprite[Files.Length][];
            var tops = new float[Files.Length];
            for (int s = 0; s < Files.Length; s++)
            {
                var texture = Resources.Load<Texture2D>(Folder + Files[s]);
                if (texture == null || !texture.isReadable) return Fail(Files[s] + " is missing or not readable");
                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;

                Color32[] pixels = texture.GetPixels32();
                var alpha = new byte[pixels.Length];
                for (int i = 0; i < pixels.Length; i++) alpha[i] = pixels[i].a;

                SheetCell stand = SpriteSheetMath.Cell(texture.width, texture.height, SpriteSheetMath.StandCell, SpriteSheetMath.BeaverCells);
                if (!SpriteSheetMath.TryMeasure(alpha, texture.width, stand, Threshold, out int feet, out int standTop))
                    return Fail(Files[s] + " has an empty standing pose");
                float ppu = SpriteSheetMath.PixelsPerUnitFor(feet, standTop, SpriteSheetMath.BeaverHeight);

                loaded[s] = new Sprite[SpriteSheetMath.BeaverCells];
                for (int c = 0; c < SpriteSheetMath.BeaverCells; c++)
                {
                    SheetCell cell = SpriteSheetMath.Cell(texture.width, texture.height, c, SpriteSheetMath.BeaverCells);
                    loaded[s][c] = Sprite.Create(texture, new Rect(cell.X, cell.Y, cell.Width, cell.Height),
                        new Vector2(0.5f, SpriteSheetMath.PivotY(feet, cell.Height)), ppu, 0, SpriteMeshType.FullRect);
                    if (SpriteSheetMath.TryMeasure(alpha, texture.width, cell, Threshold, out _, out int top))
                        tops[s] = Mathf.Max(tops[s], (top - feet) / ppu);
                }
            }
            sprites = loaded;
            heads = tops;
            return true;
        }

        static bool Fail(string reason)
        {
            failed = true;
            Debug.LogWarning("Smooth art: " + reason + ", the old beaver is used.");
            return false;
        }

        public static Sprite Get(BeaverSheet sheet, int cell) => sprites[(int)sheet][cell];

        /// <summary>A frame of the walk with logs, or null if those pictures are missing.</summary>
        public static Sprite Carry(BeaverSheet sheet, int cell)
        {
            if (carry == null || (carry.Length > 0 && carry[0][0] == null)) LoadCarry();
            return carry.Length > 0 ? carry[(int)sheet][cell] : null;
        }

        // Three cells a sheet, all cut to one box. The beaver is as tall as without logs, the logs may stick out.
        static void LoadCarry()
        {
            carry = new Sprite[0][];
            var loaded = new Sprite[Files.Length][];
            for (int s = 0; s < Files.Length; s++)
            {
                Texture2D texture = SmoothSprites.Load(Files[s].Replace("beaver_", "beaver_carry_"));
                byte[] alpha = SmoothSprites.Alpha(texture);
                if (alpha == null) return;
                int cell = texture.width / BeaverFrames.CarryCells;
                var middle = new SheetCell { X = cell, Y = 0, Width = cell, Height = texture.height };
                if (!SpriteSheetMath.TryMeasure(alpha, texture.width, middle, Threshold, out int feet, out int top)) return;
                if (!SpriteCuts.TryCommonBox(alpha, texture.width, texture.height, BeaverFrames.CarryCells, 40, out PixelBox box)) return;

                float ppu = SpriteSheetMath.PixelsPerUnitFor(feet, top, SpriteSheetMath.BeaverHeight);
                // The middle of the cell stays the middle of the beaver, the feet stay on the ground.
                var pivot = new Vector2((cell * 0.5f - box.X) / box.Width, (float)(feet - box.Y) / box.Height);
                loaded[s] = new Sprite[BeaverFrames.CarryCells];
                for (int c = 0; c < BeaverFrames.CarryCells; c++)
                    loaded[s][c] = SmoothSprites.Cut(texture, new Rect(c * cell + box.X, box.Y, box.Width, box.Height), pivot, ppu);
            }
            carry = loaded;
        }

        /// <summary>The highest point of any pose of this sheet, above the feet.</summary>
        public static float Head(BeaverSheet sheet) => heads[(int)sheet];
    }

    /// <summary>
    /// Animates one smooth beaver picture (on the object with its SpriteRenderer). Play() tells what it does
    /// and which way; BeaverFrames picks the picture.
    /// </summary>
    public class BeaverSpriteAnimator : MonoBehaviour
    {
        SpriteRenderer picture;
        BeaverState state = BeaverState.Idle;
        Vector2 facing;
        Vector3 basePosition;
        float time;
        BeaverSheet sheet = BeaverSheet.Front;
        int shownCell = -1;

        /// <summary>The axe comes down (the picture of the hit appears while the beaver is visible).</summary>
        public event System.Action AxeHit;

        /// <summary>Top of the beaver in world units above its feet (for a text over its head).</summary>
        public float HeadHeight => SmoothBeaverArt.Head(sheet);

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        // What the development checks look at.
        public bool DevVisible => picture != null && picture.enabled && picture.sprite != null;
        public Sprite DevSprite => picture.sprite;
        public BeaverState DevState => state;
        public int DevDirection => (int)sheet * 2 + (picture.flipX ? 1 : 0);
        public float DevLift => picture.transform.localPosition.y - basePosition.y;
#endif

        /// <summary>Takes over the picture of this object. Null if there are no smooth pictures.</summary>
        public static BeaverSpriteAnimator Attach(SpriteRenderer renderer)
        {
            if (renderer == null || !SmoothBeaverArt.TryLoad()) return null;
            var animator = renderer.gameObject.AddComponent<BeaverSpriteAnimator>();
            animator.picture = renderer;
            animator.basePosition = renderer.transform.localPosition;
            renderer.color = Color.white;
            animator.Show();
            return animator;
        }

        /// <summary>A new beaver picture as a child, or null if there are no smooth pictures.</summary>
        public static BeaverSpriteAnimator Create(Transform parent, int sortingOrder)
        {
            if (!SmoothBeaverArt.TryLoad()) return null;
            return Attach(ShapeFactory.Create("BeaverSprite", parent, SmoothBeaverArt.Get(BeaverSheet.Front, SpriteSheetMath.StandCell),
                Color.white, Vector2.zero, Vector2.one, sortingOrder));
        }

        public void Play(BeaverState newState, Vector2 direction)
        {
            if (newState != state) time = 0f;
            state = newState;
            facing = direction;
            Show();
        }

        void Update()
        {
            time += Time.deltaTime;
            Show();
        }

        void Show()
        {
            WorldConfig config = SmoothWorld.Instance != null ? SmoothWorld.Instance.Config : null;
            float lift = config != null && config.carryBob ? config.carryLift : 0f;
            BeaverFrame frame = BeaverFrames.Choose(state, facing.x, facing.y, time, lift);
            sheet = frame.Sheet;
            bool logs = state == BeaverState.Carry || state == BeaverState.Hold;
            Sprite sprite = logs ? SmoothBeaverArt.Carry(frame.Sheet, frame.Cell) : null;
            if (sprite == null)
            {
                // Without the carry pictures: the standing beaver with logs, bobbing.
                if (logs)
                {
                    if (state == BeaverState.Carry) frame = BeaverFrames.Choose(state, facing.x, facing.y, time, BeaverFrames.CarryLift);
                    frame.Cell = BeaverFrames.LogsCell;
                }
                sprite = SmoothBeaverArt.Get(frame.Sheet, frame.Cell);
            }
            picture.sprite = sprite;
            picture.flipX = frame.FlipX;
            picture.transform.localPosition = basePosition + new Vector3(0f, frame.Lift, 0f);

            bool hit = state == BeaverState.Chop && frame.Cell != shownCell && frame.Cell == BeaverFrames.HitCell && picture.enabled;
            shownCell = frame.Cell;
            if (hit) AxeHit?.Invoke();
        }
    }
}
