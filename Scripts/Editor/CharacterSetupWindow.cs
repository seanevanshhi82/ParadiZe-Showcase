#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Ignis;

namespace ParadiZe.EditorTools
{
    /// <summary>
    /// ParadiZe > Character Setup (Claude 2026-11-19, Sean). One tool to set up and wire any new character.
    ///
    /// Pick the character (scene object or prefab, must be a Humanoid), choose a type from the dropdown, press Set Up.
    /// The type's TEMPLATE prefab is copied onto it:
    ///  1. Root: layer, tag, Animator controller / root motion / update mode (the character keeps its own Avatar), and every
    ///     component the template root has that the character is missing (Malbers MAnimal, Stats, MDamageable, weapons,
    ///     InfectedBehavior, our combat scripts... whatever the template has at the time you run it).
    ///  2. Bones: components on the template's bones (ragdoll Rigidbodies / colliders / joints, bone MDamageables...) are added
    ///     to the same Humanoid bone on the character.
    ///  3. Extra objects the template hangs on its body (attack triggers on hands / feet, holsters, Target Points, hitboxes...)
    ///     are copied under the matching bone. Anything with a mesh (the template's own body, hair, clothes) is skipped.
    ///  4. Every reference inside the copied components that pointed into the template is re-pointed to the matching bone /
    ///     object on the new character.
    /// It only ADDS: nothing on the character is removed or overwritten. Safe to run again. A prefab is backed up first
    /// (_backups\character-setup\).
    ///
    /// Adding features later: improve the template prefab (Fran / Infected Nurse) and every future setup picks it up.
    /// New types / extra steps: add an entry to <see cref="Types"/>.
    /// </summary>
    public class CharacterSetupWindow : EditorWindow
    {
        public class CharacterType
        {
            public string Name;
            public string TemplatePath;
            /// <summary> Optional extra step after the copy (character root, log). </summary>
            public Action<GameObject, StringBuilder> After;
            /// <summary> Optional: returns a reason when the character is clearly another type (then nothing is changed). </summary>
            public Func<GameObject, string> WrongType;
        }

        /// <summary> The dropdown. Add new character types here. </summary>
        public static readonly List<CharacterType> Types = new()
        {
            new CharacterType { Name = "Survivor", TemplatePath = "Assets/-   Hilton Head Island/-   Main/Fran.prefab", After = SurvivorAfter,
                WrongType = g => g.GetComponentInChildren<InfectedBehavior>(true) != null ? "it has InfectedBehavior (use Basic Infected)" : null },
            new CharacterType { Name = "Basic Infected", TemplatePath = "Assets/-Infected/-Stage 1/Female/Infected Nurse.prefab", After = InfectedAfter,
                WrongType = g => g.GetComponentInChildren<UnityEngine.InputSystem.PlayerInput>(true) != null ? "it has PlayerInput (use Survivor)" : null },
        };

        int typeIndex;
        UnityEngine.Object target;
        Vector2 scroll;
        string lastLog = "";

        [MenuItem("ParadiZe/Character Setup...", priority = 0)]
        public static void Open()
        {
            var w = GetWindow<CharacterSetupWindow>(true, "Character Setup", true);
            w.minSize = new Vector2(420, 260);
            w.target = Selection.activeObject;
            w.GrabSelection();
            typeCache.Clear();
        }

        // several characters at once (2026-11-21): every selected scene object / prefab / folder
        List<UnityEngine.Object> many = new();
        void GrabSelection() => many = Selection.objects.Where(o => o is GameObject || IsFolder(o)).Distinct().ToList();

        string RunMany(CharacterType type)
        {
            var sb = new StringBuilder();
            foreach (var o in many.ToList())
            {
                if (o == null) continue;
                sb.Append(IsFolder(o) ? RunFolder(AssetDatabase.GetAssetPath(o), type) : Run((GameObject)o, type)).AppendLine();
            }
            return sb.ToString();
        }

        void OnGUI()
        {
            EditorGUILayout.HelpBox("Copies the chosen template's setup onto a new Humanoid character. Only adds, never removes. " +
                                    "Prefabs are backed up first.", MessageType.Info);
            target = EditorGUILayout.ObjectField("Character or Folder", target, typeof(UnityEngine.Object), true);
            if (target != null && !(target is GameObject) && !IsFolder(target)) target = null;
            if (IsFolder(target)) EditorGUILayout.LabelField("Folder: every prefab + Humanoid model inside (and in sub-folders). Models get a new prefab next to them.", EditorStyles.wordWrappedMiniLabel);
            typeIndex = EditorGUILayout.Popup("Type", typeIndex, Types.Select(t => t.Name).ToArray());
            EditorGUILayout.LabelField("Template", Types[typeIndex].TemplatePath, EditorStyles.miniLabel);
            if (Types[typeIndex].Name == "Survivor") WeaponGUI();

            using (new EditorGUI.DisabledScope(target == null || EditorApplication.isPlaying))
                if (GUILayout.Button("Set Up", GUILayout.Height(30)))
                    lastLog = IsFolder(target) ? RunFolder(AssetDatabase.GetAssetPath(target), Types[typeIndex]) : Run((GameObject)target, Types[typeIndex]);
            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"Selection: {many.Count} character(s) / folder(s)", GUILayout.ExpandWidth(true));
                if (GUILayout.Button("Use Current Selection", GUILayout.Width(160))) GrabSelection();
            }
            using (new EditorGUI.DisabledScope(many.Count == 0 || EditorApplication.isPlaying))
                if (GUILayout.Button($"Set Up All Selected ({many.Count})", GUILayout.Height(26)))
                    lastLog = RunMany(Types[typeIndex]);
            if (EditorApplication.isPlaying) EditorGUILayout.HelpBox("Stop Play mode first.", MessageType.Warning);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(lastLog, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        // ================================================================== entry points
        /// <summary> Sets up a scene object or a prefab asset. Returns the log. </summary>
        public static string Run(GameObject character, CharacterType type)
        {
            var log = new StringBuilder($"Character Setup: {character.name} as {type.Name}\n");
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(type.TemplatePath);
            if (template == null) return log.Append("! template not found: " + type.TemplatePath).ToString();

            string path = AssetDatabase.GetAssetPath(character);
            if (!string.IsNullOrEmpty(path) && path.EndsWith(".prefab"))
            {
                Backup(path, log);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (Apply(root, template, type, log)) { PrefabUtility.SaveAsPrefabAsset(root, path); log.AppendLine("Saved " + path); }
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            else
            {
                Undo.RegisterFullObjectHierarchyUndo(character, "Character Setup");
                if (Apply(character, template, type, log)) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(character.scene);
            }
            Debug.Log(log.ToString());
            return log.ToString();
        }

        static void Backup(string path, StringBuilder log)
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "_backups", "character-setup", DateTime.Now.ToString("yyyy-MM-dd_HHmmss"));
            Directory.CreateDirectory(dir);
            File.Copy(path, Path.Combine(dir, Path.GetFileName(path)), true);
            log.AppendLine("Backup: " + dir);
        }

