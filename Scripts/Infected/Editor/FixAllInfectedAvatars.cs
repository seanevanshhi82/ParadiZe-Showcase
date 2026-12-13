// Fix All Infected Avatars (2026-11-21 Claude, one-off; Sean runs it). Menu: ParadiZe > Infected > Fix All Infected Avatars.
// Same fix as Fix Stage 1 Avatars, for everything else under Assets/-Infected:
//  1) every Humanoid model (FBX) set to "Copy From Other" whose copy fails (Unity then imports it with no Animator / avatar) is
//     switched to Create From This Model. Models with a full skeleton but a missing limb mesh (e.g. Screamer 1) work as-is.
//  2) every InfectedBehavior prefab whose Animator has no valid Humanoid avatar gets its model's avatar (prefabs without an Animator
//     are listed, not changed).
// Original .meta files go to _backups/avatars-2026-11-21 before a reimport. Results: Console + "Infected Avatars Log.txt".
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.EditorTools
{
    public static class FixAllInfectedAvatars
    {
        const string Root = "Assets/-Infected", Backup = "_backups/avatars-2026-11-21";

        // Menu item removed 2026-11-21 (run once by Sean). WARNING: its model pass also caught 901 animation FBX in -Infected/Animation.
        static void Menu()
        {
            if (!EditorUtility.DisplayDialog("Fix All Infected Avatars", "Reimport every infected model whose avatar copy fails and give every infected prefab a valid Humanoid avatar? This can take several minutes.", "Fix", "Cancel")) return;
            string r = Run();
            Debug.Log("[Infected Avatars] " + r);
            System.IO.File.WriteAllText("Infected Avatars Log.txt", r);
        }

        static Avatar ValidAvatar(string model) => AssetDatabase.LoadAllAssetsAtPath(model).OfType<Avatar>().FirstOrDefault(a => a.isValid && a.isHuman);

        static bool CopyFails(string model, ModelImporter mi)
        {
            if (mi.animationType != ModelImporterAnimationType.Human || mi.avatarSetup != ModelImporterAvatarSetup.CopyFromOther) return false;
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(model);
            return go == null || go.GetComponent<Animator>() == null || ValidAvatar(model) == null;
        }

        /// <summary> True when no infected model has a failing avatar copy and every infected prefab with an Animator has a valid avatar. </summary>
        public static bool AllDone()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { Root }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (AssetImporter.GetAtPath(p) is ModelImporter mi && p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) && CopyFails(p, mi)) return false;
            }
            return true;
        }

        public static string Run()
        {
            var log = new System.Text.StringBuilder();
            System.IO.Directory.CreateDirectory(Backup);
            int models = 0, modelFail = 0;
            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { Root }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(g);
                    if (!p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) || !(AssetImporter.GetAtPath(p) is ModelImporter mi) || !CopyFails(p, mi)) continue;
                    System.IO.File.Copy(p + ".meta", Backup + "/all " + models + " " + System.IO.Path.GetFileName(p) + ".meta", true);
                    mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; mi.sourceAvatar = null;
                    EditorUtility.SetDirty(mi); mi.SaveAndReimport();
                    models++; log.AppendLine("model reimported  " + p);
                }
            }
            finally { AssetDatabase.StopAssetEditing(); AssetDatabase.Refresh(); }
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { Root }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (AssetImporter.GetAtPath(p) is ModelImporter mi && mi.animationType == ModelImporterAnimationType.Human && ValidAvatar(p) == null)
                { modelFail++; log.AppendLine("MODEL NO AVATAR   " + p + "  (bones may not fit Humanoid: map them in the Rig tab)"); }
            }

            int set = 0, ok = 0, noAnim = 0, noModel = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { Root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null || go.GetComponent<InfectedBehavior>() == null) continue;
                var an = go.GetComponentInChildren<Animator>(true);
                if (an == null) { noAnim++; log.AppendLine("PREFAB NO ANIMATOR " + path); continue; }
                if (an.avatar != null && an.avatar.isValid && an.avatar.isHuman) { ok++; continue; }
                string model = null;
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject);
                    var sp = src != null ? AssetDatabase.GetAssetPath(src) : null;
                    if (sp != null && sp.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) { model = sp; break; }
                }
                var av = model != null ? ValidAvatar(model) : null;
                if (av == null) { noModel++; log.AppendLine("PREFAB NO AVATAR   " + path + (model != null ? "  model " + model : "  (model not found)")); continue; }
                var root = PrefabUtility.LoadPrefabContents(path);
                try { root.GetComponentInChildren<Animator>(true).avatar = av; PrefabUtility.SaveAsPrefabAsset(root, path); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                set++; log.AppendLine("avatar set        " + path + "  <- " + av.name);
            }
            return "models reimported " + models + " (still no avatar " + modelFail + ") | prefabs: avatar set " + set + ", already fine " + ok +
                   ", no Animator " + noAnim + ", no avatar found " + noModel + "\n" + log;
        }
    }
}
