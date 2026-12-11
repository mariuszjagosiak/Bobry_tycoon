using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeaverTown.EditorTools
{
    /// <summary>
    /// Menu command "Tools/Bake Main Scene": builds the game objects of the first scene as normal
    /// objects in Main.unity, so they can be moved with the mouse in the Scene view.
    /// Safe to click again: the old "World" is deleted first.
    /// </summary>
    public static class BakeMainScene
    {
        const string ScenePath = "Assets/_Game/Scenes/Main.unity";
        const string BalancePath = "Assets/_Game/Data/GameBalance.asset";
        const string TreeSpritePath = "Assets/_Game/Art/tree_oak_big_a.png";
        const string BeaverSpritePath = "Assets/_Game/Art/beaver_south.png";

        [MenuItem("Tools/Bake Main Scene")]
        public static void Bake()
        {
            try
            {
                BakeInternal();
                Debug.Log("Main scene baked.");
            }
            catch (Exception e)
            {
                Debug.LogError("Bake Main Scene failed: " + e.Message);
            }
        }

        static void BakeInternal()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode first.");

            Scene scene = OpenMainScene();

            // Load the assets the scene needs.
            var balance = AssetDatabase.LoadAssetAtPath<GameBalanceData>(BalancePath);
            if (balance == null) throw new InvalidOperationException("Balance asset not found: " + BalancePath);
            var treeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(TreeSpritePath);
            if (treeSprite == null) throw new InvalidOperationException("Tree sprite not found (check its import settings): " + TreeSpritePath);
            var beaverSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BeaverSpritePath);
            if (beaverSprite == null) throw new InvalidOperationException("Beaver sprite not found (check its import settings): " + BeaverSpritePath);

            Camera camera = FindCamera(scene);
            if (camera == null) throw new InvalidOperationException("No camera found in the Main scene.");

            // Delete the old "World" (all of them, if there are several), so clicking twice makes no duplicates.
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == SceneBuilder.WorldName) Undo.DestroyObjectImmediate(root);
            }

            GameObject world = SceneBuilder.Build(balance, treeSprite, beaverSprite, camera);
            Undo.RegisterCreatedObjectUndo(world, "Bake Main Scene");

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save the scene: " + ScenePath);

            Selection.activeGameObject = world;
        }

        static Scene OpenMainScene()
        {
            // Already open? Just make it the active scene.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene open = SceneManager.GetSceneAt(i);
                if (open.path == ScenePath && open.isLoaded)
                {
                    SceneManager.SetActiveScene(open);
                    return open;
                }
            }

            // Not open: ask to save changes in other scenes, then open Main.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                throw new InvalidOperationException("Cancelled by the user.");
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Could not open the scene: " + ScenePath);
            return scene;
        }

        static Camera FindCamera(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Camera cam = root.GetComponentInChildren<Camera>(true);
                if (cam != null) return cam;
            }
            return null;
        }
    }
}
