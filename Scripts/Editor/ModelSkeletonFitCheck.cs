// 2026-12-08 (Claude): read-only check "does each model's skeleton actually fit its mesh?"
// Found because Ewon.fbx (re-saved 12/8 05:49 with ~160 other FBX) has its whole skeleton near the floor while the
// mesh is full height -> the mesh tears apart as soon as it animates (with or without Final IK).
//
// Tools > Models > Check Skeletons Fit Meshes (character folders)
// Folders: Hilton Head Island, Actors, Hostile, Infected (Sean). Skipped as animation files: name@Clip.fbx (except
// @T-Pose), Animation/Animations folders (e.g. Infected/Animation), files without a skinned mesh, and files that carry
// a clip > 1 s such as Mixamo "with skin" downloads (listed at the end of the report).
// Test: in the BIND pose, every bone that moves vertices should sit right next to those vertices. A bone far from all
// of its vertices (Ewon: bones at the floor, body full height) swings the mesh around a pivot outside the body = tears.
// Mesh space only, so A-pose vs T-pose rest poses don't matter. Also: Humanoid avatar invalid / mapped bones missing.
// BROKEN = a bone more than 75% of the model's height away from its vertices (or bad avatar). WARN = 40-75%. (Calibrated 2026-12-08:
// good thick-bodied rigs score 15-40% because torso bones sit inside the body; the broken reduction swaps scored 200%+.)
// Report: Logs/ModelSkeletonFit.txt (BROKEN first, with file date so batch re-saves stand out). Changes nothing.
// Also runs once automatically after a compile if Logs/run_skeleton_fit.flag exists (Claude can't click menus).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class ModelSkeletonFitCheck
{
    const string Report = "Logs/ModelSkeletonFit.txt";
    const string Flag = "Logs/run_skeleton_fit.flag";
    // Sean 2026-12-08: only the character folders
    static readonly string[] Folders = { "Assets/-   Hilton Head Island", "Assets/-Actors", "Assets/-  Hostile", "Assets/-Infected" };

    [MenuItem("Tools/Models/Check Skeletons Fit Meshes (character folders)")]
    public static void RunMenu() => Run(true);

    [InitializeOnLoadMethod]
    static void AutoRun()
    {
        if (!File.Exists(Flag)) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            File.Delete(Flag);
            Run(false);
        };
    }

    static bool IsAnimationFile(string path)
    {
        string p = path.Replace('\\', '/');
        string lower = p.ToLowerInvariant();
        if (lower.Contains("/animation/") || lower.Contains("/animations/") || lower.Contains("/-animations/")) return true;
        string file = Path.GetFileNameWithoutExtension(p);
        int at = file.IndexOf('@');
        if (at >= 0)
        {
            string clip = file.Substring(at + 1).ToLowerInvariant().Replace("-", "").Replace("_", "").Replace(" ", "");
            if (!clip.StartsWith("tpose") && !clip.StartsWith("apose")) return true; // Mixamo "Name@Walking.fbx"
        }
        return false;
    }

    public static void Run(bool dialog)
    {
        var broken = new List<string>(); var warn = new List<string>(); var ok = new List<string>();
        int skippedAnim = 0, noSkin = 0;
        var skippedSkinnedAnim = new List<string>();
        var guids = AssetDatabase.FindAssets("t:Model", Folders);   // Infected/Animation is skipped as an animation folder
        try
        {
            for (int gi = 0; gi < guids.Length; gi++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[gi]);
                if (gi % 20 == 0 && EditorUtility.DisplayCancelableProgressBar("Checking skeletons fit meshes", path, gi / (float)guids.Length)) break;
                if (IsAnimationFile(path)) { skippedAnim++; continue; }
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!imp || !model) continue;
                var smrs = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.sharedMesh).ToArray();
                if (smrs.Length == 0) { noSkin++; continue; }
                // Mixamo "with skin" downloads etc: the file carries a real animation (> 1 s) -> animation file, skip.
                // (character T-pose files have no clip or a 1-2 frame one)
                var longClip = AssetDatabase.LoadAllAssetRepresentationsAtPath(path).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__")).FirstOrDefault(c => c.length > 1f);
                if (longClip != null) { skippedSkinnedAnim.Add($"{path}  (clip '{longClip.name}' {longClip.length:0.0} s)"); continue; }

                // Test: in the BIND pose, does every bone sit right next to the vertices it moves?
                // (Ewon: bones bound at the floor while the body is full height -> any rotation swings the limbs
                //  around a pivot on the floor = torn mesh.) Pure mesh space, so A-pose vs T-pose rest doesn't matter.
                float height = 0f, worst = 0f;   // worst = fraction of mesh height
                var worstBones = new List<(string, float)>();
                var issues = new List<string>();

                // Humanoid: bones ABOVE the mapped Hips (e.g. a floor-level 'Root') are never rotated by animation,
                // so vertices weighted to them can't tear -> ignore them (false alarm on Little Girl's Root).
                var aboveHips = new HashSet<Transform>();
                if (imp.animationType == ModelImporterAnimationType.Human)
                {
                    var hipsName = imp.humanDescription.human.FirstOrDefault(h => h.humanName == "Hips").boneName;
                    var hipsT = hipsName == null ? null : model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == hipsName);
                    for (var p = hipsT ? hipsT.parent : null; p != null; p = p.parent) aboveHips.Add(p);
                }

                foreach (var smr in smrs)
                {
                    var mesh = smr.sharedMesh; var bones = smr.bones; var bp = mesh.bindposes;
                    if (bp.Length == 0 || bones.Length == 0) continue;
                    if (bp.Length != bones.Length) { issues.Add($"'{smr.name}' bone count {bones.Length} vs mesh {bp.Length}"); continue; }
                    float h = mesh.bounds.size.y; if (h < 1e-5f) continue;
                    float toCm = 100f * Mathf.Abs(smr.transform.lossyScale.y);
                    height = Mathf.Max(height, h * toCm / 100f);
                    var verts = mesh.vertices;
                    var perVert = mesh.GetBonesPerVertex();
                    var weights = mesh.GetAllBoneWeights();
                    var bonePos = new Vector3[bp.Length];
                    for (int i = 0; i < bp.Length; i++) bonePos[i] = bp[i].inverse.GetColumn(3);
                    var nearest = new float[bp.Length];
                    for (int i = 0; i < nearest.Length; i++) nearest[i] = float.MaxValue;
                    int wi = 0;
                    for (int v = 0; v < perVert.Length && v < verts.Length; v++)
                    {
                        int n = perVert[v];
                        for (int k = 0; k < n; k++, wi++)
                        {
                            var w = weights[wi];
                            if (w.weight < 0.3f || w.boneIndex >= bp.Length) continue;
                            float d = (verts[v] - bonePos[w.boneIndex]).sqrMagnitude;
                            if (d < nearest[w.boneIndex]) nearest[w.boneIndex] = d;
                        }
                    }
                    for (int i = 0; i < nearest.Length; i++)
                    {
                        if (nearest[i] == float.MaxValue) continue;            // bone moves nothing much
                        if (bones[i] && aboveHips.Contains(bones[i])) continue; // not animated in a Humanoid
                        if (!bones[i]) { issues.Add($"'{smr.name}' weighted bone #{i} missing"); continue; }
                        float frac = Mathf.Sqrt(nearest[i]) / h;              // gap bone -> nearest vertex it moves
                        if (frac > worst) worst = frac;
                        if (frac > 0.40f) worstBones.Add((bones[i].name, Mathf.Sqrt(nearest[i]) * toCm));
                    }
                }
                if (height <= 0f) height = 1f;

                if (imp.animationType == ModelImporterAnimationType.Human && imp.avatarSetup != ModelImporterAvatarSetup.CopyFromOther)
                {
                    var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                    if (!avatar || !avatar.isValid || !avatar.isHuman) issues.Add("Humanoid avatar INVALID");
                    var names = new HashSet<string>(model.GetComponentsInChildren<Transform>(true).Select(t => t.name));
                    var missing = imp.humanDescription.human.Where(h => !names.Contains(h.boneName)).Select(h => h.humanName).ToList();
                    if (missing.Count > 0) issues.Add("avatar bones missing from file: " + string.Join(", ", missing));
                }

                string date = File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm");
                float pct = worst * 100f;
                string head = $"{path}  [{imp.animationType}, file {date}, height {height:0.00} m, worst bone {pct:0}% of height away from its vertices]";
                if (worstBones.Count > 0)
                    issues.Add("bones sit outside the body they move: " + string.Join(", ", worstBones.OrderByDescending(b => b.Item2).Take(6).Select(b => $"{b.Item1} {b.Item2:0} cm"))
                               + (worstBones.Count > 6 ? $" +{worstBones.Count - 6} more" : ""));
                string entry = head + string.Concat(issues.Select(x => "\n   - " + x));
                bool isBroken = pct > 75f || issues.Any(x => x.Contains("INVALID") || x.Contains("missing") || x.Contains("bone count"));
                if (isBroken) broken.Add(entry); else if (issues.Count > 0) warn.Add(entry); else ok.Add(path);
            }
        }
        finally { EditorUtility.ClearProgressBar(); }

        var sb = new StringBuilder();
        sb.AppendLine($"Skeleton-fits-mesh check {System.DateTime.Now}");
        sb.AppendLine($"{broken.Count + warn.Count + ok.Count} models checked: {broken.Count} BROKEN, {warn.Count} WARN, {ok.Count} ok   (skipped {skippedAnim} animation files by name/folder, {skippedSkinnedAnim.Count} animation files with a skin e.g. Mixamo downloads, {noSkin} without a skinned mesh)");
        var byDate = broken.Select(b => b.Split(new[] { "file " }, System.StringSplitOptions.None)[1].Substring(0, 16)).GroupBy(d => d).OrderByDescending(g => g.Count()).Take(5);
        sb.AppendLine("BROKEN by file date: " + string.Join(", ", byDate.Select(g => $"{g.Key} x{g.Count()}")));
        sb.AppendLine("\n===== BROKEN (mesh will tear / avatar unusable) =====");
        foreach (var b in broken) sb.AppendLine(b);
        sb.AppendLine("\n===== WARN (a bone 40-75% of height away from its vertices - check visually) =====");
        foreach (var w in warn) sb.AppendLine(w);
        sb.AppendLine("\n===== ok =====");
        foreach (var o in ok) sb.AppendLine(o);
        sb.AppendLine("\n===== skipped: animation files with a skin (has a clip > 1 s) - check none of these is a real character =====");
        foreach (var s in skippedSkinnedAnim) sb.AppendLine(s);
        Directory.CreateDirectory("Logs");
        File.WriteAllText(Report, sb.ToString());
        string summary = $"{broken.Count} BROKEN, {warn.Count} WARN, {ok.Count} ok. Report: {Report}";
        Debug.Log("[Skeleton fit] " + summary);
        if (dialog) EditorUtility.DisplayDialog("Skeleton fits mesh", summary, "OK");
    }
}
