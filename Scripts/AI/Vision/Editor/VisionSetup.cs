#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ParadiZe.AI.Vision.EditorTools
{
    /// <summary> Menu: ParadiZe > AI > Vision. </summary>
    public static class VisionSetup
    {
        public const string TestScenePath = "Assets/-Scenes 1/Tests/Vision Cone Test.unity";
        public const string AssetFolder = "Assets/-Scripts/-AI/Vision/AI Assets";
        const string FranPath = "Assets/-   Hilton Head Island/-   Main/Fran.prefab";
        const string InfectedPath = "Assets/-Infected/-Stage 1/Female/Infected Nurse.prefab";

        // Menu removed 2026-11-19: Character Setup adds the Vision Cone now.
        public static void AddToSelected()
        {
            int added = 0;
            foreach (var go in Selection.gameObjects)
            {
                if (go.GetComponent<VisionCone>() != null) continue;
                var c = Undo.AddComponent<VisionCone>(go);
                c.WireLayers();
                added++;
            }
            Debug.Log($"[Vision] Added Vision Cone to {added} object(s).");
        }

        // Menu "ParadiZe/AI/Vision/Create Line Of Sight Decisions" removed 2026-11-19 (already run / covered by Character Setup); method kept.
        public static void CreateDecisions()
        {
            if (!AssetDatabase.IsValidFolder(AssetFolder))
                AssetDatabase.CreateFolder("Assets/-Scripts/-AI/Vision", "AI Assets");
            Make("LOS - Find Visible Target", LineOfSightDecision.Check.FindVisibleTarget);
            Make("LOS - Current Target Visible", LineOfSightDecision.Check.CurrentTargetVisible);
            Make("LOS - Current Target Lost", LineOfSightDecision.Check.CurrentTargetLost);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Vision] Line Of Sight decisions are in {AssetFolder}. Drop them into a Malbers AI State's transitions.");
        }

        static void Make(string name, LineOfSightDecision.Check check)
        {
            string path = $"{AssetFolder}/{name}.asset";
            if (AssetDatabase.LoadAssetAtPath<LineOfSightDecision>(path) != null) return;
            var d = ScriptableObject.CreateInstance<LineOfSightDecision>();
            d.check = check;
            d.Description = "Cone of vision with chest + ankle raycasts (crouching / crawling targets behind cover are not seen).";
            AssetDatabase.CreateAsset(d, path);
        }

        // Menu "ParadiZe/AI/Vision/Build Vision Test Scene" removed 2026-11-19 (already run / covered by Character Setup); method kept.
        public static void BuildTestSceneMenu()
        {
            string msg = BuildTestScene();
            Debug.Log("[Vision] " + msg);
        }

        /// <summary> Builds the test scene in a NEW additive scene, saves it and closes it (the open scene is not touched). </summary>
        public static string BuildTestScene()
        {
            if (EditorApplication.isPlaying) return "Stop Play mode first.";
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).path == TestScenePath) return "The test scene is open; close it first.";

            var active = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                Populate();
                Directory.CreateDirectory(Path.GetDirectoryName(TestScenePath));
                EditorSceneManager.SaveScene(scene, TestScenePath);
            }
            finally
            {
                if (active.IsValid()) SceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(scene, true);
            }
            return "Saved " + TestScenePath;
        }

        static void Populate()
        {
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            cam.transform.SetPositionAndRotation(new Vector3(9f, 7f, -4f), Quaternion.LookRotation(new Vector3(-9f, -6f, 9f)));
            var light = new GameObject("Directional Light", typeof(Light));
            light.GetComponent<Light>().type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            SetLayer(ground, "Ground");

            // cover: a car-height wall (1.2 m) the viewer can see over, but not past a crouched character,
            // a tall wall (2.5 m) nobody sees through,.
            Box("Low Cover (1.2 m, car height)", new Vector3(0f, 0.6f, 4f), new Vector3(3f, 1.2f, 0.3f));
            Box("Tall Wall (2.5 m)", new Vector3(-5f, 1.25f, 4f), new Vector3(3f, 2.5f, 0.3f));

            var viewer = Spawn(InfectedPath, new Vector3(0f, 0f, 0f), Quaternion.identity, "Infected Viewer (Vision Cone)");
            if (viewer != null)
            {
                var vc = viewer.GetComponent<VisionCone>() ?? viewer.AddComponent<VisionCone>();
                vc.WireLayers();
                vc.DrawRays = true;
                vc.AssignToAI = VisionCone.AIAssign.Off;
            }
            Spawn(FranPath, new Vector3(0f, 0f, 5.5f), Quaternion.Euler(0f, 180f, 0f), "Fran");

            var readme = new GameObject("-- README: Vision Cone test (Claude 2026-11-19)");
            readme.transform.position = new Vector3(0f, 0f, -3f);
            foreach (var line in new[] {
                "Infected faces Fran across 1.2 m cover",
                "Fran standing behind it = seen (chest ray clears)",
                "Fran crouched or crawling behind it = NOT seen",
                "Tall wall (left) = never seen",
                "Scene view rays: green clear, yellow-red blocked" })
                new GameObject("- " + line).transform.SetParent(readme.transform, false);
        }

        static GameObject Spawn(string path, Vector3 pos, Quaternion rot, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[Vision] Missing prefab " + path); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.SetPositionAndRotation(pos, rot);
            return go;
        }

        static void Box(string name, Vector3 pos, Vector3 size)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = name;
            b.transform.position = pos;
            b.transform.localScale = size;
        }

        static void SetLayer(GameObject go, string layer)
        {
            int l = LayerMask.NameToLayer(layer);
            if (l >= 0) go.layer = l;
        }
    }
}
#endif
