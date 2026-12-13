using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Model scale clean-up (2026-12-08). Plan: Logs/model_scale_plan.txt. Backups: _backups/model-scale_2026-12-08/.
// Everything is found by GUID so renames don't break it.
public static class ModelScaleFix
{

    // (Part A - Rustbound Arsenal fix - ran 2026-12-08 and was removed; copy in _backups/model-scale_2026-12-08/tools/)

    // ---------------------------------------------------------------- Character height report (read-only)
    // Sean's defaults at scale 1: women 1.65-1.70 m (5'5"-5'7"), men 1.78-1.83 m (5'10"-6'0"), children 0.91-1.22 m (3'-4').
    // Stage 2 and Stage 3 infected are exempt.
    [MenuItem("Tools/Model Scale/Character Height Report (read-only)")]
    public static void HeightReport()
    {
        // FBX used by Stage 2 / Stage 3 prefabs -> exempt
        var exempt = new HashSet<string>();
        foreach (var folder in new[] { "Assets/-Infected/-Stage 2", "Assets/-Infected/-Stage 3" })
            if (AssetDatabase.IsValidFolder(folder))
                foreach (var pg in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
                    foreach (var dep in AssetDatabase.GetDependencies(AssetDatabase.GUIDToAssetPath(pg), true))
                        if (dep.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) exempt.Add(dep);

        string[] skip = { "Assets/-Animations", "Assets/Malbers", "Assets/Plugins", "Assets/-ANIMALS", "/Animation/" };
        var rows = new List<(string path, float h, string note)>();
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (skip.Any(s => path.Contains(s))) continue;
                if (!(AssetImporter.GetAtPath(path) is ModelImporter imp) || imp.animationType != ModelImporterAnimationType.Human) continue;
                if (i % 20 == 0 && EditorUtility.DisplayCancelableProgressBar("Character heights", path, (float)i / guids.Length)) break;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab || !prefab.GetComponentInChildren<SkinnedMeshRenderer>(true)) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                inst.transform.localScale = Vector3.one;
                var b = new Bounds(); bool any = false;
                foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!r.sharedMesh) continue;
                    var m = new Mesh(); r.BakeMesh(m, false); // baked = world size, relative to the renderer's position/rotation (its scale already removed)
                    var wb = TransformBounds(Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one), m.bounds);
                    Object.DestroyImmediate(m);
                    if (!any) { b = wb; any = true; } else b.Encapsulate(wb);
                }
                Object.DestroyImmediate(inst);
                if (!any) continue;
                string lower = path.ToLowerInvariant();
                bool child = lower.Contains("child") || lower.Contains("kid") || lower.Contains("little") || lower.Contains("boy") || lower.Contains("girl");
                float h = b.size.y;
                string note;
                if (exempt.Contains(path)) note = "exempt (Stage 2/3)";
                else if (child) note = h >= 0.91f && h <= 1.22f ? "ok (child?)" : "CHILD? outside 3'-4'";
                else if (h >= 1.65f && h <= 1.70f) note = "ok (female range)";
                else if (h >= 1.78f && h <= 1.83f) note = "ok (male range)";
                else if (h > 1.70f && h < 1.78f) note = "between ranges";
                else note = h < 1.65f ? "TOO SHORT" : "TOO TALL";
                rows.Add((path, h, note));
            }
        }
        finally { EditorUtility.ClearProgressBar(); EditorSceneManager.ClosePreviewScene(scene); }

        var sb = new StringBuilder();
        sb.AppendLine($"Character heights at scale 1 (Humanoid models, rest pose).  {System.DateTime.Now}");
        sb.AppendLine("Targets: women 1.65-1.70 m (5'5\"-5'7\"), men 1.78-1.83 m (5'10\"-6'0\"), children 0.91-1.22 m (3'-4'). Stage 2/3 exempt.");
        sb.AppendLine("'child?' = guessed from the file path. Gender is not known to the tool: check female models against 1.65-1.70.\n");
        foreach (var r in rows.OrderBy(r => r.note.StartsWith("ok") || r.note.StartsWith("exempt")).ThenBy(r => r.path))
            sb.AppendLine($"{r.h,6:F2} m  {Feet(r.h),-7} {r.note,-22} {r.path}");
        File.WriteAllText("Logs/CharacterHeights.txt", sb.ToString());
        Debug.Log($"[Model Scale] height report: {rows.Count} models -> Logs/CharacterHeights.txt");
        EditorUtility.DisplayDialog("Character heights", $"{rows.Count} models measured.\nReport: Logs/CharacterHeights.txt", "OK");
    }

    static string Feet(float m) { int inches = Mathf.RoundToInt(m / 0.0254f); return $"{inches / 12}'{inches % 12}\""; }

    static Bounds TransformBounds(Matrix4x4 t, Bounds local)
    {
        var c = local.center; var e = local.extents;
        var wb = new Bounds(t.MultiplyPoint3x4(c), Vector3.zero);
        for (int i = 0; i < 8; i++)
            wb.Encapsulate(t.MultiplyPoint3x4(c + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
        return wb;
    }

}
