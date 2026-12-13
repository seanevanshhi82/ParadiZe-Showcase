// ParadiZe - Infected ragdoll setup (Lois 2026-11-18). Setup tool: stays in the project, Sean runs it.
//   Tools > ParadiZe > Infected Ragdoll Setup ...                 (window)
//   Tools > ParadiZe > Add Ragdoll layer to weapon hit masks
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.Reactions;
using MalbersAnimations.Scriptables;
using MalbersAnimations.Weapons;
using ParadiZe.Combat;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.EditorTools
{
    public static class RagdollToolShared
    {
        public const string DefaultLayerName = "Ragdoll";
        public const string HealthStatGuid = "d6b3e636d59a6c547a2cad40b69f4432";   // Malbers StatID "Health"

        public static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        /// <summary>Find a layer by exact name, or create it in the first empty user slot (8..31).</summary>
        public static int EnsureLayer(string layerName, bool create, StringBuilder log)
        {
            int existing = LayerMask.NameToLayer(layerName);
            if (existing >= 0) { log?.AppendLine($"Layer '{layerName}' already exists in slot {existing}."); return existing; }
            if (!create) { log?.AppendLine($"Layer '{layerName}' does not exist."); return -1; }

            var tm = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset").FirstOrDefault();
            if (tm == null) { log?.AppendLine("ERROR: can't open ProjectSettings/TagManager.asset"); return -1; }
            var so = new SerializedObject(tm);
            var layers = so.FindProperty("layers");
            for (int i = 8; i < layers.arraySize && i < 32; i++)
            {
                var p = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(p.stringValue))
                {
                    p.stringValue = layerName;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssets();
                    log?.AppendLine($"Created layer '{layerName}' in slot {i}.");
                    return i;
                }
            }
            log?.AppendLine($"ERROR: no free layer slot for '{layerName}'.");
            return -1;
        }

        /// <summary>Turn collisions between 'layer' and every layer with one of these names off (both ways), saved to DynamicsManager.asset.</summary>
        public static void IgnoreCollisions(int layer, IEnumerable<string> names, StringBuilder log)
        {
            var dm = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset").FirstOrDefault();
            SerializedObject so = dm != null ? new SerializedObject(dm) : null;
            var matrix = so?.FindProperty("m_LayerCollisionMatrix");
            var set = new HashSet<string>(names.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()));
            var done = new List<string>();
            for (int i = 0; i < 32; i++)
            {
                string n = LayerMask.LayerToName(i);
                if (string.IsNullOrEmpty(n) || !set.Contains(n) || i == layer) continue;
                Physics.IgnoreLayerCollision(layer, i, true);
                if (matrix != null && matrix.isArray && matrix.arraySize >= 32)
                {
                    var a = matrix.GetArrayElementAtIndex(layer); a.uintValue &= ~(1u << i);
                    var b = matrix.GetArrayElementAtIndex(i); b.uintValue &= ~(1u << layer);
                }
                done.Add($"{n}({i})");
            }
            if (so != null) { so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); }
            log?.AppendLine(done.Count > 0
                ? $"Collision matrix: '{LayerMask.LayerToName(layer)}' no longer collides with {string.Join(", ", done)}."
                : "Collision matrix: no matching layers found to turn off.");
            if (matrix == null) log?.AppendLine("  (warning: couldn't find m_LayerCollisionMatrix - only the in-memory Physics setting changed; check Project Settings > Physics.)");
        }

        public static string MakeBackupFolder(string root, string prefix)
        {
            string dir = Path.Combine(root, $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss}");
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>Copy an asset (+ .meta) into the backup folder keeping its project-relative path.</summary>
        public static void Backup(string backupDir, string assetPath)
        {
            if (string.IsNullOrEmpty(backupDir)) return;
            string src = Path.Combine(ProjectRoot, assetPath);
            string dst = Path.Combine(backupDir, assetPath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (File.Exists(src)) File.Copy(src, dst, true);
            if (File.Exists(src + ".meta")) File.Copy(src + ".meta", dst + ".meta", true);
        }

        public static StatID FindHealthStat()
        {
            var path = AssetDatabase.GUIDToAssetPath(HealthStatGuid);
            var id = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<StatID>(path);
            if (id != null) return id;
            foreach (var g in AssetDatabase.FindAssets("t:StatID Health"))
            {
                var s = AssetDatabase.LoadAssetAtPath<StatID>(AssetDatabase.GUIDToAssetPath(g));
                if (s != null && s.name == "Health") return s;
            }
            return null;
        }

        /// <summary>Add (add=true) or remove a layer bit on a LayerMask or Malbers LayerReference property. Returns true if changed.</summary>
        public static bool EditMask(SerializedProperty p, int layer, bool add, List<string> changes, string label, string backupDir)
        {
            if (p == null) return false;
            int bit = 1 << layer;
            if (p.propertyType == SerializedPropertyType.LayerMask || p.propertyType == SerializedPropertyType.Integer)
                return EditInt(p, bit, add, changes, label);

            var useConst = p.FindPropertyRelative("UseConstant");
            var cv = p.FindPropertyRelative("ConstantValue");
            if (useConst != null && cv != null)
            {
                if (useConst.boolValue) return EditInt(cv, bit, add, changes, label);
                var v = p.FindPropertyRelative("Variable")?.objectReferenceValue as LayerVar;
                if (v == null) { changes.Add($"{label}: uses an empty LayerVar - skipped"); return false; }
                var vso = new SerializedObject(v);
                var vp = vso.FindProperty("value");
                if (EditInt(vp, bit, add, changes, $"{label} (LayerVar '{v.name}')"))
                {
                    Backup(backupDir, AssetDatabase.GetAssetPath((UnityEngine.Object)v));
                    vso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(v);
                    return false;   // asset changed, not the component
                }
            }
            return false;
        }

        static bool EditInt(SerializedProperty p, int bit, bool add, List<string> changes, string label)
        {
            int v = p.intValue;
            if (add)
            {
                if (v == 0) { changes.Add($"{label}: mask is Nothing - left alone"); return false; }
                if ((v & bit) != 0) return false;
                p.intValue = v | bit;
            }
            else
            {
                if ((v & bit) == 0) return false;
                p.intValue = v & ~bit;
            }
            changes.Add($"{label}: {(add ? "added" : "removed")} Ragdoll ({v} -> {p.intValue})");
            return true;
        }
    }

    // =====================================================================================================
    public class InfectedRagdollSetupWindow : EditorWindow
    {
        enum LeftoverMode { Leave, Deactivate, Delete }

        string layerName = RagdollToolShared.DefaultLayerName;
        bool createLayer = true;
        bool setMatrix = true;
        string matrixLayers = "Player, Enemy, CompanionAI, Infected, Neutral, Ally, Hostile, SquadMember, Animal, Corpse";

        bool useSelection = false;
        string folders = "Assets/-Infected/-Stage 1\nAssets/-Infected/-Stage 2\nAssets/-Infected/-Stage 3";
        string excludeContains = "/-Source/\n/Zombies/";

        float totalMass = 70f;
        float health = 100f;
        float headMult = 2f, torsoMult = 1f, armMult = 1f, legMult = 1f;
        bool rootToInfectedLayer = true;
        string infectedLayerName = "Infected";
        LeftoverMode leftoverDummy = LeftoverMode.Deactivate;
        bool deactivateHBHitboxes = false;
        bool rebuildExisting = false;
        bool backup = true;
        string backupRoot = "../_backups";
        Vector2 scroll, logScroll;
        string lastLog = "";

        [MenuItem("Tools/ParadiZe/Infected Ragdoll Setup...", priority = 300)]
        static void Open() => GetWindow<InfectedRagdollSetupWindow>("Infected Ragdoll");

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.HelpBox("Builds a Ragdoll-Wizard style ragdoll on each infected's real (animated) skeleton: kinematic rigidbodies + colliders + CharacterJoints on the Ragdoll layer, an MDamageable on every bone (Root = root MDamageable, head x2), Malbers Stats with Health on the root, and RagdollDeathSwitch (forwards Malbers damage to InfectedBehavior and goes ragdoll on death).", MessageType.Info);

            EditorGUILayout.LabelField("1. Layer", EditorStyles.boldLabel);
            layerName = EditorGUILayout.TextField("Ragdoll layer name", layerName);
            createLayer = EditorGUILayout.Toggle("Create if missing", createLayer);
            setMatrix = EditorGUILayout.Toggle("Turn off collisions with", setMatrix);
            using (new EditorGUI.DisabledScope(!setMatrix)) matrixLayers = EditorGUILayout.TextField(" ", matrixLayers);
            if (GUILayout.Button("Only do the layer + collision matrix")) RunLayerOnly();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("2. Which prefabs", EditorStyles.boldLabel);
            useSelection = EditorGUILayout.ToggleLeft("Use the prefabs selected in the Project window (instead of the folders)", useSelection);
            using (new EditorGUI.DisabledScope(useSelection))
            {
                EditorGUILayout.LabelField("Folders (one per line)");
                folders = EditorGUILayout.TextArea(folders, GUILayout.MinHeight(48));
                EditorGUILayout.LabelField("Skip paths containing (one per line)");
                excludeContains = EditorGUILayout.TextArea(excludeContains, GUILayout.MinHeight(32));
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("3. Ragdoll + damage", EditorStyles.boldLabel);
            totalMass = EditorGUILayout.FloatField("Total ragdoll mass (kg)", totalMass);
            health = EditorGUILayout.FloatField("Malbers Health (if new)", health);
            EditorGUILayout.LabelField("Damage multipliers per bone group");
            headMult = EditorGUILayout.FloatField("  Head", headMult);
            torsoMult = EditorGUILayout.FloatField("  Hips / Chest", torsoMult);
            armMult = EditorGUILayout.FloatField("  Arms", armMult);
            legMult = EditorGUILayout.FloatField("  Legs", legMult);
            rebuildExisting = EditorGUILayout.ToggleLeft("Rebuild colliders/joints on bones that already have a Rigidbody (otherwise keep them)", rebuildExisting);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("4. Clean-up on the infected", EditorStyles.boldLabel);
            rootToInfectedLayer = EditorGUILayout.ToggleLeft("Put root + body (objects on the root's layer) on the layer below", rootToInfectedLayer);
            using (new EditorGUI.DisabledScope(!rootToInfectedLayer)) infectedLayerName = EditorGUILayout.TextField("  Root layer", infectedLayerName);
            leftoverDummy = (LeftoverMode)EditorGUILayout.EnumPopup("Old '<name>-Ragdoll' dummy", leftoverDummy);
            deactivateHBHitboxes = EditorGUILayout.ToggleLeft("Deactivate old 'HB_' hitbox colliders (the new bone colliders replace them)", deactivateHBHitboxes);

            EditorGUILayout.Space();
            backup = EditorGUILayout.ToggleLeft("Back up every prefab/setting before saving", backup);
            using (new EditorGUI.DisabledScope(!backup)) backupRoot = EditorGUILayout.TextField("Backup root", backupRoot);

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Dry run (report only)", GUILayout.Height(28))) Run(true);
                if (GUILayout.Button("Set up ragdolls", GUILayout.Height(28))) Run(false);
            }
            EditorGUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(lastLog))
            {
                logScroll = EditorGUILayout.BeginScrollView(logScroll, GUILayout.MinHeight(160));
                EditorGUILayout.TextArea(lastLog);
                EditorGUILayout.EndScrollView();
            }
        }

        string NewBackupDir() => backup ? RagdollToolShared.MakeBackupFolder(backupRoot, "ragdoll") : null;

        void RunLayerOnly()
        {
            var log = new StringBuilder();
            string bdir = NewBackupDir();
            RagdollToolShared.Backup(bdir, "ProjectSettings/TagManager.asset");
            RagdollToolShared.Backup(bdir, "ProjectSettings/DynamicsManager.asset");
            int layer = RagdollToolShared.EnsureLayer(layerName, createLayer, log);
            if (layer >= 0 && setMatrix) RagdollToolShared.IgnoreCollisions(layer, matrixLayers.Split(','), log);
            if (bdir != null) log.AppendLine($"Backup: {bdir}");
            Finish(log);
        }

        List<string> CollectPrefabs(StringBuilder log)
        {
            var list = new List<string>();
            if (useSelection)
            {
                foreach (var o in Selection.objects)
                {
                    var p = AssetDatabase.GetAssetPath(o);
                    if (!string.IsNullOrEmpty(p) && p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) list.Add(p);
                    else if (!string.IsNullOrEmpty(p) && AssetDatabase.IsValidFolder(p))
                        list.AddRange(AssetDatabase.FindAssets("t:Prefab", new[] { p }).Select(AssetDatabase.GUIDToAssetPath));
                    else log.AppendLine($"Skipped selection '{o.name}' (not a prefab asset - select prefabs in the Project window).");
                }
            }
            else
            {
                var dirs = folders.Split('\n').Select(s => s.Trim().TrimEnd('/')).Where(s => s.Length > 0 && AssetDatabase.IsValidFolder(s)).ToArray();
                foreach (var bad in folders.Split('\n').Select(s => s.Trim().TrimEnd('/')).Where(s => s.Length > 0 && !AssetDatabase.IsValidFolder(s)))
                    log.AppendLine($"Folder not found: {bad}");
                if (dirs.Length > 0) list.AddRange(AssetDatabase.FindAssets("t:Prefab", dirs).Select(AssetDatabase.GUIDToAssetPath));
                var ex = excludeContains.Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
                list = list.Where(p => !ex.Any(e => p.IndexOf(e, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            }
            return list.Distinct().OrderBy(p => p).ToList();
        }

        void Run(bool dry)
        {
            var log = new StringBuilder();
            log.AppendLine($"Infected Ragdoll Setup {(dry ? "(DRY RUN - nothing saved)" : "")} {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            var healthId = RagdollToolShared.FindHealthStat();
            if (healthId == null) { log.AppendLine("ERROR: Malbers StatID 'Health' not found."); Finish(log); return; }

            var prefabs = CollectPrefabs(log);
            if (prefabs.Count == 0) { log.AppendLine("No prefabs found."); Finish(log); return; }
            if (!dry && !EditorUtility.DisplayDialog("Infected Ragdoll Setup", $"Set up ragdolls on {prefabs.Count} prefab(s)?" + (backup ? $"\n\nBackups go to {backupRoot}\\ragdoll_<time>" : "\n\nNO BACKUP!"), "Set up", "Cancel"))
                return;

            string bdir = dry ? null : NewBackupDir();
            int layer;
            if (dry)
            {
                layer = LayerMask.NameToLayer(layerName);
                log.AppendLine(layer >= 0 ? $"Layer '{layerName}' exists (slot {layer})." : $"Layer '{layerName}' would be created.");
            }
            else
            {
                RagdollToolShared.Backup(bdir, "ProjectSettings/TagManager.asset");
                RagdollToolShared.Backup(bdir, "ProjectSettings/DynamicsManager.asset");
                layer = RagdollToolShared.EnsureLayer(layerName, createLayer, log);
                if (layer < 0) { Finish(log); return; }
                if (setMatrix) RagdollToolShared.IgnoreCollisions(layer, matrixLayers.Split(','), log);
            }

            int ok = 0, fail = 0;
            try
            {
                for (int i = 0; i < prefabs.Count; i++)
                {
                    string path = prefabs[i];
                    if (EditorUtility.DisplayCancelableProgressBar("Infected Ragdoll Setup", path, (float)i / prefabs.Count)) { log.AppendLine("Cancelled."); break; }
                    try
                    {
                        if (ProcessPrefab(path, layer, healthId, dry, bdir, log)) ok++; else fail++;
                    }
                    catch (Exception e) { fail++; log.AppendLine($"  ERROR {path}: {e.Message}"); Debug.LogException(e); }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            if (!dry) AssetDatabase.SaveAssets();
            log.AppendLine($"Done: {ok} ok, {fail} skipped/failed.");
            if (bdir != null) log.AppendLine($"Backup: {bdir}");
            Finish(log);
        }

        void Finish(StringBuilder log)
        {
            lastLog = log.ToString();
            Debug.Log("[Infected Ragdoll Setup]\n" + lastLog);
            try
            {
                string dir = Path.Combine(backupRoot, "ragdoll_reports");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, $"ragdoll_setup_{DateTime.Now:yyyyMMdd_HHmmss}.txt"), lastLog);
            }
            catch { /* report file is optional */ }
            Repaint();
        }

        // ------------------------------------------------------------------------------------------------
        class BoneDef
        {
            public string key; public HumanBodyBones bone; public string parentKey;
            public enum Shape { Box, Capsule, Sphere }
            public Shape shape; public float density; public float radiusScale;
            public Vector3 axisW, normalW; public float minL, maxL, swing;
            public string group; public HumanBodyBones end;
            public Transform t; public Rigidbody rb;
        }

        bool ProcessPrefab(string path, int ragLayer, StatID healthId, bool dry, string bdir, StringBuilder log)
        {
            log.AppendLine($"- {path}");
            var root = PrefabUtility.LoadPrefabContents(path);
            bool save = false;
            try
            {
                var anim = root.GetComponent<Animator>() ?? root.GetComponentInChildren<Animator>(true);
                var bones = FindBones(root, anim, out string how);
                if (bones == null) { log.AppendLine($"  SKIPPED: {how}"); return false; }
                log.AppendLine($"  skeleton: {how}");

                // ---- clean-up of old pieces
                foreach (var t in root.GetComponentsInChildren<Transform>(true).ToArray())
                {
                    if (t == null || t == root.transform) continue;
                    if (t.name.EndsWith("-Ragdoll") && t.GetComponentInChildren<Joint>(true) != null && leftoverDummy != LeftoverMode.Leave)
                    {
                        bool canDelete = leftoverDummy == LeftoverMode.Delete && !PrefabUtility.IsPartOfPrefabInstance(t.gameObject);
                        log.AppendLine($"  old dummy '{t.name}': {(canDelete ? "deleted" : "deactivated")}");
                        if (!dry) { if (canDelete) DestroyImmediate(t.gameObject); else t.gameObject.SetActive(false); }
                    }
                }
                if (deactivateHBHitboxes)
                {
                    int n = 0;
                    foreach (var c in root.GetComponentsInChildren<Collider>(true))
                        if (c.name.StartsWith("HB_") && !InsideDummy(c.transform))
                        { n++; if (!dry) c.gameObject.SetActive(false); }
                    if (n > 0) log.AppendLine($"  deactivated {n} HB_ hitbox(es)");
                }

                // ---- root layer
                if (rootToInfectedLayer)
                {
                    int inf = LayerMask.NameToLayer(infectedLayerName);
                    int old = root.layer;
                    if (inf < 0) log.AppendLine($"  WARNING: layer '{infectedLayerName}' not found - root layer left as {LayerMask.LayerToName(old)}({old})");
                    else if (old != inf)
                    {
                        int n = 0;
                        foreach (var t in root.GetComponentsInChildren<Transform>(true))
                            if (t.gameObject.layer == old) { n++; if (!dry) t.gameObject.layer = inf; }
                        log.AppendLine($"  root layer {LayerMask.LayerToName(old)}({old}) -> {infectedLayerName}({inf}) on {n} object(s)");
                    }
                }

                // ---- root Stats / Health / MDamageable
                var stats = root.GetComponent<Stats>();
                if (stats == null) { log.AppendLine("  + Stats"); if (!dry) stats = root.AddComponent<Stats>(); }
                if (stats != null)
                {
                    stats.stats ??= new List<Stat>();
                    if (!stats.stats.Exists(s => s != null && s.ID == healthId))
                    {
                        log.AppendLine($"  + Health stat ({health})");
                        if (!dry) stats.stats.Add(new Stat
                        {
                            ID = healthId,
                            value = new FloatReference(health),
                            maxValue = new FloatReference(health),
                            minValue = new FloatReference(0),
                            RegenRate = new FloatReference(0),
                        });
                    }
                }
                var rootDmg = root.GetComponent<MDamageable>();
                if (rootDmg == null)
                {
                    log.AppendLine("  + MDamageable (root)");
                    if (!dry) { rootDmg = root.AddComponent<MDamageable>(); ClearReactions(rootDmg); rootDmg.AlignToDamage = new BoolReference(false); }
                }
                if (rootDmg != null && !dry) { rootDmg.stats = stats; rootDmg.Root = null; }

                // ---- ragdoll
                var defs = Defs(bones);
                Vector3 right = root.transform.right, up = root.transform.up, fwd = root.transform.forward;
                foreach (var d in defs) { d.axisW = d.axisW.x * right + d.axisW.y * up + d.axisW.z * fwd; d.normalW = d.normalW.x * right + d.normalW.y * up + d.normalW.z * fwd; }

                float densSum = defs.Sum(d => d.density);
                int built = 0, kept = 0;
                foreach (var d in defs)
                {
                    var go = d.t.gameObject;
                    var existingRb = go.GetComponent<Rigidbody>();
                    bool build = existingRb == null || rebuildExisting;
                    if (dry) { if (build) built++; else kept++; continue; }

                    if (build && existingRb != null)
                    {
                        foreach (var j in go.GetComponents<Joint>()) DestroyImmediate(j);
                        foreach (var c in go.GetComponents<Collider>()) DestroyImmediate(c);
                    }
                    d.rb = existingRb != null ? existingRb : go.AddComponent<Rigidbody>();
                    if (build)
                    {
                        d.rb.mass = totalMass * d.density / densSum;
                        AddCollider(d, bones, up);
                        built++;
                    }
                    else kept++;
                    d.rb.isKinematic = true;
                    d.rb.useGravity = true;
                    d.rb.interpolation = RigidbodyInterpolation.None;
                    go.layer = ragLayer;
                }
                if (!dry)
                {
                    // joints after every rigidbody exists
                    foreach (var d in defs)
                    {
                        if (d.parentKey == null) continue;
                        var parent = defs.First(x => x.key == d.parentKey);
                        if (d.t.GetComponent<Joint>() != null) { var j0 = d.t.GetComponent<Joint>(); if (j0.connectedBody == null) j0.connectedBody = parent.rb; continue; }
                        var j = d.t.gameObject.AddComponent<CharacterJoint>();
                        j.connectedBody = parent.rb;
                        j.axis = DirAxis(d.t.InverseTransformDirection(d.axisW));
                        j.swingAxis = DirAxis(d.t.InverseTransformDirection(d.normalW));
                        j.anchor = Vector3.zero;
                        j.enablePreprocessing = false;
                        j.enableProjection = true;
                        var lim = new SoftJointLimit();
                        lim.limit = d.minL; j.lowTwistLimit = lim;
                        lim.limit = d.maxL; j.highTwistLimit = lim;
                        lim.limit = d.swing; j.swing1Limit = lim;
                        lim.limit = 0; j.swing2Limit = lim;
                    }

                    // MDamageable per bone
                    foreach (var d in defs)
                    {
                        var dmg = d.t.GetComponent<MDamageable>();
                        if (dmg == null)
                        {
                            bool hadStats = d.t.GetComponent<Stats>() != null;
                            dmg = d.t.gameObject.AddComponent<MDamageable>();
                            // MDamageable.Reset may add its own Stats on the bone - bones use the root Stats
                            var extra = d.t.GetComponent<Stats>();
                            if (!hadStats && extra != null && extra != stats) DestroyImmediate(extra);
                            ClearReactions(dmg); dmg.AlignToDamage = new BoolReference(false);
                        }
                        dmg.stats = stats;
                        dmg.Root = rootDmg;
                        if (rootDmg != null) dmg.surface = rootDmg.surface;
                        dmg.multiplier = new FloatReference(d.group switch { "Head" => headMult, "Arm" => armMult, "Leg" => legMult, _ => torsoMult });
                    }

                    // death switch
                    var sw = root.GetComponent<RagdollDeathSwitch>() ?? root.AddComponent<RagdollDeathSwitch>();
                    sw.bones = defs.Select(d => d.rb).ToList();
                    sw.hips = defs.First(d => d.key == "pelvis").rb;
                    sw.stats = stats;
                    sw.healthStat = healthId;
                    sw.rootDamageable = rootDmg;
                    save = true;
                }
                log.AppendLine($"  ragdoll bones: {built} built, {kept} kept (already had a Rigidbody); layer {LayerMask.LayerToName(ragLayer)}({ragLayer}); MDamageable x{defs.Count} (head x{headMult}); RagdollDeathSwitch");
                if (root.GetComponent<InfectedBehavior>() == null) log.AppendLine("  note: no InfectedBehavior - death comes from the Malbers Health stat emptying.");
                return true;
            }
            finally
            {
                if (save)
                {
                    RagdollToolShared.Backup(bdir, path);
                    PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                    if (!success) log.AppendLine("  ERROR: save failed");
                }
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void ClearReactions(MDamageable d)
        {
            // InfectedBehavior plays the hit reactions; Malbers mode reactions would look for an MAnimal.
            d.damageReaction = new Reaction2();
            d.criticalReaction = new Reaction2();
            d.damagerReaction = new Reaction2();
        }

        // ---- skeleton lookup
        static readonly HumanBodyBones[] Needed =
        {
            HumanBodyBones.Hips, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.Head,
        };
        static readonly Dictionary<HumanBodyBones, string[]> Fallback = new()
        {
            { HumanBodyBones.Hips, new[] { "Hips", "Pelvis" } },
            { HumanBodyBones.Spine, new[] { "Spine" } },
            { HumanBodyBones.Chest, new[] { "Spine1", "Chest" } },
            { HumanBodyBones.Head, new[] { "Head" } },
            { HumanBodyBones.LeftUpperLeg, new[] { "LeftUpLeg", "LeftUpperLeg", "LeftThigh" } },
            { HumanBodyBones.LeftLowerLeg, new[] { "LeftLeg", "LeftLowerLeg", "LeftCalf" } },
            { HumanBodyBones.LeftFoot, new[] { "LeftFoot" } },
            { HumanBodyBones.RightUpperLeg, new[] { "RightUpLeg", "RightUpperLeg", "RightThigh" } },
            { HumanBodyBones.RightLowerLeg, new[] { "RightLeg", "RightLowerLeg", "RightCalf" } },
            { HumanBodyBones.RightFoot, new[] { "RightFoot" } },
            { HumanBodyBones.LeftUpperArm, new[] { "LeftArm", "LeftUpperArm" } },
            { HumanBodyBones.LeftLowerArm, new[] { "LeftForeArm", "LeftLowerArm" } },
            { HumanBodyBones.LeftHand, new[] { "LeftHand" } },
            { HumanBodyBones.RightUpperArm, new[] { "RightArm", "RightUpperArm" } },
            { HumanBodyBones.RightLowerArm, new[] { "RightForeArm", "RightLowerArm" } },
            { HumanBodyBones.RightHand, new[] { "RightHand" } },
        };

        static bool InsideDummy(Transform t)
        {
            for (var p = t; p != null; p = p.parent) if (p.name.EndsWith("-Ragdoll")) return true;
            return false;
        }

        static Dictionary<HumanBodyBones, Transform> FindBones(GameObject root, Animator anim, out string how)
        {
            var all = root.GetComponentsInChildren<Transform>(true).Where(t => !InsideDummy(t) && !t.name.StartsWith("HB_") && !t.name.StartsWith("AttackHitbox_") && !t.name.StartsWith("_nrHitbox")).ToList();
            var skinned = new HashSet<Transform>();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) foreach (var b in smr.bones) if (b != null) skinned.Add(b);

            Transform ByName(string n)
            {
                var c = all.Where(t => t.name == n).ToList();
                return c.FirstOrDefault(skinned.Contains) ?? c.FirstOrDefault();
            }

            var map = new Dictionary<HumanBodyBones, Transform>();
            if (anim != null && anim.avatar != null && anim.avatar.isHuman)
            {
                var hd = anim.avatar.humanDescription;
                var byHuman = hd.human.ToDictionary(h => h.humanName, h => h.boneName);
                for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
                {
                    var hb = (HumanBodyBones)i;
                    if (byHuman.TryGetValue(HumanTrait.BoneName[i], out var boneName))
                    {
                        var t = ByName(boneName);
                        if (t != null) map[hb] = t;
                    }
                }
                how = $"humanoid avatar '{anim.avatar.name}'";
            }
            else how = anim == null ? "no Animator" : (anim.avatar == null ? "Animator has no avatar" : $"avatar '{anim.avatar.name}' is not humanoid");

            // name fallback (mixamorig: / plain)
            foreach (var kv in Fallback)
            {
                if (map.ContainsKey(kv.Key)) continue;
                foreach (var n in kv.Value)
                {
                    var t = ByName("mixamorig:" + n) ?? ByName(n);
                    if (t != null) { map[kv.Key] = t; break; }
                }
            }
            var missing = Needed.Where(b => !map.ContainsKey(b)).ToList();
            if (!map.ContainsKey(HumanBodyBones.Chest) && !map.ContainsKey(HumanBodyBones.Spine)) missing.Add(HumanBodyBones.Spine);
            if (missing.Count > 0) { how += $"; missing bones: {string.Join(", ", missing)} (non-humanoid?)"; return null; }
            if (!(anim != null && anim.avatar != null && anim.avatar.isHuman)) how += " - bones found by name";
            return map;
        }

        // ---- Ragdoll Wizard equivalent
        List<BoneDef> Defs(Dictionary<HumanBodyBones, Transform> b)
        {
            Transform mid = b.TryGetValue(HumanBodyBones.Chest, out var ch) ? ch : b[HumanBodyBones.Spine];
            Vector3 R = Vector3.right, U = Vector3.up, F = Vector3.forward;   // root-space axes, converted later
            BoneDef D(string key, HumanBodyBones bone, string parent, BoneDef.Shape s, float dens, float rad, Vector3 ax, Vector3 nrm, float min, float max, float sw, string grp, HumanBodyBones end = HumanBodyBones.LastBone)
                => new BoneDef { key = key, bone = bone, parentKey = parent, shape = s, density = dens, radiusScale = rad, axisW = ax, normalW = nrm, minL = min, maxL = max, swing = sw, group = grp, end = end, t = bone == HumanBodyBones.Chest ? mid : b[bone] };
            return new List<BoneDef>
            {
                D("pelvis", HumanBodyBones.Hips, null, BoneDef.Shape.Box, 2.5f, 0, R, F, 0, 0, 0, "Torso"),
                D("lHips", HumanBodyBones.LeftUpperLeg, "pelvis", BoneDef.Shape.Capsule, 1.5f, 0.3f, R, F, -20, 70, 30, "Leg", HumanBodyBones.LeftLowerLeg),
                D("lKnee", HumanBodyBones.LeftLowerLeg, "lHips", BoneDef.Shape.Capsule, 1.5f, 0.25f, R, F, -80, 0, 0, "Leg", HumanBodyBones.LeftFoot),
                D("rHips", HumanBodyBones.RightUpperLeg, "pelvis", BoneDef.Shape.Capsule, 1.5f, 0.3f, R, F, -20, 70, 30, "Leg", HumanBodyBones.RightLowerLeg),
                D("rKnee", HumanBodyBones.RightLowerLeg, "rHips", BoneDef.Shape.Capsule, 1.5f, 0.25f, R, F, -80, 0, 0, "Leg", HumanBodyBones.RightFoot),
                D("spine", HumanBodyBones.Chest, "pelvis", BoneDef.Shape.Box, 2.5f, 0, R, F, -20, 20, 10, "Torso"),
                D("head", HumanBodyBones.Head, "spine", BoneDef.Shape.Sphere, 1.0f, 0, R, F, -40, 25, 25, "Head"),
                D("lArm", HumanBodyBones.LeftUpperArm, "spine", BoneDef.Shape.Capsule, 1.0f, 0.25f, U, F, -70, 10, 50, "Arm", HumanBodyBones.LeftLowerArm),
                D("lElbow", HumanBodyBones.LeftLowerArm, "lArm", BoneDef.Shape.Capsule, 1.0f, 0.20f, F, U, -90, 0, 0, "Arm", HumanBodyBones.LeftHand),
                D("rArm", HumanBodyBones.RightUpperArm, "spine", BoneDef.Shape.Capsule, 1.0f, 0.25f, U, F, -70, 10, 50, "Arm", HumanBodyBones.RightLowerArm),
                D("rElbow", HumanBodyBones.RightLowerArm, "rArm", BoneDef.Shape.Capsule, 1.0f, 0.20f, F, U, -90, 0, 0, "Arm", HumanBodyBones.RightHand),
            };
        }

        static void AddCollider(BoneDef d, Dictionary<HumanBodyBones, Transform> b, Vector3 worldUp)
        {
            Transform t = d.t;
            switch (d.shape)
            {
                case BoneDef.Shape.Capsule:
                {
                    Vector3 endW;
                    if (b.TryGetValue(d.end, out var e) && e != null) endW = e.position;
                    else endW = t.position + (t.position - t.parent.position);   // extrapolate (no hand/foot bone)
                    Vector3 local = t.InverseTransformPoint(endW);
                    int dir = Largest(local);
                    float dist = local[dir];
                    var c = t.gameObject.AddComponent<CapsuleCollider>();
                    c.direction = dir;
                    var center = Vector3.zero; center[dir] = dist * 0.5f;
                    c.center = center;
                    c.height = Mathf.Abs(dist);
                    c.radius = Mathf.Abs(dist * d.radiusScale);
                    break;
                }
                case BoneDef.Shape.Box:
                {
                    Transform mid = b.TryGetValue(HumanBodyBones.Chest, out var ch) ? ch : b[HumanBodyBones.Spine];
                    bool isPelvis = d.key == "pelvis";
                    var bounds = BreastBounds(t, b);
                    bounds = Clip(bounds, t, mid, worldUp, !isPelvis);
                    var box = t.gameObject.AddComponent<BoxCollider>();
                    box.center = bounds.center;
                    box.size = bounds.size;
                    break;
                }
                case BoneDef.Shape.Sphere:
                {
                    float worldR = Vector3.Distance(b[HumanBodyBones.LeftUpperArm].position, b[HumanBodyBones.RightUpperArm].position) / 4f;
                    float scale = Mathf.Max(0.0001f, Mathf.Abs(t.lossyScale.x));
                    float r = worldR / scale;
                    var s = t.gameObject.AddComponent<SphereCollider>();
                    s.radius = r;
                    Vector3 toPelvis = t.InverseTransformPoint(b[HumanBodyBones.Hips].position);
                    int dir = Largest(toPelvis);
                    var center = Vector3.zero; center[dir] = toPelvis[dir] > 0 ? -r : r;
                    s.center = center;
                    break;
                }
            }
        }

        static Bounds BreastBounds(Transform rel, Dictionary<HumanBodyBones, Transform> b)
        {
            var bounds = new Bounds();
            bounds.Encapsulate(rel.InverseTransformPoint(b[HumanBodyBones.LeftUpperLeg].position));
            bounds.Encapsulate(rel.InverseTransformPoint(b[HumanBodyBones.RightUpperLeg].position));
            bounds.Encapsulate(rel.InverseTransformPoint(b[HumanBodyBones.LeftUpperArm].position));
            bounds.Encapsulate(rel.InverseTransformPoint(b[HumanBodyBones.RightUpperArm].position));
            Vector3 size = bounds.size;
            size[Smallest(bounds.size)] = size[Largest(bounds.size)] / 2f;
            bounds.size = size;
            return bounds;
        }

        static Bounds Clip(Bounds bounds, Transform rel, Transform clip, Vector3 worldUp, bool below)
        {
            int axis = Largest(bounds.size);
            bool maxIsUp = Vector3.Dot(worldUp, rel.TransformPoint(bounds.max)) > Vector3.Dot(worldUp, rel.TransformPoint(bounds.min));
            float cut = rel.InverseTransformPoint(clip.position)[axis];
            if (maxIsUp == below) { var min = bounds.min; min[axis] = cut; bounds.min = min; }
            else { var max = bounds.max; max[axis] = cut; bounds.max = max; }
            return bounds;
        }

        static int Largest(Vector3 v)
        {
            float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z);
            return x >= y && x >= z ? 0 : (y >= z ? 1 : 2);
        }
        static int Smallest(Vector3 v)
        {
            float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z);
            return x <= y && x <= z ? 0 : (y <= z ? 1 : 2);
        }
        static Vector3 DirAxis(Vector3 p)
        {
            int i = Largest(p);
            var r = Vector3.zero; r[i] = p[i] >= 0 ? 1 : -1;
            return r;
        }
    }

    // =====================================================================================================
    public static class RagdollHitMaskTool
    {
        static readonly string[] ExtraFolders = { "Assets/Malbers Animations/Common/Prefabs/Weapons" };

        [MenuItem("Tools/ParadiZe/Add Ragdoll layer to weapon hit masks", priority = 301)]
        static void Run()
        {
            var log = new StringBuilder();
            log.AppendLine($"Add Ragdoll layer to weapon hit masks {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            int layer = LayerMask.NameToLayer(RagdollToolShared.DefaultLayerName);
            if (layer < 0)
            {
                EditorUtility.DisplayDialog("Ragdoll layer missing", $"There's no '{RagdollToolShared.DefaultLayerName}' layer yet. Run Tools > ParadiZe > Infected Ragdoll Setup first.", "OK");
                return;
            }

            // script guids of everything that has a hit/aim/target mask
            var types = new List<Type>();
            var guids = new HashSet<string>();
            foreach (var ms in MonoImporter.GetAllRuntimeMonoScripts())
            {
                var c = ms != null ? ms.GetClass() : null;
                if (c == null) continue;
                if (typeof(MDamager).IsAssignableFrom(c) || typeof(Aim).IsAssignableFrom(c) || typeof(MWeaponManager).IsAssignableFrom(c)
                    || c == typeof(MProjectileThrower) || c == typeof(DirectionalTargetSelector))
                {
                    if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ms, out string g, out long _)) guids.Add(g);
                }
            }

            // our folders (Assets/-*) except the infected, plus Malbers weapon/projectile prefabs
            var folders = AssetDatabase.GetSubFolders("Assets").Where(f => Path.GetFileName(f).StartsWith("-") && !f.Equals("Assets/-Infected", StringComparison.OrdinalIgnoreCase)).ToList();
            folders.AddRange(ExtraFolders.Where(AssetDatabase.IsValidFolder));
            var paths = AssetDatabase.FindAssets("t:Prefab", folders.ToArray()).Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).ToList();
            var candidates = new List<string>();
            foreach (var p in paths)
            {
                string text;
                try { text = File.ReadAllText(Path.Combine(RagdollToolShared.ProjectRoot, p)); } catch { continue; }
                if (guids.Any(g => text.Contains(g))) candidates.Add(p);
            }
            if (candidates.Count == 0) { Debug.Log("[Ragdoll hit masks] no weapon prefabs found."); return; }
            if (!EditorUtility.DisplayDialog("Add Ragdoll layer to weapon hit masks",
                $"Check {candidates.Count} prefab(s) under {string.Join(", ", folders)} and add the '{RagdollToolShared.DefaultLayerName}' layer to Malbers hit layers (weapons, projectiles, attack triggers), Aim layers, and DirectionalTargetSelector target layers (and keep it out of its line-of-sight blockers)?\n\nBackups go to C:\\Users\\Sean\\Unity\\_backups\\ragdoll_hitmasks_<time>.",
                "Do it", "Cancel")) return;

            string bdir = RagdollToolShared.MakeBackupFolder("../_backups", "ragdoll_hitmasks");
            int changedPrefabs = 0;
            try
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    string path = candidates[i];
                    EditorUtility.DisplayProgressBar("Ragdoll hit masks", path, (float)i / candidates.Count);
                    var root = PrefabUtility.LoadPrefabContents(path);
                    var changes = new List<string>();
                    bool changed = false;
                    try
                    {
                        foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                        {
                            if (mb == null) continue;
                            var so = new SerializedObject(mb);
                            string label = $"{mb.gameObject.name}/{mb.GetType().Name}";
                            bool c = false;
                            if (mb is MDamager) c |= RagdollToolShared.EditMask(so.FindProperty("m_hitLayer"), layer, true, changes, label + ".HitLayer", bdir);
                            if (mb is MProjectileThrower) c |= RagdollToolShared.EditMask(so.FindProperty("hitLayer"), layer, true, changes, label + ".hitLayer", bdir);
                            if (mb is Aim) c |= RagdollToolShared.EditMask(so.FindProperty("m_aimLayer"), layer, true, changes, label + ".AimLayer", bdir);
                            if (mb is MWeaponManager) c |= RagdollToolShared.EditMask(so.FindProperty("OverrideWeaponLayer"), layer, true, changes, label + ".OverrideWeaponLayer (only if not 0)", bdir);
                            if (mb is DirectionalTargetSelector)
                            {
                                c |= RagdollToolShared.EditMask(so.FindProperty("targetLayers"), layer, true, changes, label + ".targetLayers", bdir);
                                c |= RagdollToolShared.EditMask(so.FindProperty("obstacleLayers"), layer, false, changes, label + ".obstacleLayers", bdir);
                            }
                            if (c) { so.ApplyModifiedPropertiesWithoutUndo(); changed = true; }
                        }
                        if (changes.Count > 0) { log.AppendLine($"- {path}"); foreach (var s in changes) log.AppendLine("    " + s); }
                        if (changed)
                        {
                            RagdollToolShared.Backup(bdir, path);
                            PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
                            if (!ok) log.AppendLine("    ERROR: save failed");
                            changedPrefabs++;
                        }
                    }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.SaveAssets();
            log.AppendLine($"Done: {changedPrefabs} prefab(s) changed of {candidates.Count} checked. Backup: {bdir}");
            log.AppendLine("Not touched: objects that only live in scenes (check scene overrides of Hit Layer on weapons placed in scenes).");
            Debug.Log("[Ragdoll hit masks]\n" + log);
            try
            {
                string dir = Path.Combine("../_backups", "ragdoll_reports");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, $"ragdoll_hitmasks_{DateTime.Now:yyyyMMdd_HHmmss}.txt"), log.ToString());
            }
            catch { }
            EditorUtility.DisplayDialog("Ragdoll hit masks", $"{changedPrefabs} prefab(s) changed. Full list in the Console.", "OK");
        }

    }
}
