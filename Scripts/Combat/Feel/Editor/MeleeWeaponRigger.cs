// ParadiZe melee weapon rigger (Claude 2026-11-19). Menu: ParadiZe > Combat > Feel > Rig Melee Prefabs From Katana.
// Turns the plain model prefabs in Assets/-Weapon/-Melee (MeshFilter + MeshRenderer only) into Malbers melee weapons,
// using Katana.003 as the template, then adds Melee Feel tuned per type. Prefabs that already have an MWeapon are skipped.
//   - MMelee + AudioSource copied from Katana.003 (damage, force, hit layers, stance...), new unique index
//   - Weapon type / holster by folder: Katanas = Katana (110, right hip); Knives, Bats = Melee (100); Axes, Hammers = 2HandAxe (102);
//     Spears = Spear (101). Bats / axes / hammers / spears go on Back Holster 1.
//   - Hand + holster offsets: Katana.003's offsets re-aimed for this mesh. The handle end is guessed from the mesh (heads: the
//     thinner end; blades: the thicker end), the grip point is a fraction along it. A best guess - check grips in Play.
//   - "Attack Collider" (BoxCollider + TriggerProxy) sized to the striking part, "Hit Effect" particle (copies of the Katana's)
//   - Melee Feel: trail on the tip, tier lists, hit stop scale + trail look per type
// Every prefab is copied to _backups/melee-rig-<date>/ first. Nothing is removed from any prefab.
using System.Collections.Generic;
using System.IO;
using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.Combat.Feel.EditorTools
{
    public static class MeleeWeaponRigger
    {
        const string Template = "Assets/-Weapon/-Melee/-Katanas/Katana.003.prefab";
        const string MelFolder = "Assets/-Weapon/-Melee";
        const string IdDir = "Assets/Malbers Animations/Common/Scriptable Assets/IDs/";

        enum Kind { Katana, Knife, Bat, Axe, Hammer, Spear }

        internal class Shape
        {
            public int axis;          // long axis (0 x, 1 y, 2 z) in the root's local space
            public float min, max;    // along the long axis
            public bool handleAtMin;  // handle end
            public int thinAxis;      // the flat side's normal (smallest extent of the other two)
            public Bounds all;
            public float Length => max - min;
            public Vector3 Dir => (handleAtMin ? 1f : -1f) * Axis(axis);   // handle -> tip
            public Vector3 AlongPoint(float t) { var c = all.center; c[axis] = handleAtMin ? Mathf.Lerp(min, max, t) : Mathf.Lerp(max, min, t); return c; }
        }

        static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        static List<Vector3> Verts(GameObject root)
        {
            var list = new List<Vector3>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh; if (m == null || !m.isReadable && m.vertexCount == 0) continue;
                Vector3[] v;
                try { v = m.vertices; } catch { v = null; }
                if (v == null || v.Length == 0)
                {   // not readable: use the bounds corners
                    var b = m.bounds; v = new Vector3[8];
                    for (int i = 0; i < 8; i++) v[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                }
                var toRoot = root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var p in v) list.Add(toRoot.MultiplyPoint3x4(p));
            }
            return list;
        }

        internal static Shape Measure(GameObject root, bool heavyHead)
        {
            var v = Verts(root);
            var s = new Shape();
            var b = new Bounds(v[0], Vector3.zero); foreach (var p in v) b.Encapsulate(p);
            s.all = b;
            var e = b.size; s.axis = e.x >= e.y && e.x >= e.z ? 0 : e.y >= e.z ? 1 : 2;
            s.min = b.min[s.axis]; s.max = b.max[s.axis];
            int o1 = (s.axis + 1) % 3, o2 = (s.axis + 2) % 3;
            s.thinAxis = e[o1] <= e[o2] ? o1 : o2;
            // cross-section of the end slabs (25% of the length each)
            float slab = s.Length * 0.25f;
            Bounds lo = default, hi = default; bool hasLo = false, hasHi = false;
            foreach (var p in v)
            {
                if (p[s.axis] <= s.min + slab) { if (!hasLo) { lo = new Bounds(p, Vector3.zero); hasLo = true; } else lo.Encapsulate(p); }
                if (p[s.axis] >= s.max - slab) { if (!hasHi) { hi = new Bounds(p, Vector3.zero); hasHi = true; } else hi.Encapsulate(p); }
            }
            float aLo = hasLo ? lo.size[o1] * lo.size[o2] : 0f, aHi = hasHi ? hi.size[o1] * hi.size[o2] : 0f;
            s.handleAtMin = heavyHead ? aLo <= aHi : aLo >= aHi;
            return s;
        }

        /// <summary> Rotation taking this mesh's frame (handle->tip, flat normal) onto the template's. </summary>
        static Quaternion FrameRot(Shape s) => Quaternion.LookRotation(s.Dir, Axis(s.thinAxis));

        static (Vector3 pos, Vector3 rot) Reaim(Vector3 p, Vector3 eul, Shape tpl, Vector3 tplGrip, Shape t, Vector3 tGrip)
        {
            var r = Quaternion.Euler(eul);
            // world(hand) = r * local. Want r_t * t.Dir == r * tpl.Dir (and flat normals matched)
            var q = FrameRot(tpl) * Quaternion.Inverse(FrameRot(t));   // maps target local -> template local
            var rt = r * q;
            var pt = p + r * tplGrip - rt * tGrip;
            return (pt, rt.eulerAngles);
        }

        static Kind KindOf(string path)
        {
            var p = path.ToLowerInvariant();
            if (p.Contains("/-knives/")) return Kind.Knife;
            if (p.Contains("/-bats/")) return Kind.Bat;
            if (p.Contains("/-axes")) return Kind.Axe;          // -Axes, -Axes 1 Handed, -Axes 2 Handed (2026-11-26)
            if (p.Contains("/-hammers")) return Kind.Hammer;    // -Hammers 1 / 2 Handed
            if (p.Contains("club/")) return Kind.Bat;           // "- Club": swung like a bat
            if (p.Contains("/-spears/")) return Kind.Spear;
            return Kind.Katana;
        }

        static float GripAt(Kind k) => k switch { Kind.Spear => 0.4f, Kind.Axe or Kind.Hammer => 0.12f, Kind.Bat => 0.1f, Kind.Knife => 0.14f, _ => 0.1f };
        // striking part: from..to along handle->tip (0..1)
        static Vector2 StrikeRange(Kind k) => k switch { Kind.Spear => new Vector2(0.72f, 1f), Kind.Axe or Kind.Hammer => new Vector2(0.62f, 1f), Kind.Bat => new Vector2(0.4f, 1f), Kind.Knife => new Vector2(0.3f, 1f), _ => new Vector2(0.22f, 1f) };

        static string BackupDir => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "_backups", "melee-rig-" + System.DateTime.Now.ToString("yyyy-MM-dd"));
        static void Backup(string assetPath)
        {
            var root = Directory.GetParent(Application.dataPath).FullName;
            var full = Path.Combine(root, assetPath); var dst = Path.Combine(BackupDir, assetPath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (!File.Exists(dst)) { File.Copy(full, dst); if (File.Exists(full + ".meta")) File.Copy(full + ".meta", dst + ".meta", true); }
        }

        [MenuItem("ParadiZe/Combat/Feel/Rig Melee Prefabs From Katana", priority = 303)]
        public static string RigAll()
        {
            var paths = new List<string>();
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { MelFolder })) paths.Add(AssetDatabase.GUIDToAssetPath(g));
            return RigPaths(paths);
        }

        [MenuItem("ParadiZe/Combat/Feel/Rig Selected Melee Prefabs From Katana", priority = 304)]
        static void RigSelected()
        {
            var paths = new List<string>();
            foreach (var o in Selection.objects) { var p = AssetDatabase.GetAssetPath(o); if (p.EndsWith(".prefab")) paths.Add(p); }
            Debug.Log("[MeleeWeaponRigger] " + RigPaths(paths));
        }

        /// <summary> Rig these melee prefabs (plain mesh prefabs only; rigged ones are skipped). 2026-11-26: split out of RigAll. </summary>
        public static string RigPaths(IEnumerable<string> paths)
        {
            CombatFeelSetup.CreateDefaults();
            var tplAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Template);
            var tplMelee = tplAsset.GetComponent<MMelee>();
            var tplShape = Measure(tplAsset, false);
            Vector3 tplGrip = Vector3.zero;      // Katana.003's offsets are tuned with its pivot in the hand
            var trailMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/-Scripts/-Combat/Feel/Materials/Weapon Trail.mat");
            var ids = new Dictionary<Kind, WeaponID>
            {
                { Kind.Katana, AssetDatabase.LoadAssetAtPath<WeaponID>("Assets/-Scripts/-Combat/IDs/Katana.asset") },
                { Kind.Knife, AssetDatabase.LoadAssetAtPath<WeaponID>(IdDir + "Weapons/Melee.asset") },
                { Kind.Bat, AssetDatabase.LoadAssetAtPath<WeaponID>(IdDir + "Weapons/Melee.asset") },
                { Kind.Axe, AssetDatabase.LoadAssetAtPath<WeaponID>(IdDir + "Weapons/2HandAxe.asset") },
                { Kind.Hammer, AssetDatabase.LoadAssetAtPath<WeaponID>(IdDir + "Weapons/2HandAxe.asset") },
                { Kind.Spear, AssetDatabase.LoadAssetAtPath<WeaponID>(IdDir + "Weapons/Spear.asset") },
            };
            var hipHolster = AssetDatabase.LoadAssetAtPath<HolsterID>(IdDir + "Holsters/Right Holster.asset");
            var backHolster = AssetDatabase.LoadAssetAtPath<HolsterID>(IdDir + "Holsters/Back Holster 1.asset");
            var tplSo = new SerializedObject(tplMelee);

            var log = new System.Text.StringBuilder(); int n = 0;
            foreach (var path in paths)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponent<MWeapon>() != null || asset.GetComponentInChildren<MeshFilter>() == null) continue;
                var kind = KindOf(path);
                Backup(path);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (NormalizeRoot(root)) log.AppendLine($"  {Path.GetFileName(path)}: mesh moved to child 'Model' (root scale was not 1)");
                    bool heavyHead = kind is Kind.Axe or Kind.Hammer or Kind.Bat or Kind.Spear;
                    var shape = Measure(root, heavyHead);
                    var grip = shape.AlongPoint(GripAt(kind));

                    // components copied from the template
                    UnityEditorInternal.ComponentUtility.CopyComponent(tplAsset.GetComponent<AudioSource>());
                    if (root.GetComponent<AudioSource>() == null) UnityEditorInternal.ComponentUtility.PasteComponentAsNew(root);
                    UnityEditorInternal.ComponentUtility.CopyComponent(tplMelee);
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(root);
                    var melee = root.GetComponent<MMelee>();
                    if (kind == Kind.Katana)
                    {
                        var special = tplAsset.GetComponent("MeleeSpecialAttacks");
                        if (special != null) { UnityEditorInternal.ComponentUtility.CopyComponent((Component)special); UnityEditorInternal.ComponentUtility.PasteComponentAsNew(root); }
                    }

                    // children: Attack Collider + Hit Effect
                    var colT = Object.Instantiate(tplAsset.transform.Find("Attack Collider").gameObject, root.transform, false); colT.name = "Attack Collider";
                    var fxT = Object.Instantiate(tplAsset.transform.Find("Hit Effect").gameObject, root.transform, false); fxT.name = "Hit Effect";
                    var box = colT.GetComponent<BoxCollider>();
                    colT.transform.localPosition = Vector3.zero; colT.transform.localRotation = Quaternion.identity; colT.transform.localScale = Vector3.one;
                    var sr = StrikeRange(kind);
                    Vector3 a = shape.AlongPoint(sr.x), bpt = shape.AlongPoint(sr.y);
                    var size = shape.all.size; size[shape.axis] = Mathf.Abs(bpt[shape.axis] - a[shape.axis]);
                    for (int i = 0; i < 3; i++) if (i != shape.axis) size[i] = Mathf.Max(size[i], 0.06f);
                    box.center = (a + bpt) * 0.5f; box.size = size;
                    fxT.transform.localPosition = shape.AlongPoint((sr.x + sr.y) * 0.5f);

                    // re-point references (owner, trigger, hit effect) and settings
                    var so = new SerializedObject(melee);
                    so.FindProperty("owner").objectReferenceValue = root;
                    so.FindProperty("meleeTrigger").objectReferenceValue = box;
                    so.FindProperty("m_HitEffect.ConstantValue").objectReferenceValue = fxT;
                    so.FindProperty("index").intValue = Random.Range(100000, 999999);
                    so.FindProperty("weaponType").objectReferenceValue = ids[kind];
                    so.FindProperty("GroundCombo").objectReferenceValue = ids[kind];
                    so.FindProperty("holster").objectReferenceValue = kind is Kind.Katana or Kind.Knife ? hipHolster : backHolster;
                    foreach (var off in new[] { "RightHandOffset", "LeftHandOffset", "HolsterOffset" })
                    {
                        var tp = tplSo.FindProperty(off + ".Position").vector3Value; var te = tplSo.FindProperty(off + ".Rotation").vector3Value;
                        var (np, ne) = Reaim(tp, te, tplShape, tplGrip, shape, grip);
                        so.FindProperty(off + ".Position").vector3Value = np; so.FindProperty(off + ".Rotation").vector3Value = ne;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    RemapToRoot(melee, tplAsset, root);   // events / profiles that pointed at the Katana's own Hit Effect etc.
                    var proxy = colT.GetComponent("TriggerProxy");
                    if (proxy != null) RemapToRoot(proxy, tplAsset, root);

                    // feel
                    var feel = root.GetComponent<MeleeFeel>(); if (feel == null) feel = root.AddComponent<MeleeFeel>();
                    feel.weapon = melee; feel.trailMaterial = trailMat;
                    var tip = new GameObject("Melee Feel Tip").transform; tip.SetParent(root.transform, false); tip.localPosition = shape.AlongPoint(0.95f);
                    feel.trailTip = tip;
                    Tune(feel, kind, shape.Length);
                    AddHandIK(root, melee, shape);
                    var carry = root.GetComponent<WeaponCarry>(); if (carry == null) carry = root.AddComponent<WeaponCarry>();
                    carry.type = kind == Kind.Bat ? CarryType.Bat : ParadiZe.Combat.EditorTools.WeaponCarrySetup.TypeFromFolder(path);
                    if (carry.type == CarryType.Auto) carry.type = WeaponCarry.Guess(melee);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    n++; log.AppendLine($"{path.Replace(MelFolder + "/", "")}: {kind} {ids[kind]?.name} len {shape.Length:0.00} handle@{(shape.handleAtMin ? "min" : "max")} axis {"XYZ"[shape.axis]}");
                }
                catch (System.Exception ex) { log.AppendLine($"FAILED {path}: {ex.Message}"); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[MeleeWeaponRigger] rigged {n} melee prefabs (backups {BackupDir})\n{log}");
            return $"{n} rigged\n{log}";
        }

        /// <summary> Re-point any reference left on a rigged prefab that still points into Katana.003 (repair for the first run). </summary>
        public static string FixTemplateRefs()
        {
            var tplAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Template); int n = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { MelFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (path == Template) continue;
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponent<MMelee>() == null) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try { foreach (var c in root.GetComponentsInChildren<Component>(true)) if (c != null && !(c is Transform)) RemapToRoot(c, tplAsset, root); PrefabUtility.SaveAsPrefabAsset(root, path); n++; }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            return "fixed " + n;
        }

        /// <summary> Object references in `c` that point into the template prefab are moved to the same path in `root`. </summary>
        internal static void RemapToRoot(Component c, GameObject tpl, GameObject root)
        {
            var so = new SerializedObject(c); var it = so.GetIterator(); bool changed = false;
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                var o = it.objectReferenceValue;
                var go = o is Component oc ? oc.gameObject : o as GameObject;
                if (go == null || go.transform.root != tpl.transform) continue;
                string rel = AnimationUtility.CalculateTransformPath(go.transform, tpl.transform);
                var tgt = string.IsNullOrEmpty(rel) ? root.transform : root.transform.Find(rel);
                if (tgt == null) continue;
                it.objectReferenceValue = o is Component ? (Object)tgt.GetComponent(o.GetType()) : tgt.gameObject; changed = true;
            }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary> Meshy prefabs come in with the mesh on a root scaled x100 and the pivot far from the mesh. Malbers resets the
        /// weapon's scale to the hand offset's scale (1) when equipped, so move the mesh to a child "Model" (same look), centred
        /// on the root, and set the root to scale 1 / no rotation. Returns true if it changed anything. (2026-11-26) </summary>
        public static bool NormalizeRoot(GameObject root)
        {
            var t = root.transform;
            var mf = root.GetComponent<MeshFilter>(); var mr = root.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || (t.localScale - Vector3.one).sqrMagnitude < 1e-6f) return false;
            var model = new GameObject("Model"); model.layer = root.layer;
            model.transform.SetParent(t, false);
            model.transform.localScale = t.localScale; model.transform.localRotation = t.localRotation;
            UnityEditorInternal.ComponentUtility.CopyComponent(mf); UnityEditorInternal.ComponentUtility.PasteComponentAsNew(model);
            UnityEditorInternal.ComponentUtility.CopyComponent(mr); UnityEditorInternal.ComponentUtility.PasteComponentAsNew(model);
            Object.DestroyImmediate(mr); Object.DestroyImmediate(mf);
            t.localScale = Vector3.one; t.localRotation = Quaternion.identity;
            var b = model.GetComponent<MeshFilter>().sharedMesh.bounds;
            model.transform.localPosition = -(model.transform.localRotation * Vector3.Scale(b.center, model.transform.localScale));
            return true;
        }

        /// <summary> Off-hand IK points (V6WeaponManager's two-handed grip needs both set): "IK Hand Right" = where the right hand
        /// already holds it (from Right Hand Offset), "IK Hand Left" = a hand width toward the handle end, same rotation. Guess, check in Play. </summary>
        internal static void AddHandIK(GameObject root, MWeapon w, Shape shape)
        {
            var so = new SerializedObject(w);
            var r = Quaternion.Euler(so.FindProperty("RightHandOffset.Rotation").vector3Value);
            var p = so.FindProperty("RightHandOffset.Position").vector3Value;
            var handRot = Quaternion.Inverse(r); var handPos = -(handRot * p);
            var right = MakePoint(root, "IK Hand Right", handPos, handRot);
            float step = Mathf.Min(0.09f, shape.Length * 0.12f);
            var left = MakePoint(root, "IK Hand Left", handPos - shape.Dir * step, handRot);
            so.FindProperty("IKHandRight.UseConstant").boolValue = true; so.FindProperty("IKHandRight.ConstantValue").objectReferenceValue = right;
            so.FindProperty("IKHandLeft.UseConstant").boolValue = true; so.FindProperty("IKHandLeft.ConstantValue").objectReferenceValue = left;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static Transform MakePoint(GameObject root, string name, Vector3 pos, Quaternion rot)
        {
            var t = root.transform.Find(name);
            if (t == null) { t = new GameObject(name).transform; t.SetParent(root.transform, false); t.gameObject.layer = root.layer; }
            t.localPosition = pos; t.localRotation = rot; return t;
        }

        static Gradient Grad(Color c, float a)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(c, 1f) }, new[] { new GradientAlphaKey(a, 0f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        static void Tune(MeleeFeel f, Kind k, float len)
        {
            switch (k)
            {
                case Kind.Knife: f.hitStopScale = 0.7f; f.trailWidth = 0.08f; f.trailTime = 0.09f; f.trailColor = Grad(new Color(0.85f, 0.9f, 1f), 0.55f); break;
                case Kind.Katana: f.hitStopScale = 1f; f.trailWidth = 0.16f; f.trailTime = 0.14f; f.trailColor = Grad(new Color(0.75f, 0.85f, 1f), 0.7f); break;
                case Kind.Bat: f.hitStopScale = 1.15f; f.trailWidth = 0.14f; f.trailTime = 0.12f; f.trailColor = Grad(new Color(0.9f, 0.85f, 0.75f), 0.5f); break;
                case Kind.Axe: f.hitStopScale = 1.3f; f.trailWidth = 0.2f; f.trailTime = 0.16f; f.trailColor = Grad(new Color(1f, 0.9f, 0.7f), 0.65f); break;
                case Kind.Hammer: f.hitStopScale = 1.45f; f.trailWidth = 0.24f; f.trailTime = 0.17f; f.trailColor = Grad(new Color(1f, 0.85f, 0.65f), 0.6f); break;
                case Kind.Spear: f.hitStopScale = 0.9f; f.trailWidth = 0.1f; f.trailTime = 0.18f; f.trailColor = Grad(new Color(0.85f, 0.9f, 1f), 0.6f); break;
            }
            // Melee / 2HandAxe / Spear modes on Fran: RB light, RT strong combos; Katana style modes use 1-3 light / 4-6 strong.
        }
    }
}


