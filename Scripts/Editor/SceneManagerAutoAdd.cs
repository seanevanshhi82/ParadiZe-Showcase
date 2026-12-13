// Scene Manager auto-add (2026-11-21 Claude, Sean's ask).
// Every NEW scene (File > New Scene, any template) gets the Scene Manager prefab
// (Assets/-Scripts/-Scene/Scene Manager.prefab: HUD > Squad Commands HUD > Player Squad Manager, Main Camera, Directional Light, Ground).
// The new scene's own default "Main Camera" / "Directional Light" are removed first so there are not two of each.
// Scenes made additively by editor tools (test scene builders) are skipped. Existing scenes are never touched.
// Menu: ParadiZe > Scene > Add Scene Manager To Open Scene (reusable, for older scenes).
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ParadiZe.EditorTools
{
    [InitializeOnLoad]
    public static class SceneManagerAutoAdd
    {
        public const string PrefabPath = "Assets/-Scripts/-Scene/Scene Manager.prefab";
        public const string RootName = "Scene Manager";
        // 2026-11-22 (Sean): squads + infected are per map, so they live in a plain (unpacked) "Map Setup" group in each scene,
        // made from this template: Squads > Player / Allied / Neutral / Hostile Squad Manager (+ folders), Horde Manager (Infected Groups, Infected), Prisoners.
        public const string MapSetupPath = "Assets/-Scripts/-Scene/Map Setup.prefab";
        public const string MapSetupName = "Map Setup";

        static SceneManagerAutoAdd()
        {
            EditorSceneManager.newSceneCreated -= OnNewScene;
            EditorSceneManager.newSceneCreated += OnNewScene;
            UnityEditor.SceneTemplate.SceneTemplateService.newSceneTemplateInstantiated -= OnTemplate;
            UnityEditor.SceneTemplate.SceneTemplateService.newSceneTemplateInstantiated += OnTemplate;
        }

        private static void OnNewScene(Scene scene, NewSceneSetup setup, NewSceneMode mode)
        {
            if (mode == NewSceneMode.Additive) return;
            Add(scene, true);
        }

        private static void OnTemplate(UnityEditor.SceneTemplate.SceneTemplateAsset t, Scene scene, SceneAsset asset, bool additive)
        {
            if (additive) return;
            Add(scene, true);
        }

        [MenuItem("ParadiZe/Scene/Add Scene Manager To Open Scene", priority = 1)]
        private static void AddMenu() => Debug.Log("[Scene Manager] " + Add(SceneManager.GetActiveScene(), false));

        /// <summary> Adds the Scene Manager prefab to the scene once. removeDefaults: drop the scene's plain default camera / light. </summary>
        public static string Add(Scene scene, bool removeDefaults)
        {
            if (!scene.IsValid() || Application.isPlaying) return "no scene";
            var roots = scene.GetRootGameObjects();
            if (roots.Any(r => r.name == RootName)) return scene.name + " already has a Scene Manager";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) return "missing " + PrefabPath;

            if (removeDefaults)
                foreach (var r in roots)
                    if (r.transform.childCount == 0 && !PrefabUtility.IsPartOfPrefabInstance(r) &&
                        ((r.name == "Main Camera" && r.GetComponent<Camera>() != null) || (r.name == "Directional Light" && r.GetComponent<Light>() != null)))
                        Object.DestroyImmediate(r);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            inst.transform.SetAsFirstSibling();
            var map = AssetDatabase.LoadAssetAtPath<GameObject>(MapSetupPath);
            if (map != null && !roots.Any(r => r.name == MapSetupName))
            {
                var mi = (GameObject)PrefabUtility.InstantiatePrefab(map, scene);
                PrefabUtility.UnpackPrefabInstance(mi, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);   // each map edits its own copy
                mi.name = MapSetupName; mi.transform.SetSiblingIndex(1);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            return "added to " + (string.IsNullOrEmpty(scene.name) ? "new scene" : scene.name) + " (save the scene to keep it)";
        }
    }
}
