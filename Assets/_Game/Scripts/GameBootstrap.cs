using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Starts the game. If the scene was baked ("Tools/Bake Main Scene"), the "World" object already
    /// exists and nothing is built. If not, it builds the scene from code (fallback).
    /// In both cases it then starts the game session (save, beavers, trips) once the connection is checked.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] GameBalanceData balance;

        [Header("Pixel art (optional: colored shapes are used if empty)")]
        [SerializeField] Sprite treeSprite = null;
        [SerializeField] Sprite beaverSprite = null;

        [Header("Prepared for later, not used yet")]
        [SerializeField] Sprite treeSpriteB = null;

        /// <summary>The spare tree sprite (not drawn in the scene yet).</summary>
        public Sprite SpareTreeSprite => treeSpriteB;

        void Awake()
        {
            if (balance == null)
            {
                Debug.LogWarning("GameBootstrap: no balance asset assigned, using default numbers.");
                balance = ScriptableObject.CreateInstance<GameBalanceData>();
            }

            // Baked scene: everything is already in the scene, so build nothing.
            if (GameObject.Find(SceneBuilder.WorldName) == null)
                SceneBuilder.Build(balance, treeSprite, beaverSprite, Camera.main);

            var wallet = FindAnyObjectByType<WoodWallet>();
            if (wallet == null)
            {
                Debug.LogError("GameBootstrap: no WoodWallet in the scene, saving is off.");
                return;
            }

            TollDisplay.Clear(); // static, it can survive between Play sessions

            // The smooth art, before the session makes its own beavers.
            gameObject.AddComponent<SmoothArtSwapper>().Apply();
            var smoothWorld = gameObject.AddComponent<SmoothWorld>();
            smoothWorld.PathData = balance.mapPaths; // the trees of the forest keep clear of these paths
            smoothWorld.Build();
            gameObject.AddComponent<SmoothVillage>().Build();

            GameClock.Reset();
            GameClock.Clock.ForwardJumpMax = balance.trustedForwardJumpMaxSeconds;
            foreach (string problem in balance.TimeLimitProblems()) Debug.LogWarning("GameBalance: " + problem);

            // A save that cannot be used must not be written over: the player decides first.
            var warnings = new System.Collections.Generic.List<string>();
            SaveReadResult save = SaveFile.ReadState(SaveSystem.Folder, warnings);
            if (save.Status == SaveStatus.Newer)
                SaveProblemWindow.Show(transform, Texts.Get("save.newer"), null);
            else if (save.Status == SaveStatus.Unreadable)
                SaveProblemWindow.Show(transform, Texts.Get("save.unreadable"), () =>
                {
                    SaveFile.SetAside(SaveSystem.Folder);
                    Connect(wallet, null);
                });
            else Connect(wallet, save.Data);
        }

        // The game session starts only when a server has told the time. Until then the save is not touched.
        void Connect(WoodWallet wallet, SaveData saved)
        {
            // An older save has no clock: it knows at least when it was written.
            GameClock.Clock.Load(saved == null ? null : saved.clock ?? new ClockState { MaxSeenUtc = saved.lastSavedUtc });
            gameObject.AddComponent<TimeSync>().Init(balance, () => StartSession(wallet));
        }

        void StartSession(WoodWallet wallet)
        {
            gameObject.AddComponent<GameSession>().Init(balance, wallet);
        }
    }
}
