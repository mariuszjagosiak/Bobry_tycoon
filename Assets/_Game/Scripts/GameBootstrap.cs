using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Starts the game. If the scene was baked ("Tools/Bake Main Scene"), the "World" object already
    /// exists and nothing is built. If not, it builds the scene from code (fallback).
    /// In both cases it starts the game session (save, offline progress) before the first chop.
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

            // Awake runs before every Start, so the save is loaded before the beaver starts chopping.
            gameObject.AddComponent<GameSession>().Init(balance, wallet);
        }
    }
}