        static bool IsFolder(UnityEngine.Object o) => o != null && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(o));

        /// <summary> Every prefab and Humanoid model (.fbx / .obj / .blend...) in a folder and its sub-folders. </summary>
        public static string RunFolder(string folder, CharacterType type)
        {
            var log = new StringBuilder($"Character Setup: folder {folder} as {type.Name}\n");
            var guids = AssetDatabase.FindAssets("t:GameObject", new[] { folder });
            int done = 0, skipped = 0;
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (p == type.TemplatePath) continue;
                    EditorUtility.DisplayProgressBar("Character Setup", p, (float)i / guids.Length);
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    if (go == null) continue;
                    if (p.EndsWith(".prefab")) { log.Append(Run(go, type)); done++; continue; }
                    // a model file: only Humanoids, and only if it has no prefab next to it yet
                    if (!(AssetImporter.GetAtPath(p) is ModelImporter mi) || mi.animationType != ModelImporterAnimationType.Human) { skipped++; continue; }
                    string prefabPath = Path.ChangeExtension(p, null) + ".prefab";
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) { log.AppendLine($"= {prefabPath} exists, set up through the prefab"); continue; }
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(go);
                    try
                    {
                        if (Apply(inst, AssetDatabase.LoadAssetAtPath<GameObject>(type.TemplatePath), type, log))
                        { PrefabUtility.SaveAsPrefabAsset(inst, prefabPath); log.AppendLine("+ new prefab " + prefabPath); done++; }
                    }
                    finally { UnityEngine.Object.DestroyImmediate(inst); }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            log.AppendLine($"Done: {done} set up, {skipped} non-Humanoid models skipped.");
            Debug.Log(log.ToString());
            return log.ToString();
        }

        // ================================================================== the copy
        static readonly HashSet<Type> SkipTypes = new() { typeof(Transform), typeof(Animator), typeof(SkinnedMeshRenderer), typeof(MeshRenderer), typeof(MeshFilter), typeof(LODGroup) };

        static bool Apply(GameObject character, GameObject templateAsset, CharacterType type, StringBuilder log)
        {
            var anim = character.GetComponentInChildren<Animator>(true);
            if (anim == null || !anim.isHuman) { log.AppendLine("! the character needs a Humanoid Animator (set the model's Rig to Humanoid)."); return false; }
            string wrong = type.WrongType?.Invoke(character);
            if (wrong != null) { log.AppendLine($"! skipped, not a {type.Name}: {wrong}. Nothing was changed."); return false; }

            // work on a temporary instance of the template so its references resolve to scene objects
            var tpl = (GameObject)PrefabUtility.InstantiatePrefab(templateAsset);
            tpl.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var tplAnim = tpl.GetComponentInChildren<Animator>(true);
                if (tplAnim == null || !tplAnim.isHuman) { log.AppendLine("! template has no Humanoid Animator"); return false; }

                var map = new Dictionary<Transform, Transform> { [tpl.transform] = character.transform };
                if (tplAnim.transform != tpl.transform) map[tplAnim.transform] = anim.transform;
                foreach (HumanBodyBones b in Enum.GetValues(typeof(HumanBodyBones)))
                {
                    if (b == HumanBodyBones.LastBone) continue;
                    var tb = tplAnim.GetBoneTransform(b); var cb = anim.GetBoneTransform(b);
                    if (tb != null && cb != null && !map.ContainsKey(tb)) map[tb] = cb;
                }

                // root basics
                // (2026-11-22 Sean: squad members all came out on the Player tag + layer) only fill in a layer / tag the character
                // doesn't have yet: one already on SquadMember / Ally / Hostile etc. keeps it (the Squad Manager sets these at runtime).
                // (2026-12-02 Sean: only ONE Player per scene) never hand out the Player tag / layer here: new characters get
                // Animal instead; whoever leads is made Player at runtime by the Squad Manager (PlayerFocus.EnforceSinglePlayer backs it up).
                int playerLayer = LayerMask.NameToLayer("Player"), animalLayer = LayerMask.NameToLayer("Animal");
                if (character.layer == 0) character.layer = tpl.layer == playerLayer && animalLayer >= 0 ? animalLayer : tpl.layer;
                if (character.CompareTag("Untagged") && !string.IsNullOrEmpty(tpl.tag) && tpl.tag != "Untagged")
                    character.tag = tpl.tag == "Player" ? "Animal" : tpl.tag;
                if (anim.runtimeAnimatorController == null || anim.runtimeAnimatorController != tplAnim.runtimeAnimatorController)
                {
                    anim.runtimeAnimatorController = tplAnim.runtimeAnimatorController;
                    log.AppendLine($"~ Animator controller -> {(tplAnim.runtimeAnimatorController ? tplAnim.runtimeAnimatorController.name : "none")}");
                }
                anim.applyRootMotion = tplAnim.applyRootMotion; anim.updateMode = tplAnim.updateMode; anim.cullingMode = tplAnim.cullingMode;

                // 3. extra objects hung on the template's body (not bones, no meshes) -> copy under the matching parent
                var copiedRoots = new List<(Transform tplObj, Transform newObj)>();
                foreach (var t in tpl.GetComponentsInChildren<Transform>(true))
                {
                    if (map.ContainsKey(t) || t == tpl.transform) continue;
                    if (IsUnderCopied(t, copiedRoots)) continue;
                    var parent = t.parent;
                    if (parent == null || !map.TryGetValue(parent, out var newParent)) continue;     // only things hanging on a mapped bone / root
                    if (IsBodyOrGear(t, parent == tpl.transform)) continue;                          // body / hair / clothes / weapons
                    if (IsUnmappedBone(t, tplAnim)) continue;
                    var sameName = FindDeep(character.transform, t.name);                    // same skeleton naming (mixamorig:...)
                    if (sameName != null) { map[t] = sameName; continue; }
                    var existing = newParent.Find(t.name);
                    if (existing != null) { MapByPath(t, existing, map); log.AppendLine($"= {t.name} already on {newParent.name}"); continue; }
                    var copy = UnityEngine.Object.Instantiate(t.gameObject, newParent, false);
                    copy.name = t.name;
                    copy.hideFlags = HideFlags.None;
                    MapByPath(t, copy.transform, map);
                    copiedRoots.Add((t, copy.transform));
                    log.AppendLine($"+ {t.name} under {newParent.name}");
                }

                // 1 + 2. components on the root and on mapped bones
                var added = new List<(Component src, Component dst)>();
                foreach (var kv in map.ToList())
                {
                    if (IsUnderCopied(kv.Key, copiedRoots)) continue;   // copies already carry their components
                    foreach (var src in kv.Key.GetComponents<Component>())
                    {
                        if (src == null || SkipTypes.Contains(src.GetType()) || src is Renderer) continue;
                        var t = src.GetType();
                        var have = kv.Value.GetComponents(t);
                        int srcCount = kv.Key.GetComponents(t).Length;
                        if (have.Length >= srcCount) continue;              // already there: never overwrite
                        var before = new HashSet<Component>(kv.Value.GetComponents<Component>());
                        var dst = kv.Value.gameObject.AddComponent(t);
                        if (dst == null) { log.AppendLine($"! could not add {t.Name} to {kv.Value.name}"); continue; }
                        EditorUtility.CopySerialized(src, dst);
                        added.Add((src, dst));
                        log.AppendLine($"+ {t.Name} on {(kv.Value == character.transform ? "root" : kv.Value.name)}");
                        // [RequireComponent] extras Unity added by itself: give them the template's values (they count as present, so no duplicate later)
                        foreach (var extra in kv.Value.GetComponents<Component>())
                        {
                            if (extra == null || extra == dst || before.Contains(extra) || extra is Transform) continue;
                            var et = extra.GetType();
                            int idx = Array.IndexOf(kv.Value.GetComponents(et), extra);
                            var srcAll = kv.Key.GetComponents(et);
                            if (idx >= 0 && idx < srcAll.Length) { EditorUtility.CopySerialized(srcAll[idx], extra); added.Add((srcAll[idx], extra)); }
                            log.AppendLine($"+ {et.Name} on {(kv.Value == character.transform ? "root" : kv.Value.name)} (required by {t.Name})");
                        }
                    }
                }

                // 4. re-point references from the template to the character
                int fixedRefs = 0;
                foreach (var (_, dst) in added) fixedRefs += Remap(dst, map, tpl.transform);
                foreach (var (_, copy) in copiedRoots)
                    foreach (var c in copy.GetComponentsInChildren<Component>(true)) if (c != null && !(c is Transform)) fixedRefs += Remap(c, map, tpl.transform);
                log.AppendLine($"~ {fixedRefs} references re-pointed to {character.name}");

                // 5. (2026-11-21) components the character already had: fill references left empty by an older run
                //    (e.g. root scripts pointing into Internal Components), and give helper objects the template's layer
                //    (triggers like Player Core / Lock on Target belong on Ignore Raycast, not Animal).
                var addedDst = new HashSet<Component>(added.Select(a => a.dst));
                int filled = 0, relayered = 0;
                foreach (var kv in map)
                {
                    if (kv.Value == null || IsUnderCopied(kv.Key, copiedRoots)) continue;
                    // parts on the template's root layer (Player) follow THIS character's root layer instead
                    int wantLayer = kv.Key.gameObject.layer == tpl.layer ? character.layer : kv.Key.gameObject.layer;
                    if (kv.Key != tpl.transform && kv.Value.gameObject.layer != wantLayer)
                    { kv.Value.gameObject.layer = wantLayer; relayered++; }
                    foreach (var src in kv.Key.GetComponents<Component>())
                    {
                        if (src == null || SkipTypes.Contains(src.GetType()) || src is Renderer) continue;
                        var srcAll = kv.Key.GetComponents(src.GetType()); var dstAll = kv.Value.GetComponents(src.GetType());
                        int idx = Array.IndexOf(srcAll, src);
                        if (idx < 0 || idx >= dstAll.Length || addedDst.Contains(dstAll[idx])) continue;
                        filled += FillEmptyRefs(src, dstAll[idx], map, tpl.transform);
                    }
                }
                if (filled > 0) log.AppendLine($"~ {filled} empty references filled from the template");
                if (relayered > 0) log.AppendLine($"~ {relayered} objects set to the template's layer");

                type.After?.Invoke(character, log);
                return true;
            }
            finally { UnityEngine.Object.DestroyImmediate(tpl); }
        }

        /// <summary> True for the template's own body / clothes / weapons (never copied). Effect objects (particles, slash trail)
        /// are fine, so helper trees like "Internal Components" (Combat, Effects, Sounds, Interactions...) are copied. 2026-11-21 </summary>
        static bool IsBodyOrGear(Transform t, bool onRoot)
        {
            if (t.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0) return true;
            foreach (var mb in t.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && mb.GetType().Name is "MShootable" or "MMelee" or "MBow" or "MThrowable" or "MWeapon") return true;
            if (onRoot) return false;                      // root helper trees: particles / trail meshes are effects, not gear
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                if (!(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer)) return true;   // hats, props on bones
            return false;
        }

        /// <summary> Fills references that are EMPTY on the character but set on the template (an older run nulled refs to objects
        /// it had not copied yet). Never overwrites a set reference. </summary>
        static int FillEmptyRefs(Component src, Component dst, Dictionary<Transform, Transform> map, Transform tplRoot)
        {
            int n = 0;
            var sso = new SerializedObject(src); var dso = new SerializedObject(dst);
            var it = sso.GetIterator(); bool enter = true;
            while (it.Next(enter))
            {
                enter = it.propertyType == SerializedPropertyType.Generic && !(it.isArray && it.arraySize > 512);
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                var o = it.objectReferenceValue;
                Transform t = o is GameObject g ? g.transform : o is Component cc ? cc.transform : null;
                if (t == null || !(t == tplRoot || t.IsChildOf(tplRoot))) continue;
                var dp = dso.FindProperty(it.propertyPath);
                if (dp == null || dp.propertyType != SerializedPropertyType.ObjectReference || dp.objectReferenceValue != null) continue;
                if (!map.TryGetValue(t, out var nt) || nt == null) continue;
                UnityEngine.Object v;
                if (o is GameObject) v = nt.gameObject;
                else if (o is Transform) v = nt;
                else
                {
                    var same = nt.GetComponents(o.GetType()); int idx = Array.IndexOf(t.GetComponents(o.GetType()), o);
                    v = idx >= 0 && idx < same.Length ? same[idx] : same.FirstOrDefault();
                }
                if (v == null) continue;
                dp.objectReferenceValue = v; n++;
            }
            if (n > 0) dso.ApplyModifiedPropertiesWithoutUndo();
            return n;
        }

        static bool IsUnderCopied(Transform t, List<(Transform tplObj, Transform newObj)> copied)
        {
            foreach (var (o, _) in copied) if (t == o || t.IsChildOf(o)) return true;
            return false;
        }

        /// <summary> A skeleton bone the Avatar doesn't map (fingers / twist bones of the template's own model). </summary>
        static bool IsUnmappedBone(Transform t, Animator a)
        {
            var smr = a.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var s in smr) if (s.bones != null && Array.IndexOf(s.bones, t) >= 0) return true;
            return false;
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        static void MapByPath(Transform from, Transform to, Dictionary<Transform, Transform> map)
        {
            map[from] = to;
            for (int i = 0; i < from.childCount && i < to.childCount; i++) MapByPath(from.GetChild(i), to.GetChild(i), map);
        }

        static int Remap(Component c, Dictionary<Transform, Transform> map, Transform tplRoot)
        {
            int n = 0;
            var so = new SerializedObject(c);
            var it = so.GetIterator();
            bool enter = true;
            while (it.Next(enter))
            {
                enter = it.propertyType == SerializedPropertyType.Generic && !(it.isArray && it.arraySize > 512);
                if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                var o = it.objectReferenceValue;
                Transform t = o is GameObject g ? g.transform : o is Component cc ? cc.transform : null;
                if (t == null || !(t == tplRoot || t.IsChildOf(tplRoot))) continue;
                if (!map.TryGetValue(t, out var nt) || nt == null) { it.objectReferenceValue = null; n++; continue; }
                if (o is GameObject) it.objectReferenceValue = nt.gameObject;
                else if (o is Transform) it.objectReferenceValue = nt;
                else
                {
                    var same = nt.GetComponents(o.GetType());
                    var src = t.GetComponents(o.GetType());
                    int idx = Array.IndexOf(src, o);
                    it.objectReferenceValue = idx >= 0 && idx < same.Length ? same[idx] : same.FirstOrDefault();
                }
                n++;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return n;
        }

        // ================================================================== Survivor weapons (optional), 2026-11-20
        // Melee / Ranged: pick a weapon TYPE (= a sub-folder of -Weapon/-Melee or -Weapon/-Ranged; a random weapon from it
        // per character) OR drop a weapon prefab in (wins over the type). Left on "(keep current)" = nothing changes.
        // Written into WeaponLoadout (melee / ranged) and the Malbers holsters via WeaponLoadout.Apply().
        public const string MeleeRoot = "Assets/-Weapon/-Melee", RangedRoot = "Assets/-Weapon/-Ranged";   // was -Firearms (renamed by Sean 2026-11-21)
        public static string MeleeType, RangedType;                            // null = keep current
        public static MalbersAnimations.Weapons.MWeapon MeleePrefab, RangedPrefab;
        int meleeIdx, rangedIdx;
        static readonly Dictionary<string, List<string>> typeCache = new();

        /// <summary> Weapon types = sub-folders (any depth) that hold weapon prefabs of that kind. New folders show up by themselves. </summary>
        public static List<string> WeaponTypes(string root, bool melee) =>
            AssetDatabase.FindAssets("t:Prefab", new[] { root }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => IsKind(AssetDatabase.LoadAssetAtPath<GameObject>(p), melee))
                .Select(p => Path.GetDirectoryName(p).Replace('\\', '/').Substring(root.Length).TrimStart('/'))
                .Where(s => s.Length > 0).Distinct().OrderBy(s => s).ToList();

        /// <summary> Weapon component of a dropped object: prefab asset or scene copy (-> its prefab when it has one), root or child. </summary>
        static MalbersAnimations.Weapons.MWeapon ResolveWeapon(GameObject g)
        {
            if (g == null) return null;
            var w = g.GetComponent<MalbersAnimations.Weapons.MWeapon>();
            if (w == null) w = g.GetComponentInChildren<MalbersAnimations.Weapons.MWeapon>(true);
            if (w == null) return null;
            if (!EditorUtility.IsPersistent(w)) { var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(w); if (src != null) w = src; }
            return w;
        }

        static bool IsKind(GameObject g, bool melee)
        {
            if (g == null) return false;
            var w = g.GetComponent<MalbersAnimations.Weapons.MWeapon>();
            return w != null && (w is MalbersAnimations.Weapons.MMelee) == melee;
        }

        static string Pretty(string folder) => folder.Replace("-", "").Trim();

        void WeaponGUI()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Weapons (optional)", EditorStyles.boldLabel);
            WeaponRow("Melee Weapon", MeleeRoot, true, ref meleeIdx, ref MeleeType, ref MeleePrefab);
            WeaponRow("Ranged Weapon", RangedRoot, false, ref rangedIdx, ref RangedType, ref RangedPrefab);
        }

        static void WeaponRow(string label, string root, bool melee, ref int idx, ref string type, ref MalbersAnimations.Weapons.MWeapon prefab)
        {
            if (!typeCache.TryGetValue(root, out var types)) typeCache[root] = types = WeaponTypes(root, melee);   // re-read when the window opens
            var names = new List<string> { "(keep current)" }; names.AddRange(types.Select(t => "Random " + Pretty(t)));
            using (new EditorGUILayout.HorizontalScope())
            {
                idx = Mathf.Clamp(EditorGUILayout.Popup(label, idx, names.ToArray()), 0, names.Count - 1);
                // (Claude 2026-12-01) GameObject field: takes a weapon prefab, a weapon in the scene / in a character's hand
                // (mapped back to its prefab), or a prefab whose MWeapon sits on a child. Was MWeapon-only and assets-only.
                var picked = EditorGUILayout.ObjectField(prefab != null ? prefab.gameObject : null, typeof(GameObject), true, GUILayout.Width(150)) as GameObject;
                var newPrefab = ResolveWeapon(picked);
                if (picked != null && newPrefab == null) Debug.LogWarning($"{picked.name} has no Malbers weapon component (MMelee / MShootable / MBow): rig it first");
                if (picked == null || newPrefab != null) prefab = newPrefab;
            }
            if (prefab != null && !IsKind(prefab.gameObject, melee)) { Debug.LogWarning($"{prefab.name} is not a {(melee ? "melee" : "ranged")} weapon"); prefab = null; }
            type = idx == 0 ? null : types[idx - 1];
            if (prefab != null) EditorGUILayout.LabelField(" ", $"uses {prefab.name} (prefab wins over the type)", EditorStyles.miniLabel);
        }

        static MalbersAnimations.Weapons.MWeapon PickWeapon(string root, string type, MalbersAnimations.Weapons.MWeapon prefab, bool melee)
        {
            if (prefab != null) return prefab;
            if (string.IsNullOrEmpty(type)) return null;
            var all = AssetDatabase.FindAssets("t:Prefab", new[] { root + "/" + type }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetDirectoryName(p).Replace('\\', '/') == root + "/" + type)          // that folder only
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(g => IsKind(g, melee)).ToList();
            return all.Count == 0 ? null : all[UnityEngine.Random.Range(0, all.Count)].GetComponent<MalbersAnimations.Weapons.MWeapon>();
        }

        /// <summary> Puts a copy of the weapon prefab under the Right Hand bone (bows: Left Hand) and returns it, so the
        /// loadout uses that copy (Malbers then does not spawn a second one). Same prefab already in the hand = reused.
        /// The copy the loadout used before is replaced (only that one: other things in the hand are left alone). </summary>
        static MalbersAnimations.Weapons.MWeapon PlaceInHand(GameObject go, MalbersAnimations.Weapons.MWeapon asset, MalbersAnimations.Weapons.MWeapon current, StringBuilder log)
        {
            var anim = go.GetComponentInChildren<Animator>(true);
            bool bow = asset is MalbersAnimations.Weapons.MBow;
            var hand = anim != null && anim.isHuman ? anim.GetBoneTransform(bow ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand) : null;
            if (hand == null) { log.AppendLine("! Weapons: no hand bone, using the prefab directly"); return asset; }
            foreach (var w in hand.GetComponentsInChildren<MalbersAnimations.Weapons.MWeapon>(true))
                if (PrefabUtility.GetCorrespondingObjectFromSource(w) == asset) { log.AppendLine($"~ {asset.name} already in {hand.name}"); return w; }
            if (current != null && !EditorUtility.IsPersistent(current) && current.transform.IsChildOf(go.transform))
            { log.AppendLine($"- old {current.name} removed from {current.transform.parent?.name} (replaced)"); UnityEngine.Object.DestroyImmediate(current.gameObject); }
            // (Claude 2026-12-01) scene weapon with no prefab: use it as is when it is already on this character, else clone it.
            if (!EditorUtility.IsPersistent(asset) && asset.transform.IsChildOf(go.transform)) { log.AppendLine($"~ {asset.name} (scene weapon) used where it is"); return asset; }
            var srcRoot = EditorUtility.IsPersistent(asset) ? asset.transform.root.gameObject : asset.gameObject;   // MWeapon may sit on a child
            var copy = EditorUtility.IsPersistent(asset) ? (GameObject)PrefabUtility.InstantiatePrefab(srcRoot, hand) : UnityEngine.Object.Instantiate(srcRoot, hand);
            var cw = copy.GetComponentInChildren<MalbersAnimations.Weapons.MWeapon>(true);
            // grip: fitted from the same kind of weapon Fran carries (her Weapon Loadout), see FitGrip. Bows keep their own.
            var (reference, refPose) = bow ? (null, default) : FranReference(asset);
            var off = bow ? cw.LeftHandOffset : cw.RightHandOffset;
            if (reference != null)
            {
                string how = "same weapon, Fran's exact grip";
                if (Source(reference) == asset) { off = refPose; }
                else off = FitGrip(asset, reference, refPose, off.Scale, out how);
                if (bow) cw.LeftHandOffset = off; else cw.RightHandOffset = off;      // instance override only, the weapon prefab is untouched
                EditorUtility.SetDirty(cw);
                log.AppendLine($"+ {asset.name} copy under {hand.name}, grip fitted from Fran's {reference.name} ({how})");
            }
            else log.AppendLine($"+ {asset.name} copy under {hand.name} (its own hand offset)");
            off.SetOffset(copy.transform);
            return cw;
        }

        static MalbersAnimations.Weapons.MWeapon Source(MalbersAnimations.Weapons.MWeapon w) =>
            EditorUtility.IsPersistent(w) && PrefabUtility.GetCorrespondingObjectFromSource(w) == null ? w : PrefabUtility.GetCorrespondingObjectFromOriginalSource(w) ?? w;

        /// <summary>
        /// Fran's reference for this weapon: the weapons placed in her Right Hand (their local transform there = the grip
        /// Sean set up by eye) plus her Weapon Loadout weapons (their Right Hand Offset). Best match: the same prefab, then
        /// one from the same weapon-type folder, then the one closest in length (same kind: melee / ranged).
        /// </summary>
        static (MalbersAnimations.Weapons.MWeapon, MalbersAnimations.TransformOffset) FranReference(MalbersAnimations.Weapons.MWeapon asset)
        {
            bool melee = asset is MalbersAnimations.Weapons.MMelee;
            var fran = AssetDatabase.LoadAssetAtPath<GameObject>(Types[0].TemplatePath);
            if (fran == null) return (null, default);
            var cands = new List<(MalbersAnimations.Weapons.MWeapon w, MalbersAnimations.TransformOffset pose)>();
            var anim = fran.GetComponentInChildren<Animator>(true);
            var hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (hand != null)
                foreach (var w in hand.GetComponentsInChildren<MalbersAnimations.Weapons.MWeapon>(true))
                    if (w.transform.parent == hand && IsKind(w.gameObject, melee) && !(w is MalbersAnimations.Weapons.MBow))
                        cands.Add((w, new MalbersAnimations.TransformOffset(w.transform)));
            var lo = fran.GetComponent<ParadiZe.Combat.WeaponLoadout>();
            if (lo != null)
                foreach (var w in new[] { lo.melee, lo.ranged })
                    if (w != null && IsKind(w.gameObject, melee) && !cands.Any(c => Source(c.w) == Source(w))) cands.Add((w, w.RightHandOffset));
            if (cands.Count == 0) return (null, default);

            var same = cands.FirstOrDefault(c => Source(c.w) == asset);
            if (same.w != null) return same;
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(asset));
            var inFolder = cands.Where(c => Path.GetDirectoryName(AssetDatabase.GetAssetPath(Source(c.w))) == folder).ToList();
            var pool = inFolder.Count > 0 ? inFolder : cands;
            float len = Length(asset.transform);
            return pool.OrderBy(c => Mathf.Abs(Mathf.Log(Mathf.Max(Length(c.w.transform), 1e-3f) / Mathf.Max(len, 1e-3f)))).First();
        }

        static float Length(Transform t) { var v = Verts(t); if (v.Count == 0) return 0; var s = Bound(v).size; return Mathf.Max(s.x, Mathf.Max(s.y, s.z)); }

        /// <summary>
        /// Hand offset for a new weapon, copied from how Fran holds her reference weapon (2026-11-20, Sean: "use Fran's
        /// weapon position"). Both meshes are measured in their own local space: the long axis (handle -> tip / stock ->
        /// muzzle) of the new weapon is turned onto the reference's long axis, and the hand sits at the same fraction
        /// along it (and the same side offset, scaled by thickness). The axis direction is chosen so the thick / thin
        /// ends match the reference (blade vs handle, stock vs barrel).
        /// </summary>
        static MalbersAnimations.TransformOffset FitGrip(MalbersAnimations.Weapons.MWeapon w, MalbersAnimations.Weapons.MWeapon reference, MalbersAnimations.TransformOffset r, Vector3 scale, out string how)
        {
            var res = new MalbersAnimations.TransformOffset(1) { Scale = scale };
            var rv = Verts(reference.transform); var nv = Verts(w.transform);
            if (rv.Count < 8 || nv.Count < 8) { how = "no mesh, reference offset"; res.Position = r.Position; res.Rotation = r.Rotation; return res; }
            Bounds rb = Bound(rv), nb = Bound(nv);
            int ra = LongAxis(rb.size), na = LongAxis(nb.size);
            Vector3 rAxis = Axis(ra), nAxis = Axis(na);
            float lenRatio = nb.size[na] / Mathf.Max(rb.size[ra], 1e-4f);
            if (!(w is MalbersAnimations.Weapons.MMelee) && (lenRatio > 2f || lenRatio < 0.5f))
            {   // a pistol grip says nothing about a rifle grip: keep the weapon's own offset
                how = $"too different in size ({lenRatio:0.0}x), kept its own offset; give Fran a tuned long gun to fit from";
                return w.RightHandOffset;
            }

            // hand origin in the reference weapon's local space
            Quaternion rq = Quaternion.Euler(r.Rotation);
            Vector3 rs = Safe(r.Scale);
            Vector3 grip = Div(Quaternion.Inverse(rq) * -r.Position, rs);
            float t = Mathf.Clamp((grip[ra] - rb.min[ra]) / Mathf.Max(rb.size[ra], 1e-4f), -0.5f, 1.5f);   // the hand can sit just outside the mesh (pistol grip)
            Vector3 side = grip - rb.center; side[ra] = 0;

            // which way the new weapon's axis must point so its thick end matches the reference's
            bool refThickAtMax = EndSpread(rv, rb, ra, true) > EndSpread(rv, rb, ra, false);
            bool newThickAtMax = EndSpread(nv, nb, na, true) > EndSpread(nv, nb, na, false);
            bool flip = refThickAtMax != newThickAtMax;
            Vector3 nAxisSigned = flip ? -nAxis : nAxis;
            Quaternion m = Quaternion.FromToRotation(nAxisSigned, rAxis);          // new local -> reference local
            if (flip && na == ra) m = Quaternion.AngleAxis(180f, Axis((na + 1) % 3));   // keep it a clean half turn

            float thick = Mathf.Clamp((Thickness(nb.size, na)) / Mathf.Max(Thickness(rb.size, ra), 1e-4f), 0.5f, 2f);
            float tn = flip ? 1f - t : t;
            Vector3 gripNew = nb.center + Quaternion.Inverse(m) * side * thick;
            gripNew[na] = nb.min[na] + tn * nb.size[na];

            Quaternion q = rq * m;
            res.Rotation = q.eulerAngles;
            res.Position = -(q * Vector3.Scale(Safe(scale), gripNew));
            how = $"grip {t:0.00} along {"XYZ"[na]}{(flip ? ", flipped" : "")}";
            return res;
        }

        static List<Vector3> Verts(Transform root)
        {
            var list = new List<Vector3>();
            Matrix4x4 toRoot = root.worldToLocalMatrix;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                AddVerts(mf.sharedMesh, toRoot * mf.transform.localToWorldMatrix, list);
            foreach (var sm in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                AddVerts(sm.sharedMesh, toRoot * sm.transform.localToWorldMatrix, list);
            return list;
        }

        static void AddVerts(Mesh mesh, Matrix4x4 m, List<Vector3> list)
        {
            if (mesh == null) return;
            Vector3[] v;
            try { v = mesh.vertices; } catch { v = null; }
            if (v == null || v.Length == 0)
            {   // unreadable mesh: its bounds corners
                var b = mesh.bounds; v = new Vector3[8];
                for (int i = 0; i < 8; i++) v[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            }
            int step = Mathf.Max(1, v.Length / 4000);
            for (int i = 0; i < v.Length; i += step) list.Add(m.MultiplyPoint3x4(v[i]));
        }

        static Bounds Bound(List<Vector3> v) { var b = new Bounds(v[0], Vector3.zero); foreach (var p in v) b.Encapsulate(p); return b; }
        static int LongAxis(Vector3 s) => s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
        static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;
        static float Thickness(Vector3 s, int a) { float sum = 0; for (int i = 0; i < 3; i++) if (i != a) sum += s[i]; return sum * 0.5f; }
        static Vector3 Safe(Vector3 s) => new(Mathf.Abs(s.x) < 1e-4f ? 1 : s.x, Mathf.Abs(s.y) < 1e-4f ? 1 : s.y, Mathf.Abs(s.z) < 1e-4f ? 1 : s.z);
        static Vector3 Div(Vector3 a, Vector3 b) => new(a.x / b.x, a.y / b.y, a.z / b.z);

        /// <summary> Average distance from the long axis of the vertices in the last 15% at one end (how thick that end is). </summary>
        static float EndSpread(List<Vector3> v, Bounds b, int a, bool maxEnd)
        {
            float lo = b.min[a], len = b.size[a], sum = 0; int n = 0;
            foreach (var p in v)
            {
                float f = (p[a] - lo) / Mathf.Max(len, 1e-4f);
                if (maxEnd ? f < 0.85f : f > 0.15f) continue;
                var d = p - b.center; d[a] = 0; sum += d.magnitude; n++;
            }
            return n == 0 ? 0 : sum / n;
        }

        static void ApplyWeapons(GameObject go, StringBuilder log)
        {
            var m = PickWeapon(MeleeRoot, MeleeType, MeleePrefab, true);
            var r = PickWeapon(RangedRoot, RangedType, RangedPrefab, false);
            if (m == null && r == null) { if (MeleeType != null || RangedType != null) log.AppendLine("! Weapons: no weapon found for the chosen type"); return; }
            var lo = go.GetComponent<ParadiZe.Combat.WeaponLoadout>();
            if (lo == null) { log.AppendLine("! Weapons: no Weapon Loadout on the character, weapons not set"); return; }
            if (m != null) { lo.melee = PlaceInHand(go, m, lo.melee, log); log.AppendLine("~ Melee weapon -> " + m.name); }
            if (r != null) { lo.ranged = PlaceInHand(go, r, lo.ranged, log); log.AppendLine("~ Ranged weapon -> " + r.name); }
            if (lo.weaponManager == null) lo.weaponManager = go.GetComponent<MalbersAnimations.MWeaponManager>();
            lo.Apply();                                                   // also shows them in the Malbers holsters
            EditorUtility.SetDirty(lo); if (lo.weaponManager) EditorUtility.SetDirty(lo.weaponManager);
        }

        // ================================================================== per-type extra steps
        static void SurvivorAfter(GameObject go, StringBuilder log)
        {
            EnsureMomentum(go, log);
            AI.Vision.TargetPoints.Ensure(go.transform);
            EnsureVisionCone(go, log);
            EnsureDurability(go, log);
            ParadiZe.Combat.EditorTools.GrabSetup.AddTo(go, log);       // infected grabs / bites: Survivor Grabbed + Grab Stats + Grabbed layer (2026-11-20)
            ParadiZe.Combat.EditorTools.HeadshotSetup.AddTo(go, log);   // rifle headshot knockdown (mode 121 + SurvivorHeadshot)
            ParadiZe.Combat.EditorTools.WeaponCarrySetup.AddTo(go, log); // stored weapons on back / belt by type (2026-11-22)
            {   // squad switching (2026-11-20): input scripts that only the player (squad leader) runs
                var poi = go.GetComponent<ParadiZe.Combat.PlayerOnlyInputs>();
                if (poi == null) { poi = go.AddComponent<ParadiZe.Combat.PlayerOnlyInputs>(); log.AppendLine("+ Player Only Inputs"); }
                int n = poi.AutoFill();
                if (n > 0) log.AppendLine("  Player Only Inputs: listed " + n + " input scripts");
            }
            if (go.GetComponentInChildren<ParadiZe.Combat.AIGunner>(true) == null)
            {   // AI shooting + cover (2026-11-20): used when this character is AI with a gun drawn
                go.AddComponent<ParadiZe.Combat.AIGunner>(); log.AppendLine("+ AI Gunner (AI aims / shoots guns, takes cover behind any object)");
            }
            if (go.GetComponentInChildren<ParadiZe.Combat.AmmoStats>(true) == null)
            {   // ammo stat (2026-11-21): spare rounds per gun + low-ammo rule (AI prefers melee when low)
                go.AddComponent<ParadiZe.Combat.AmmoStats>(); log.AppendLine("+ Ammo Stats (start ammo, low-ammo melee rule for AI)");
            }
            EnsureBody<ParadiZe.Combat.AnimatorFreezeGuard>(go, log, "Animator Freeze Guard (un-freezes a stuck hit stop)");
            EnsureBody<ParadiZe.Combat.HeadPitchLimiter>(go, log, "Head Pitch Limiter (head max 35 down / 40 up after IK)");
            EnsureBody<ParadiZe.Combat.PoseCapsule>(go, log, "Pose Capsule (capsule follows crouch / prone / lying)");
            EnsureBody<ParadiZe.Interact.DoorOpenerIK>(go, log, "Door Opener IK (hand reaches the handle before a door opens)"); // doors 2026-11-26
            EnsureBody<ParadiZe.Combat.DownedBodyLock>(go, log, "Downed Body Lock (dead / knocked-out bodies stay put when hit or bumped)"); // 2026-11-30
            ApplyWeapons(go, log);                                          // optional melee / ranged pick (2026-11-20)
            EnsureLoveHate(go, log, null);                                  // factions / emotions / deeds (2026-11-22): own-name faction, else faction 0 (player group)
            EnsureFire(go, log, false);                                      // standing-in-fire damage (Sarge 2026-11-24)
            ParadiZe.Audio.EditorTools.FootstepSetup.AddTo(go, log, false); // surface footstep sounds + noise the infected hear (2026-12-01)
            log.AppendLine("~ Target Points checked. NOTE: only ONE character may be the player: PlayerInput / MInputLink copied from Fran " +
                           "are fine for the player, remove them on AI survivors.");
        }

        // Vision Cone (AI sight, replaces the old Add Vision Cone To Selected menu), 2026-11-19
        static void EnsureVisionCone(GameObject go, StringBuilder log)
        {
            if (go.GetComponent<AI.Vision.VisionCone>() != null) { log.AppendLine("~ Vision Cone already there"); return; }
            go.AddComponent<AI.Vision.VisionCone>().WireLayers();
            log.AppendLine("+ Vision Cone (layers auto-wired)");
        }

        static void EnsureBody<T>(GameObject go, StringBuilder log, string what) where T : Component
        {
            if (go.GetComponent<T>() != null) { log.AppendLine("~ " + what + " already there"); return; }
            go.AddComponent<T>(); log.AppendLine("+ " + what);
        }

        // Durability (bullet Penetration Power lost on hit), 2026-11-19
        static void EnsureDurability(GameObject go, StringBuilder log)
        {
            if (go.GetComponent<ParadiZe.Combat.Durability>() != null) { log.AppendLine("~ Durability already there"); return; }
            go.AddComponent<ParadiZe.Combat.Durability>().durability = 1f;
            log.AppendLine("+ Durability 1 (bullets lose 1 Penetration Power going through this body)");
        }

        // Momentum (fight-advantage meter + side / back / status damage bonus), 2026-11-19
        static void EnsureMomentum(GameObject go, StringBuilder log)
        {
            var have = go.GetComponent<ParadiZe.Combat.Advantage.Momentum>();
            if (have != null) { ParadiZe.Combat.Advantage.EditorTools.MomentumSetup.SetStageFromPath(have); log.AppendLine("~ Momentum (Threat Level / Combat Prowess / Traits) already there, stage " + have.infectedStage); return; }
            var m = go.AddComponent<ParadiZe.Combat.Advantage.Momentum>();
            ParadiZe.Combat.Advantage.EditorTools.MomentumSetup.SetStageFromPath(m);
            log.AppendLine("+ Momentum with Threat Level / Combat Prowess / Traits slots (stage " + m.infectedStage + ")");
        }

        // Infected Group Member (packs / hordes, InfectedGroups enum), 2026-11-19
        static void EnsureGroupMember(GameObject go, StringBuilder log)
        {
            if (go.GetComponent<ParadiZe.Infected.Horde.InfectedGroupMember>() != null) { log.AppendLine("~ Infected Group Member already there"); return; }
            go.AddComponent<ParadiZe.Infected.Horde.InfectedGroupMember>();
            log.AppendLine("+ Infected Group Member (joins packs / hordes, numbers in Resources/Horde Balance)");
        }

        // ================================================================== Love/Hate (factions, emotions, deeds), 2026-11-22
        public const string FactionDatabasePath = "Assets/-Data/-Faction/New Faction Database.asset";

        /// <summary> Every Love/Hate character component (Sean: "add all those including the optional"). A new Faction Member
        /// gets the faction named here; an existing one keeps its faction. Gossip / Greeting / Aura need a trigger collider,
        /// so they sit on a child "Love Hate Triggers" (sphere trigger, Ignore Raycast layer). </summary>
        static void EnsureLoveHate(GameObject go, StringBuilder log, string faction)
        {
            var db = AssetDatabase.LoadAssetAtPath<PixelCrushers.LoveHate.FactionDatabase>(FactionDatabasePath);
            var fm = go.GetComponent<PixelCrushers.LoveHate.FactionMember>();
            // 2026-11-22: a character with its own faction in the database (Sab, Bex, Fran...) gets that one (its group = Parent).
            // Matches the object name, ignoring " (1)", "Model", "Armor" etc. (longest faction name the object name starts with).
            int own = OwnFaction(db, go.name);
            if (fm == null)
            {
                fm = go.AddComponent<PixelCrushers.LoveHate.Wrappers.FactionMember>();
                fm.factionDatabase = db;
                int id = own >= 0 ? own : faction == null ? 0 : db != null ? db.GetFactionID(faction) : -1;
                if (db != null && id < 0) { id = db.CreateNewFaction(faction, "Added by Character Setup"); EditorUtility.SetDirty(db); AssetDatabase.SaveAssets(); log.AppendLine($"+ faction '{faction}' added to the Faction Database"); }
                fm.factionID = Mathf.Max(0, id);
                log.AppendLine($"+ Faction Member (faction {db?.GetFaction(fm.factionID)?.name})");
            }
            else
            {
                if (fm.factionDatabase == null) fm.factionDatabase = db;
                if (own >= 0 && fm.factionID == 0 && own != 0) { fm.factionID = own; log.AppendLine($"~ Faction Member -> own faction {db.GetFaction(own).name}"); }
            }
            int n = 0;
            n += Lh<PixelCrushers.LoveHate.EmotionalState, PixelCrushers.LoveHate.Wrappers.EmotionalState>(go);
            n += Lh<PixelCrushers.LoveHate.Traits, PixelCrushers.LoveHate.Wrappers.Traits>(go);
            n += Lh<PixelCrushers.LoveHate.DeedReporter, PixelCrushers.LoveHate.Wrappers.DeedReporter>(go);
            n += Lh<PixelCrushers.LoveHate.FactionMemberEvents, PixelCrushers.LoveHate.Wrappers.FactionMemberEvents>(go);
            n += Lh<PixelCrushers.LoveHate.FactionMemberSaver, PixelCrushers.LoveHate.Wrappers.FactionMemberSaver>(go);
            n += Lh<PixelCrushers.LoveHate.DeedEvaluationOverrides, PixelCrushers.LoveHate.Wrappers.DeedEvaluationOverrides>(go);
            n += Lh<PixelCrushers.LoveHate.DeedReactionEvents, PixelCrushers.LoveHate.Wrappers.DeedReactionEvents>(go);
            n += Lh<PixelCrushers.LoveHate.StabilizePAD, PixelCrushers.LoveHate.Wrappers.StabilizePAD>(go);
            n += Lh<PixelCrushers.LoveHate.CanSeeAdvanced, PixelCrushers.LoveHate.Wrappers.CanSeeAdvanced>(go);
            var trig = go.transform.Find("Love Hate Triggers");
            if (trig == null)
            {
                trig = new GameObject("Love Hate Triggers").transform; trig.SetParent(go.transform, false);
                trig.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
                var sc = trig.gameObject.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 4f; sc.center = Vector3.up;
                log.AppendLine("+ Love Hate Triggers child (4 m sphere trigger, Ignore Raycast)");
            }
            n += Lh<PixelCrushers.LoveHate.AuraTrigger, PixelCrushers.LoveHate.Wrappers.AuraTrigger>(trig.gameObject);
            n += Lh<PixelCrushers.LoveHate.GossipTrigger, PixelCrushers.LoveHate.Wrappers.GossipTrigger>(trig.gameObject);
            n += Lh<PixelCrushers.LoveHate.GreetingTrigger, PixelCrushers.LoveHate.Wrappers.GreetingTrigger>(trig.gameObject);
            log.AppendLine(n > 0 ? $"+ {n} Love/Hate components (emotions, traits, deeds, events, saver, overrides, reactions, stabilize, sight, aura / gossip / greeting)" : "~ Love/Hate components already there");
        }

        static int OwnFaction(PixelCrushers.LoveHate.FactionDatabase db, string objName)
        {
            if (db == null) return -1;
            string n = objName.Trim().ToLowerInvariant();
            var best = db.factions.Where(f => !string.IsNullOrWhiteSpace(f.name) && !(f.description ?? "").Contains("(Parent)")
                                              && n.StartsWith(f.name.Trim().ToLowerInvariant()))
                                  .OrderByDescending(f => f.name.Length).FirstOrDefault();
            return best != null ? best.id : -1;
        }

        static int Lh<TBase, TAdd>(GameObject g) where TBase : Component where TAdd : TBase
        {
            if (g.GetComponent<TBase>() != null) return 0;
            g.AddComponent<TAdd>(); return 1;
        }

        static void InfectedAfter(GameObject go, StringBuilder log)
        {
            // 2026-12-08: no Love/Hate on infected (Sean: "they don't have memories"); was EnsureLoveHate(go, log, "Infected")
            EnsureMomentum(go, log);
            AI.Vision.TargetPoints.Ensure(go.transform);
            EnsureVisionCone(go, log);
            EnsureDurability(go, log);
            EnsureBody<ParadiZe.Combat.PoseCapsule>(go, log, "Pose Capsule (capsule follows crawling / knockdown / feeding)");
            EnsureGroupMember(go, log);
            EnsureFire(go, log, true);                                       // catch fire + spread + DoT (Sarge 2026-11-24)
            ParadiZe.Audio.EditorTools.FootstepSetup.AddTo(go, log, true);  // surface footstep sounds, no noise (2026-12-01)
            ParadiZe.Combat.EditorTools.GrabSetup.AddTo(go, log);       // Grab Stats + Grabbing / GrabSpeed on the controller (2026-11-20)
            // Gun headshots (2026-11-19): need a ragdoll MDamageable on the head bone (RagdollDeathSwitch) + Head Shot state in InfectedController
            var hsAnim = go.GetComponentInChildren<Animator>();
            var headBone = hsAnim != null && hsAnim.isHuman ? hsAnim.GetBoneTransform(HumanBodyBones.Head) : null;
            if (go.GetComponent<ParadiZe.Combat.RagdollDeathSwitch>() == null) log.AppendLine("! Headshots: no RagdollDeathSwitch (run the Infected Ragdoll Setup)");
            else if (headBone == null || headBone.GetComponent<MalbersAnimations.MDamageable>() == null) log.AppendLine("! Headshots: head bone has no MDamageable hitbox (run the Infected Ragdoll Setup)");
            else log.AppendLine("~ Headshots ready (head bone hitbox found)");
            var ib = go.GetComponent<InfectedBehavior>();
            if (ib != null) { ib.FindHitboxes(); log.AppendLine($"~ InfectedBehavior hitboxes: {ib.Hitboxes.Count}"); }
            // Type rules (Resources/Infected Type Rules, by Definition), 2026-11-19
            if (ib != null)
            {
                ib.ApplyTypeRule();
                var r = ib.TypeRule;
                log.AppendLine($"~ Type rule {ib.Definition}: walk {(r.canWalk ? "x" + r.walkSpeedScale : "no")}, run {(r.canRun ? "yes" : "no")}" +
                               $"{(r.crawlOnly ? ", crawl only (Can Walk off)" : "")}{(r.stationary ? ", stationary" : "")}{(r.conceal != InfectedConceal.None ? ", disguise " + r.conceal : "")}");
            }
            var rds = go.GetComponent<ParadiZe.Combat.RagdollDeathSwitch>();
            if (rds != null)
            {
                rds.bones = go.GetComponentsInChildren<Rigidbody>(true).Where(r => r.gameObject != go).ToList();
                var anim = go.GetComponentInChildren<Animator>();
                rds.hips = anim != null ? anim.GetBoneTransform(HumanBodyBones.Hips)?.GetComponent<Rigidbody>() : null;
                log.AppendLine($"~ RagdollDeathSwitch: {rds.bones.Count} bones");
            }
        }

        // Ignis fire damage / catch-fire (Sarge 2026-11-24, Sean t934u).
        // Survivors get Fire Damage only (standing in fire). Infected also get a FlammableObject
        // and a single body-sized trigger box so they can ignite, burn, take DoT, and spread fire.
        // One box only: leaving FlammableObject.flammableColliders empty would use every ragdoll BoxCollider.
        public static void EnsureFire(GameObject go, StringBuilder log, bool canCatchFire)
        {
            var fd = go.GetComponent<ParadiZe.Combat.FireDamage>();
            if (fd == null)
            {
                fd = go.AddComponent<ParadiZe.Combat.FireDamage>();
                fd.damagePerSecond = 10f;
                log.AppendLine("+ Fire Damage (10/s while standing in fire or burning)");
            }
            else log.AppendLine("~ Fire Damage already there");

            if (!canCatchFire) return;

            var flam = go.GetComponent<FlammableObject>();
            if (flam == null)
            {
                flam = go.AddComponent<FlammableObject>();
                log.AppendLine("+ Flammable Object (can catch and spread fire)");
            }
            else log.AppendLine("~ Flammable Object already there");

            flam.setThisOnFireOnStart = false;
            flam.onFire = false;
            flam.useMeshFire = false;
            flam.deleteAfterBurnout = false;
            flam.enableMaterialAnimation = false;
            flam.ignitionTime = 0.5f;
            flam.fireCrawlSpeed = 1f;
            flam.maxSpread = 10000f;
            flam.flameCatchAreaAddition = new Vector3(0.4f, 0.4f, 0.4f);
            flam.burnOutStart_s = 60f;
            flam.burnOutLength_s = 20f;
            flam.flameLength = 2f;
            flam.isReignitable = FlammableObject.ReIgnitable.No;
            flam.fireSpread = 0f;
            flam.onFireTimer = 0f;

            const string volName = "Ignis Fire Volume";
            var volT = go.transform.Find(volName);
            if (volT == null)
            {
                var vol = new GameObject(volName);
                Undo.RegisterCreatedObjectUndo(vol, "Ignis Fire Volume");
                vol.transform.SetParent(go.transform, false);
                vol.layer = go.layer;
                volT = vol.transform;
                log.AppendLine("+ Ignis Fire Volume (one body box for Ignis flames)");
            }
            var box = volT.GetComponent<BoxCollider>();
            if (box == null) box = volT.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            var cap = go.GetComponent<CapsuleCollider>();
            if (cap != null)
            {
                box.center = cap.center;
                float w = cap.radius * 2f;
                box.size = cap.direction == 0 ? new Vector3(cap.height, w, w)
                         : cap.direction == 2 ? new Vector3(w, w, cap.height)
                         : new Vector3(w, cap.height, w);
            }
            else
            {
                box.center = new Vector3(0f, 0.9f, 0f);
                box.size = new Vector3(0.6f, 1.8f, 0.6f);
            }
            flam.flammableColliders = new System.Collections.Generic.List<BoxCollider> { box };
            EditorUtility.SetDirty(flam);
            EditorUtility.SetDirty(go);
        }
    }
}
#endif