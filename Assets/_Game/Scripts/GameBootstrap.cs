using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Starts the game. If the scene was baked ("Tools/Bake Main Scene"), the "World" object already
    /// exists and nothing is built. If not, it builds the scene from code (fallback).
    /// In both cases it starts the game session (save, beavers, trips) before the first frame.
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
            gameObject.AddComponent<SmoothWorld>().Build();
            gameObject.AddComponent<SmoothVillage>().Build();

            // A save that cannot be used must not be written over: the player decides first.
            var warnings = new System.Collections.Generic.List<string>();
            SaveReadResult save = SaveFile.ReadState(Application.persistentDataPath, warnings);
            if (save.Status == SaveStatus.Newer)
                SaveProblemWindow.Show(transform, Texts.Get("save.newer"), null);
            else if (save.Status == SaveStatus.Unreadable)
                SaveProblemWindow.Show(transform, Texts.Get("save.unreadable"), () =>
                {
                    SaveFile.SetAside(Application.persistentDataPath);
                    StartSession(wallet);
                });
            // Awake runs before every Start, so the save is loaded before the other scripts start.
            else StartSession(wallet);
        }

        void StartSession(WoodWallet wallet)
        {
            gameObject.AddComponent<GameSession>().Init(balance, wallet);
        }
    }
}
