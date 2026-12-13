using System.IO;
using System.Text;
using MalbersAnimations;
using MalbersAnimations.Weapons;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.Combat.EditorTools
{
    /// <summary>
    /// Weapon carry tools (2026-11-22). Menu ParadiZe > Combat > Weapon Carry.
    /// - Select Rules: opens (creates) Resources/Weapon Carry Rules.asset, the default spot per weapon type.
    /// - Tag Weapon Prefabs By Folder: adds Weapon Carry to every weapon prefab, type from its folder
    ///   (re-run after adding new weapons; it only fills untagged / Auto ones).
    /// - AddTo: Character Setup step, adds Weapon Carry Spots filled from the holster slots.
    /// </summary>
    public static class WeaponCarrySetup
    {
        const string RulesPath = "Assets/-Scripts/-Combat/Carry/Resources/Weapon Carry Rules.asset";

        [MenuItem("ParadiZe/Combat/Weapon Carry/Select Rules")]
        public static void SelectRules()
        {
            var r = AssetDatabase.LoadAssetAtPath<WeaponCarryRules>(RulesPath);
            if (r == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(RulesPath));
                r = ScriptableObject.CreateInstance<WeaponCarryRules>();
                AssetDatabase.CreateAsset(r, RulesPath);
                AssetDatabase.SaveAssets();
            }
            Selection.activeObject = r;
            EditorGUIUtility.PingObject(r);
        }

        [MenuItem("ParadiZe/Combat/Weapon Carry/Tag Weapon Prefabs By Folder")]
        public static void TagByFolder()
        {
            if (!EditorUtility.DisplayDialog("Weapon Carry",
                "Add a Weapon Carry component to every weapon prefab (outside Malbers Animations), type from its folder name?\nExisting Weapon Carry types are kept unless Auto.",
                "Tag", "Cancel")) return;
            var log = new StringBuilder();
            int n = 0, skipped = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (p.Contains("Malbers Animations")) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                var w = go != null ? go.GetComponent<MWeapon>() : null;
                if (w == null) continue;
                var type = TypeFromFolder(p);
                var c = go.GetComponent<WeaponCarry>();
                if (c != null && c.type != CarryType.Auto) { skipped++; continue; }
                if (type == CarryType.Auto) type = WeaponCarry.Guess(w);
                var root = PrefabUtility.LoadPrefabContents(p);
                try
                {
                    c = root.GetComponent<WeaponCarry>();
                    if (c == null) c = root.AddComponent<WeaponCarry>();
                    c.type = type;
                    PrefabUtility.SaveAsPrefabAsset(root, p);
                    n++;
                    log.AppendLine($"{type,-12} {p}");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            Debug.Log($"[Weapon Carry] tagged {n} weapon prefabs ({skipped} already tagged):\n{log}");
            EditorUtility.DisplayDialog("Weapon Carry", $"Tagged {n} weapon prefabs ({skipped} already had a type). List in the Console.", "OK");
        }

        public static CarryType TypeFromFolder(string path)
        {
            string d = Path.GetDirectoryName(path).Replace('\\', '/').ToLowerInvariant();
            string last = d.Substring(d.LastIndexOf('/') + 1);
            if (last.Contains("sniper")) return CarryType.SniperRifle;
            if (last.Contains("shotgun")) return CarryType.Shotgun;
            if (last.Contains("rifle")) return CarryType.Rifle;
            if (last.Contains("handgun") || last.Contains("pistol")) return CarryType.Handgun;
            if (last.Contains("knife") || last.Contains("knives") || last.Contains("dagger")) return CarryType.Knife;
            if (last.Contains("katana")) return CarryType.Katana;
            if (last.Contains("sword")) return CarryType.Sword;
            if (last.Contains("hammer")) return CarryType.Hammer;
            if (last.Contains("axe")) return CarryType.Axe;
            if (last.Contains("bat")) return CarryType.Bat;
            if (last.Contains("spear")) return CarryType.Spear;
            if (last.Contains("bow")) return CarryType.Bow;
            return CarryType.Auto;
        }

        /// <summary>Character Setup step: Weapon Carry Spots on the weapon manager, filled from its holster slots.</summary>
        public static void AddTo(GameObject go, StringBuilder log)
        {
            var wm = go.GetComponentInChildren<MWeaponManager>(true);
            if (wm == null) return;
            var s = wm.GetComponent<WeaponCarrySpots>();
            if (s == null) { s = wm.gameObject.AddComponent<WeaponCarrySpots>(); log?.AppendLine("+ Weapon Carry Spots (stored weapons on back / belt by type)"); }
            int n = s.AutoFill(wm);
            if (n > 0) log?.AppendLine("  Weapon Carry Spots: filled " + n + " points from holster slots");
            if (wm is V6WeaponManager v6 && v6.carrySpots == null) v6.carrySpots = s;
            if (s.rangedBack == null || s.meleeBack == null || s.rangedBelt == null || s.meleeBelt == null)
                log?.AppendLine("  ! Weapon Carry Spots: some points are empty (no matching holster slot). Set them by hand.");
        }
    }
}
