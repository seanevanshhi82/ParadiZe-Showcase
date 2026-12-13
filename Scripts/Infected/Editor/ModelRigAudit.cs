using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Read-only check of every character MODEL (FBX/OBJ/blend etc. that has a skinned mesh, not animation-only files).
// Looks for the problems that made Bigguy / Blister vanish:
//   - Humanoid avatar invalid
//   - mapped bones that no longer exist in the file
//   - Hips mapped to a floor-level root bone instead of the pelvis
//   - the stored skeleton snapshot out of date with the file (bones moved since the rig was set up)
//   - skinned mesh with zero bone weights / missing mesh
// Changes nothing. Report goes to the Console and to Logs/ModelRigAudit.txt.
public static class ModelRigAudit
{
    [MenuItem("Tools/Exposure Video/Audit All Character Models")]
    public static void Run() => Run(true);

    // one-time automatic run (Claude can't click menus): runs once after the next compile if Logs/run_model_audit.flag exists
    [InitializeOnLoadMethod]
    static void AutoRun()
    {
        if (!File.Exists("Logs/run_model_audit.flag")) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            File.Delete("Logs/run_model_audit.flag");
            Run(false);
        };
    }

    public static void Run(bool dialog)
    {
        var sb = new StringBuilder();
        int checkedCount = 0, problemCount = 0;
        var guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets" });
        for (int gi = 0; gi < guids.Length; gi++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[gi]);
            if (EditorUtility.DisplayCancelableProgressBar("Auditing models", path, gi / (float)guids.Length)) break;
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!imp || !model) continue;
            var smrs = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs.Length == 0) continue;                       // animation-only / static props: skip
            checkedCount++;

            var issues = new List<string>();
            var all = model.GetComponentsInChildren<Transform>(true);
            var byName = new Dictionary<string, Transform>();
            foreach (var t in all) if (!byName.ContainsKey(t.name)) byName[t.name] = t;

            foreach (var smr in smrs)
            {
                if (!smr.sharedMesh) { issues.Add($"skinned mesh '{smr.name}' has no mesh"); continue; }
                if (smr.sharedMesh.bindposeCount == 0 || smr.bones.Length == 0) issues.Add($"'{smr.name}' has no bones/weights (won't deform)");
                else if (smr.sharedMesh.bindposeCount != smr.bones.Length) issues.Add($"'{smr.name}' bone count {smr.bones.Length} vs mesh {smr.sharedMesh.bindposeCount}");
                if (smr.bones.Any(b => !b)) issues.Add($"'{smr.name}' has missing bone references");
            }

            if (imp.animationType == ModelImporterAnimationType.Human)
            {
                var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                if (imp.avatarSetup == ModelImporterAvatarSetup.CopyFromOther)
                {
                    if (!imp.sourceAvatar) issues.Add("Humanoid set to copy an avatar, but no source avatar");
                }
                else
                {
                    if (!avatar || !avatar.isValid || !avatar.isHuman) issues.Add("Humanoid avatar is INVALID");
                    var hd = imp.humanDescription;
                    var missing = hd.human.Where(h => !byName.ContainsKey(h.boneName)).Select(h => $"{h.humanName}->{h.boneName}").ToList();
                    if (missing.Count > 0) issues.Add("mapped bones not in file: " + string.Join(", ", missing));

                    var hips = hd.human.FirstOrDefault(h => h.humanName == "Hips");
                    if (hips.boneName != null && byName.TryGetValue(hips.boneName, out var hipT))
                    {
                        var legs = hd.human.Where(h => h.humanName == "LeftUpperLeg" || h.humanName == "RightUpperLeg")
                                           .Select(h => byName.TryGetValue(h.boneName, out var lt) ? lt : null).Where(t => t).ToList();
                        // a bone that sits between Hips and the legs means Hips was mapped too high up the chain
                        foreach (var leg in legs)
                        {
                            var p = leg.parent; int depth = 0;
                            while (p && p != hipT) { depth++; p = p.parent; }
                            if (p == hipT && depth >= 1)
                            {
                                var between = leg.parent.name;
                                if (between.ToLower().Contains("hip") || between.ToLower().Contains("pelvis"))
                                    issues.Add($"Hips mapped to '{hips.boneName}', but the real pelvis looks like '{between}' (legs hang under it)");
                                break;
                            }
                        }
                        if (hipT.position.y < 0.05f * model.GetComponentsInChildren<Renderer>(true).Select(r => r.bounds.size.y).DefaultIfEmpty(1).Max())
                            issues.Add($"Hips mapped to '{hips.boneName}', which sits at floor level (should be the pelvis)");
                    }

                    // stored skeleton snapshot vs the file's actual rest pose (human bones only)
                    var snap = hd.skeleton.GroupBy(s => s.name).ToDictionary(g => g.Key, g => g.First());
                    var drift = new List<string>();
                    foreach (var h in hd.human)
                    {
                        if (!byName.TryGetValue(h.boneName, out var t) || !snap.TryGetValue(h.boneName, out var s)) continue;
                        float d = Vector3.Distance(s.position, t.localPosition) * t.parent.lossyScale.x;
                        float ang = Quaternion.Angle(s.rotation, t.localRotation);
                        if (d > 0.02f || (ang > 15f && !h.humanName.Contains("Arm") && !h.humanName.Contains("Leg") && !h.humanName.Contains("Hand") && !h.humanName.Contains("Foot")))
                            drift.Add($"{h.boneName} ({d * 100f:0} cm)");
                    }
                    if (drift.Count > 0) issues.Add("rig snapshot out of date with the file (model re-saved after rigging?): " + string.Join(", ", drift.Take(8)) + (drift.Count > 8 ? $" +{drift.Count - 8} more" : ""));
                }
            }

            string rig = imp.animationType.ToString();
            if (issues.Count > 0)
            {
                problemCount++;
                sb.AppendLine($"PROBLEM  {path}  [{rig}]");
                foreach (var i in issues) sb.AppendLine("   - " + i);
            }
            else sb.AppendLine($"ok       {path}  [{rig}]");
        }
        EditorUtility.ClearProgressBar();
        var head = $"Model rig audit: {checkedCount} character models checked, {problemCount} with problems\n\n";
        var report = head + string.Join("\n", sb.ToString().Split('\n').OrderBy(l => l.StartsWith("ok") ? 1 : 0));
        File.WriteAllText("Logs/ModelRigAudit.txt", head + sb);
        Debug.Log("[Exposure Video] " + head + sb);
        if (dialog) EditorUtility.DisplayDialog("Model rig audit", head + "Full report: Logs/ModelRigAudit.txt (and the Console).", "OK");
    }
}
