// rev 2026-12-08b (Old Women weights, Hollow Hunger avatar)
// 2026-12-08 (Claude): adds Final IK feet grounding to character prefabs.
//   Tools > Final IK > Add Feet Grounding (3 test characters)
//   Tools > Final IK > Remove Feet Grounding (3 test characters)
//   Tools > Final IK > Add / Remove Feet Grounding (all characters): every Humanoid prefab in Hilton Head Island, Actors,
//     Hostile, Infected; bases before variants; skips models BROKEN in Logs/ModelSkeletonFit.txt
// NPCs with Malbers MAnimal -> FullBodyBipedIK + GrounderFBBIK; everyone else (Infected) -> BipedIK + GrounderBipedIK.
// Plus FinalIKGroundingBridge (fades grounding out on ladders / jumps / ragdoll / far away).
// Bones come from the Humanoid avatar, except the pelvis: Final IK gets the bone that both thighs AND the spine
// hang from, so models whose avatar maps "Hips" to a floor-level root still work. Avatars are NOT changed.
// Every prefab is backed up to _backups/finalik-grounding_2026-12-08/ first. Report: Logs/finalik_grounding_apply.txt
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using RootMotion;
using RootMotion.FinalIK;
using MalbersAnimations.Controller;

public static class FinalIKGroundingSetup
{
    // name of the prefab file + a folder fragment it must be under (files may get renamed by other tools, so we search)
    static readonly (string name, string folder)[] TestTargets =
    {
        ("Brick", "-  Hostile/-Bikers"),
        ("Ewon", "-Actors/- Male"),
        ("Infected Female", "-Infected/-Stage 1/Female"),
    };

    static readonly string[] GroundLayerNames = { "Ground", "Road" };
    const string BackupRoot = "_backups/finalik-grounding_2026-12-08";
    const string ReportPath = "Logs/finalik_grounding_apply.txt";

    [MenuItem("Tools/Final IK/Add Feet Grounding (3 test characters)")]
    static void AddTest() => Run(FindTargets(TestTargets), add: true);

    [MenuItem("Tools/Final IK/Remove Feet Grounding (3 test characters)")]
    static void RemoveTest() => Run(FindTargets(TestTargets), add: false);

    // ---------- all characters (Sean OK'd after the Brick/Ewon test, 2026-12-08) ----------
    static readonly string[] CharacterFolders = { "Assets/-   Hilton Head Island", "Assets/-Actors", "Assets/-  Hostile", "Assets/-Infected" };
    static HashSet<string> brokenModels = new HashSet<string>();

    [MenuItem("Tools/Final IK/Add Feet Grounding (all characters)")]
    static void AddAll() { LoadBrokenModels(); Run(FindAllCharacterPrefabs(), add: true); brokenModels.Clear(); }

