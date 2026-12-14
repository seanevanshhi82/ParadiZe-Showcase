// Fear & Stress test setup (2026-12-13 Claude). ParadiZe > Testing > Add Fear & Stress Test Panel: adds a "Fear Test" object to the open
// scene with FearTestPanel (all fears, afflictions and remedies from Assets/-Data filled in) and a Confined Spaces fear zone box 6 m in
// front of the player. Undo removes both. Save the scene only if you want to keep them.
using ParadiZe.CameraSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ItsNotSoBad.EditorTools
{
    public static class FearTestSetup
    {
        [MenuItem("ParadiZe/Testing/Add Fear & Stress Test Panel")]
        public static void Add()
        {
            var existing = Object.FindAnyObjectByType<FearTestPanel>();
            if (existing != null) { Selection.activeObject = existing; Debug.Log("[Fear Test] Already in the scene - selected it."); return; }

            var root = new GameObject("Fear Test");
            Undo.RegisterCreatedObjectUndo(root, "Add Fear Test");
            var panel = root.AddComponent<FearTestPanel>();
            foreach (var g in AssetDatabase.FindAssets("t:FearDefinition")) panel.fears.Add(AssetDatabase.LoadAssetAtPath<FearDefinition>(AssetDatabase.GUIDToAssetPath(g)));
            foreach (var g in AssetDatabase.FindAssets("t:AfflictionDefinition")) panel.afflictions.Add(AssetDatabase.LoadAssetAtPath<AfflictionDefinition>(AssetDatabase.GUIDToAssetPath(g)));
            foreach (var g in AssetDatabase.FindAssets("t:RemedyDefinition")) panel.remedies.Add(AssetDatabase.LoadAssetAtPath<RemedyDefinition>(AssetDatabase.GUIDToAssetPath(g)));
            panel.fears.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName));

            var player = PlayerFocus.Player();
            var zone = GameObject.CreatePrimitive(PrimitiveType.Cube);
            zone.name = "Fear Zone (Confined Spaces)";
            zone.transform.SetParent(root.transform);
            var at = player != null ? player.transform : null;
            zone.transform.position = at != null ? at.position + at.forward * 6f + Vector3.up * 1.5f : Vector3.up * 1.5f;
            zone.transform.localScale = new Vector3(4f, 3f, 4f);
            zone.GetComponent<Collider>().isTrigger = true;
            var mr = zone.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var z = zone.AddComponent<FearTriggerZone>();
            z.kind = FearTrigger.ConfinedSpaces;

            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeObject = root;
            Debug.Log($"[Fear Test] Added: {panel.fears.Count} fears, {panel.afflictions.Count} afflictions, {panel.remedies.Count} remedies. Fear zone placed " + (player != null ? "6 m in front of " + player.name : "at the origin (no player found)") + ".");
        }
    }
}
