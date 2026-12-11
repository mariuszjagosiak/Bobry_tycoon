using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// Starts the game. If the scene was baked ("Tools/Bake Main Scene"), the "World" object already
    /// exists and nothing is built. If not, it builds the scene from code (fallback).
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
            // Baked scene: everything is already in the scene, so build nothing.
            if (GameObject.Find(SceneBuilder.WorldName) != null) return;

            if (balance == null)
            {
                Debug.LogWarning("GameBootstrap: no balance asset assigned, using default numbers.");
                balance = ScriptableObject.CreateInstance<GameBalanceData>();
            }

            SceneBuilder.Build(balance, treeSprite, beaverSprite, Camera.main);
        }
    }
}