    // One-shot (Claude can't click menus): if Logs/run_finalik_addall.flag exists, after the next compile refresh the
    // skeleton report and then run Add Feet Grounding (all characters). Deletes the flag first so it runs once.
    [InitializeOnLoadMethod]
    static void AutoAddAll()
    {
        const string flag = "Logs/run_finalik_addall.flag";
        if (!File.Exists(flag)) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            File.Delete(flag);
            ModelSkeletonFitCheck.Run(false);
            AddAll();
        };
    }

    [MenuItem("Tools/Final IK/Remove Feet Grounding (all characters)")]
    static void RemoveAll() => Run(FindAllCharacterPrefabs().AsEnumerable().Reverse().ToList(), add: false);

    // Every prefab in the character folders with a Humanoid Animator; base prefabs before their variants
    // (so a variant inherits the components instead of getting its own copy).
    static List<string> FindAllCharacterPrefabs()
    {
        var list = new List<(string path, int depth)>();
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", CharacterFolders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!go) continue;
            if (!go.GetComponentsInChildren<Animator>(true).Any(a => a.avatar != null && a.avatar.isHuman)) continue;
            list.Add((path, VariantDepth(go)));
        }
        return list.OrderBy(x => x.depth).ThenBy(x => x.path).Select(x => x.path).ToList();
    }

    static int VariantDepth(GameObject prefabRoot)
    {
        int d = 0;
        var cur = prefabRoot;
        while (cur != null && d < 10 && PrefabUtility.GetPrefabAssetType(cur) == PrefabAssetType.Variant)
        {
            cur = PrefabUtility.GetCorrespondingObjectFromSource(cur);
            d++;
        }
        return d;
    }

    // Models the skeleton check (Logs/ModelSkeletonFit.txt) lists as BROKEN: no IK on those, it would only make them worse.
    static void LoadBrokenModels()
    {
        brokenModels.Clear();
        const string rep = "Logs/ModelSkeletonFit.txt";
        if (!File.Exists(rep)) { Debug.LogWarning("[FinalIK Grounding] no skeleton report - run Tools > Models > Check Skeletons Fit Meshes first"); return; }
        bool inBroken = false;
        foreach (var line in File.ReadLines(rep))
        {
            if (line.StartsWith("=====")) { inBroken = line.Contains("BROKEN"); continue; }
            if (inBroken && line.StartsWith("Assets/")) { int i = line.IndexOf("  ["); brokenModels.Add(i > 0 ? line.Substring(0, i) : line.Trim()); }
        }
    }

    // Read-only: prints the bones each test prefab's IK uses, duplicate bone names, heights. -> Logs/finalik_grounding_diag.txt
    [MenuItem("Tools/Final IK/Diagnose Feet Grounding (3 test characters)")]
    static void Diagnose()
    {
        var sb = new StringBuilder($"Final IK grounding diagnose {System.DateTime.Now}\n");
        foreach (var path in FindTargets(TestTargets))
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                sb.AppendLine("== " + path);
                var all = root.GetComponentsInChildren<Transform>(true);
                string P(Transform t) => t == null ? "NULL" : $"{AnimationUtility.CalculateTransformPath(t, root.transform)}  y={t.position.y:0.000} lossyScale={t.lossyScale.x:0.###}";
                var anim = root.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.avatar != null && a.avatar.isHuman);
                sb.AppendLine($"  root lossyScale {root.transform.lossyScale}  animator on '{(anim ? anim.name : "none")}'  skinned meshes: {root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length}");
                if (anim != null)
                {
                    foreach (var hb in anim.avatar.humanDescription.human)
                    {
                        int n = all.Count(x => x.name == hb.boneName);
                        if (n != 1 || hb.humanName == "Hips" || hb.humanName.Contains("Leg") || hb.humanName.Contains("Foot") || hb.humanName.Contains("Spine") || hb.humanName == "Chest")
                            sb.AppendLine($"  avatar {hb.humanName,-14} -> '{hb.boneName}'  found {n}x  {(n > 0 ? P(all.First(x => x.name == hb.boneName)) : "")}");
                    }
                }
                foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var rb = smr.rootBone;
                    sb.AppendLine($"  SMR '{smr.name}' rootBone {(rb ? AnimationUtility.CalculateTransformPath(rb, root.transform) : "NULL")} bones {smr.bones.Length} nullBones {smr.bones.Count(b => b == null)}");
                }
                var fb = root.GetComponentInChildren<FullBodyBipedIK>(true);
                var bi = root.GetComponentInChildren<BipedIK>(true);
                BipedReferences r = fb ? fb.references : bi ? bi.references : null;
                if (r != null)
                {
                    sb.AppendLine($"  IK {(fb ? "FBBIK" : "BipedIK")}: root {P(r.root)}");
                    sb.AppendLine($"    pelvis {P(r.pelvis)}");
                    sb.AppendLine($"    L thigh {P(r.leftThigh)}\n    L calf {P(r.leftCalf)}\n    L foot {P(r.leftFoot)}");
                    sb.AppendLine($"    R thigh {P(r.rightThigh)}\n    R foot {P(r.rightFoot)}");
                    sb.AppendLine($"    L upperarm {P(r.leftUpperArm)}\n    head {P(r.head)}");
                    foreach (var s in r.spine) sb.AppendLine($"    spine {P(s)}");
                    if (fb) sb.AppendLine($"    rootNode {P(fb.solver.rootNode)}");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        File.WriteAllText("Logs/finalik_grounding_diag.txt", sb.ToString());
        Debug.Log("[FinalIK Grounding] diagnose written to Logs/finalik_grounding_diag.txt");
    }

    // For headless runs: Unity.exe -batchmode -projectPath ... -executeMethod FinalIKGroundingSetup.BatchAddTest -quit
    public static void BatchAddTest() { AddTest(); AssetDatabase.SaveAssets(); }

    static List<string> FindTargets((string name, string folder)[] targets)
    {
        var paths = new List<string>();
        foreach (var t in targets)
        {
            var hit = AssetDatabase.FindAssets("t:Prefab " + t.name)
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == t.name && p.Replace('\\', '/').Contains(t.folder));
            if (hit != null) paths.Add(hit);
            else Debug.LogWarning($"[FinalIK Grounding] prefab '{t.name}' under '{t.folder}' not found");
        }
        return paths;
    }

    static void Run(List<string> prefabPaths, bool add)
    {
        var log = new StringBuilder();
        log.AppendLine($"Final IK grounding {(add ? "ADD" : "REMOVE")}  {System.DateTime.Now}");
        log.AppendLine($"layers: {string.Join(" + ", GroundLayerNames)}");
        int ok = 0;
        try
        {
            for (int i = 0; i < prefabPaths.Count; i++)
            {
                string path = prefabPaths[i];
                EditorUtility.DisplayProgressBar("Final IK grounding", path, (float)i / prefabPaths.Count);
                try
                {
                    var root = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        string msg = add ? AddTo(root) : RemoveFrom(root);
                        if (msg.StartsWith("OK")) { Backup(path); PrefabUtility.SaveAsPrefabAsset(root, path); ok++; }
                        log.AppendLine($"{path}\n    {msg}");
                    }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
                catch (System.Exception e) { log.AppendLine($"ERROR    {path}\n    {e.Message}"); Debug.LogException(e); }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        log.AppendLine($"done: {ok}/{prefabPaths.Count} changed");
        Directory.CreateDirectory("Logs");
        File.AppendAllText(ReportPath, log + "\n");
        AssetDatabase.Refresh();
        Debug.Log($"[FinalIK Grounding] {(add ? "added to" : "removed from")} {ok}/{prefabPaths.Count} prefabs. Details: {ReportPath}\n{log}");
    }

    static void Backup(string assetPath)
    {
        foreach (var src in new[] { assetPath, assetPath + ".meta" })
        {
            string dst = Path.Combine(BackupRoot, src);
            if (File.Exists(dst)) continue; // keep the very first original
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(src, dst);
        }
    }

    // ---------- add ----------
    static string AddTo(GameObject root)
    {
        var animator = root.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.avatar != null && a.avatar.isHuman);
        if (animator == null) return "SKIP no Humanoid Animator";
        // nested character prefab inside another prefab (e.g. a group): it gets grounding in its own prefab
        var instRoot = PrefabUtility.GetNearestPrefabInstanceRoot(animator.gameObject);
        if (instRoot != null && instRoot != root)
        {
            var src = PrefabUtility.GetCorrespondingObjectFromSource(instRoot);
            if (src != null && PrefabUtility.GetPrefabAssetType(src) != PrefabAssetType.Model)
                return "SKIP nested character prefab (handled in its own prefab)";
        }
        string modelPath = AssetDatabase.GetAssetPath(animator.avatar);
        if (brokenModels.Contains(modelPath)) return "SKIP model's skeleton is BROKEN in Logs/ModelSkeletonFit.txt: " + modelPath;
        var go = animator.gameObject;
        if (go.GetComponent<Grounder>() || go.GetComponent<FullBodyBipedIK>() || go.GetComponent<BipedIK>())
            return "SKIP already has Final IK";

        if (!BuildReferences(animator, out var refs, out string note)) return "SKIP " + note;
        string err = "";
        if (BipedReferences.SetupError(refs, ref err)) return "SKIP bad bones: " + err;

        bool npc = root.GetComponentInChildren<MAnimal>(true) != null;
        float leg = Vector3.Distance(refs.leftThigh.position, refs.leftCalf.position) + Vector3.Distance(refs.leftCalf.position, refs.leftFoot.position);
        if (leg < 0.05f) leg = 0.85f;
        int layers = LayerMask.GetMask(GroundLayerNames);

        Grounder grounder;
        SolverManager ik;
        if (npc)
        {
            var fb = go.AddComponent<FullBodyBipedIK>();
            fb.SetReferences(refs, null);
            err = "";
            if (fb.ReferencesError(ref err)) { Object.DestroyImmediate(fb); return "SKIP FBBIK: " + err; }
            var g = go.AddComponent<GrounderFBBIK>();
            g.ik = fb;
            g.solver.quality = Grounding.Quality.Best;
            grounder = g; ik = fb;
        }
        else
        {
            var b = go.AddComponent<BipedIK>();
            b.references = refs;
            b.InitiateBipedIK();
            b.SetToDefaults();
            var g = go.AddComponent<GrounderBipedIK>();
            g.ik = b;
            g.solver.quality = Grounding.Quality.Simple;
            grounder = g; ik = b;
        }
        grounder.solver.layers = layers;
        grounder.solver.maxStep = Mathf.Clamp(leg * 0.6f, 0.2f, 1.5f);
        grounder.solver.footRadius = Mathf.Clamp(leg * 0.17f, 0.05f, 0.4f);

        var bridge = go.AddComponent<FinalIKGroundingBridge>();
        bridge.grounder = grounder;
        bridge.ik = ik;
        bridge.animator = animator;
        bridge.animal = root.GetComponentInChildren<MAnimal>(true);

        return $"OK {(npc ? "FBBIK+GrounderFBBIK" : "BipedIK+GrounderBipedIK")} on '{go.name}', leg {leg:0.00} m, maxStep {grounder.solver.maxStep:0.00}" + (note.Length > 0 ? " | " + note : "");
    }

    // Humanoid bones by name from the avatar (works in prefab edit scenes, unlike Animator.GetBoneTransform).
    static bool BuildReferences(Animator animator, out BipedReferences r, out string note)
    {
        note = "";
        r = new BipedReferences();
        var all = animator.GetComponentsInChildren<Transform>(true);
        var map = new Dictionary<string, Transform>();
        foreach (var hb in animator.avatar.humanDescription.human)
        {
            var t = all.FirstOrDefault(x => x.name == hb.boneName);
            if (t != null) map[hb.humanName] = t;
        }
        Transform B(string n) => map.TryGetValue(n, out var t) ? t : null;

        r.root = animator.transform;
        r.leftThigh = B("LeftUpperLeg"); r.leftCalf = B("LeftLowerLeg"); r.leftFoot = B("LeftFoot");
        r.rightThigh = B("RightUpperLeg"); r.rightCalf = B("RightLowerLeg"); r.rightFoot = B("RightFoot");
        r.leftUpperArm = B("LeftUpperArm"); r.leftForearm = B("LeftLowerArm"); r.leftHand = B("LeftHand");
        r.rightUpperArm = B("RightUpperArm"); r.rightForearm = B("RightLowerArm"); r.rightHand = B("RightHand");
        r.head = B("Head");
        r.eyes = new Transform[0];

        var spine = new List<Transform>();
        foreach (var n in new[] { "Spine", "Chest" }) { var t = B(n); if (t != null && !spine.Contains(t)) spine.Add(t); }
        var neck = B("Neck");
        if (neck != null && r.leftUpperArm != null && !r.leftUpperArm.IsChildOf(neck)) spine.Add(neck);
        r.spine = spine.ToArray();

        if (r.leftThigh == null || r.rightThigh == null || r.leftFoot == null || r.rightFoot == null || spine.Count == 0)
        { note = "missing leg/spine bones in avatar"; return false; }

        // real pelvis = deepest bone that both thighs and the spine hang from
        var pelvis = CommonAncestor(CommonAncestor(r.leftThigh, r.rightThigh), spine[0]);
        var mappedHips = B("Hips");
        if (pelvis == null || pelvis == animator.transform) pelvis = mappedHips;
        if (pelvis == null) { note = "no pelvis"; return false; }
        if (mappedHips != null && pelvis != mappedHips) note = $"avatar Hips='{mappedHips.name}' but used pelvis '{pelvis.name}' (avatar Hips mapping looks wrong)";
        r.pelvis = pelvis;
        return true;
    }

    static Transform CommonAncestor(Transform a, Transform b)
    {
        if (a == null || b == null) return null;
        for (var p = a; p != null; p = p.parent)   // a itself counts (Mixamo: Hips is parent of thighs AND spine)
            if (b.IsChildOf(p)) return p;
        return null;
    }

    // ---------- remove ----------
    static string RemoveFrom(GameObject root)
    {
        var bridge = root.GetComponentInChildren<FinalIKGroundingBridge>(true);
        if (bridge == null) return "SKIP no grounding added by this tool";
        if (PrefabUtility.IsPartOfPrefabInstance(bridge)) return "SKIP inherited from its base prefab (removed there)";
        var go = bridge.gameObject;
        Object.DestroyImmediate(bridge, true);
        foreach (var g in go.GetComponents<Grounder>()) Object.DestroyImmediate(g, true);
        foreach (var c in go.GetComponents<FullBodyBipedIK>()) Object.DestroyImmediate(c, true);
        foreach (var c in go.GetComponents<BipedIK>()) Object.DestroyImmediate(c, true);
        return "OK removed";
    }
}
