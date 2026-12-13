// ParadiZe gun rigger (Claude 2026-11-26). Menu: ParadiZe > Combat > Feel > Rig Selected Gun Prefabs From Template.
// Turns plain gun model prefabs (MeshFilter + MeshRenderer only, e.g. Meshy imports) into Malbers guns by copying a rigged gun:
//   - Template by folder: Shotguns -> Shotgun3_P2, Rifles + -Heavy -> Rifle2_P2 (Heavy: semi type, Heavy preset), Sniper Rifles -> Rifle2_P2, HandGuns -> Glock (Fran's guns).
//   - Mesh moved to a child "Model" when the root is scaled (MeleeWeaponRigger.NormalizeRoot), centred on the root.
//   - Muzzle end guessed from the mesh (the thinner end); the model is turned so the muzzle points -X like the templates.
//   - Every component of the template's root copied (AudioSource, MShootable, V6 Ranged Weapon, Gun Feel, Weapon Carry), plus its
//     "Aim Point". References into the template re-pointed to the new prefab. New unique weapon index.
//   - Hand / holster offsets + Aim Point scaled by length (new / template). Gun Feel preset from the V6 type (Gun Balance at runtime).
//   - "IK Hand Right" (right hand grip) + "IK Hand Left" (fore-end) for the two-handed grip IK. Weapon Carry type from the folder.
// The prefab is copied to _backups/gun-rig-<date>/ first. Prefabs that already have an MWeapon are skipped. Grips are a guess: check in Play.
using System.Collections.Generic;
using System.IO;
using MalbersAnimations.Weapons;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.Combat.Feel.EditorTools
{
    public static class GunWeaponRigger
    {
        const string R = "Assets/-Weapon/-Ranged/";

        /// <summary> Rig every path as a handgun (Glock template, Handgun carry) wherever it sits. </summary>
        public static bool ForceHandgun;

        static string TemplateFor(string path)
        {
            var p = path.ToLowerInvariant();
            if (ForceHandgun) return R + "-HandGuns/Glock.prefab";   // (2026-12-10) handguns kept outside -HandGuns
            if (p.Contains("/shotgun")) return R + "Shotguns/Shotgun3_P2.prefab";
            if (p.Contains("/-handguns/") || p.Contains("pistol")) return R + "-HandGuns/Glock.prefab";
            return R + "Rifles/Rifle2_P2.prefab";
        }

        [MenuItem("ParadiZe/Combat/Feel/Rig Selected Gun Prefabs From Template", priority = 305)]
        static void RigSelected()
        {
            var paths = new List<string>();
            foreach (var o in Selection.objects) { var p = AssetDatabase.GetAssetPath(o); if (p.EndsWith(".prefab")) paths.Add(p); }
            Debug.Log("[GunWeaponRigger] " + RigPaths(paths));
        }

        static string BackupDir => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "_backups", "gun-rig-" + System.DateTime.Now.ToString("yyyy-MM-dd"));
        static void Backup(string assetPath)
        {
            var full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
            var dst = Path.Combine(BackupDir, assetPath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (!File.Exists(dst)) { File.Copy(full, dst); if (File.Exists(full + ".meta")) File.Copy(full + ".meta", dst + ".meta", true); }
        }

        /// <summary> Bounds + muzzle guess of all meshes in root space. muzzleAtMin: the thinner end (avg y*z of the last 3/16) is at min X. </summary>
        static Bounds Measure(GameObject root, out bool muzzleAtMin, out float[] bottomY)
        {
            var pts = new List<Vector3>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh; if (m == null) continue;
                Vector3[] v; try { v = m.vertices; } catch { v = null; }
                if (v == null || v.Length == 0) { var bb = m.bounds; v = new[] { bb.min, bb.max }; }
                var toRoot = root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var p in v) pts.Add(toRoot.MultiplyPoint3x4(p));
            }
            var b = new Bounds(pts[0], Vector3.zero); foreach (var p in pts) b.Encapsulate(p);
            const int N = 16; var lo = new Vector3[N]; var hi = new Vector3[N];
            for (int i = 0; i < N; i++) { lo[i] = Vector3.one * 1e9f; hi[i] = -Vector3.one * 1e9f; }
            float L = b.min.x, len = Mathf.Max(1e-5f, b.size.x);
            foreach (var p in pts) { int i = Mathf.Clamp((int)((p.x - L) / len * N), 0, N - 1); lo[i] = Vector3.Min(lo[i], p); hi[i] = Vector3.Max(hi[i], p); }
            float Area(int i) => hi[i].y < lo[i].y ? 0f : (hi[i].y - lo[i].y) * (hi[i].z - lo[i].z);
            float aMin = Area(0) + Area(1) + Area(2), aMax = Area(N - 1) + Area(N - 2) + Area(N - 3);
            muzzleAtMin = aMin <= aMax;
            bottomY = new float[N]; for (int i = 0; i < N; i++) bottomY[i] = hi[i].y < lo[i].y ? b.min.y : lo[i].y;
            return b;
        }

        public static string RigPaths(IEnumerable<string> paths)
        {
            CombatFeelSetup.CreateDefaults();
            var trail = AssetDatabase.LoadAssetAtPath<Material>("Assets/-Scripts/-Combat/Feel/Materials/Bullet Trail.mat");
            var log = new System.Text.StringBuilder(); int n = 0;
            foreach (var path in paths)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponent<MWeapon>() != null || asset.GetComponentInChildren<MeshFilter>() == null) continue;
                var tplPath = TemplateFor(path);
                var tpl = AssetDatabase.LoadAssetAtPath<GameObject>(tplPath);
                if (tpl == null || tpl.GetComponent<MShootable>() == null) { log.AppendLine($"FAILED {path}: no template {tplPath}"); continue; }
                Backup(path);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    // 1. mesh on a child at scale 1 root, muzzle toward -X (templates' Aim Point is at -X)
                    MeleeWeaponRigger.NormalizeRoot(root);
                    Measure(root, out bool muzzleAtMin, out _);
                    if (!muzzleAtMin)
                        foreach (Transform c in root.transform) { c.localPosition = Quaternion.Euler(0, 180, 0) * c.localPosition; c.localRotation = Quaternion.Euler(0, 180, 0) * c.localRotation; }
                    var b = Measure(root, out _, out var bottomY);
                    // re-centre so the mesh sits round the root like the template's
                    var shift = -b.center; foreach (Transform c in root.transform) c.localPosition += shift;
                    b = Measure(root, out _, out bottomY);

                    var tb = Measure(tpl, out _, out _);
                    float k = b.size.x / Mathf.Max(1e-4f, tb.size.x);           // length ratio new / template
                    Vector3 Map(Vector3 tp) => b.center + (tp - tb.center) * k;

                    // 2. components from the template root
                    foreach (var c in tpl.GetComponents<Component>())
                    {
                        if (c is Transform || c is MeshFilter || c is MeshRenderer) continue;
                        UnityEditorInternal.ComponentUtility.CopyComponent(c);
                        var have = root.GetComponent(c.GetType());
                        if (have != null && c is AudioSource) UnityEditorInternal.ComponentUtility.PasteComponentValues(have);
                        else UnityEditorInternal.ComponentUtility.PasteComponentAsNew(root);
                    }
                    // 3. Aim Point (and any other template children), placed by length
                    foreach (Transform tc in tpl.transform)
                    {
                        if (root.transform.Find(tc.name) != null) continue;
                        var copy = Object.Instantiate(tc.gameObject, root.transform, false); copy.name = tc.name;
                        copy.transform.localPosition = Map(tc.localPosition);
                    }
                    var gun = root.GetComponent<MShootable>();
                    foreach (var c in root.GetComponents<Component>()) if (c != null && !(c is Transform)) MeleeWeaponRigger.RemapToRoot(c, tpl, root);

                    var so = new SerializedObject(gun);
                    so.FindProperty("index").intValue = Random.Range(100000, 999999);
                    foreach (var off in new[] { "RightHandOffset", "LeftHandOffset", "HolsterOffset" })
                    {
                        var pp = so.FindProperty(off + ".Position");
                        // offset = weapon root in hand space; keep the hand at the same spot on the scaled gun
                        var rot = Quaternion.Euler(so.FindProperty(off + ".Rotation").vector3Value);
                        var handInTpl = -(Quaternion.Inverse(rot) * pp.vector3Value);
                        pp.vector3Value = -(rot * Map(handInTpl));
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();

                    // 4. grip IK points: right = where the right hand holds it, left = fore-end (40% of the way to the muzzle), under the gun
                    var r = Quaternion.Euler(so.FindProperty("RightHandOffset.Rotation").vector3Value);
                    var handRot = Quaternion.Inverse(r);
                    var handPos = -(handRot * so.FindProperty("RightHandOffset.Position").vector3Value);
                    var right = MeleeWeaponRigger.MakePoint(root, "IK Hand Right", handPos, handRot);
                    float fx = Mathf.Lerp(handPos.x, b.min.x, 0.4f);
                    int slice = Mathf.Clamp((int)((fx - b.min.x) / b.size.x * 16), 0, 15);
                    var left = MeleeWeaponRigger.MakePoint(root, "IK Hand Left", new Vector3(fx, bottomY[slice] - 0.01f, 0f), handRot * Quaternion.Euler(0, 0, 180));
                    so.Update();
                    so.FindProperty("IKHandRight.UseConstant").boolValue = true; so.FindProperty("IKHandRight.ConstantValue").objectReferenceValue = right;
                    so.FindProperty("IKHandLeft.UseConstant").boolValue = true; so.FindProperty("IKHandLeft.ConstantValue").objectReferenceValue = left;
                    so.ApplyModifiedPropertiesWithoutUndo();

                    // 5. feel + carry
                    var f = root.GetComponent<GunFeel>(); if (f == null) f = root.AddComponent<GunFeel>();
                    f.gun = gun; f.ApplyPresetFromV6Type(); if (trail != null) f.trailMaterial = trail;
                    if (path.ToLowerInvariant().Contains("/-heavy/"))   // (2026-12-10) Heavy Weapons: rifle animations, single shots, Heavy preset
                    {
                        var v6h = root.GetComponent<ParadiZe.Combat.V6RangedWeapon>(); if (v6h != null) v6h.type = ParadiZe.Combat.V6RangedType.SemiAutoRifle;
                        gun.Automatic = false; f.ApplyPreset(GunPreset.Heavy);
                    }
                    f.muzzlePoint = root.transform.Find("Muzzle Point");
                    var carry = root.GetComponent<WeaponCarry>(); if (carry == null) carry = root.AddComponent<WeaponCarry>();
                    carry.type = ForceHandgun ? CarryType.Handgun : ParadiZe.Combat.EditorTools.WeaponCarrySetup.TypeFromFolder(path);
                    if (carry.type == CarryType.Auto) carry.type = WeaponCarry.Guess(gun);

                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    n++; log.AppendLine($"{Path.GetFileName(path)}: template {Path.GetFileNameWithoutExtension(tplPath)}, len {b.size.x:0.00} m (x{k:0.00}), muzzle was at {(muzzleAtMin ? "-X" : "+X (turned)")}, Gun Feel {f.preset}, carry {carry.type}");
                }
                catch (System.Exception ex) { log.AppendLine($"FAILED {path}: {ex.Message}"); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            return $"{n} guns rigged (backups {BackupDir})\n{log}";
        }
    }
}
