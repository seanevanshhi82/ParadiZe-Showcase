// Fix Stage 1 Avatars (2026-11-21 Claude, one-off; Sean runs it). Menu: ParadiZe > Infected > Fix Stage 1 Avatars.
// Every InfectedBehavior prefab under Assets/-Infected/-Stage 1 whose Animator has no valid Humanoid avatar gets its model's own
// avatar. Models set to "Copy From Other" whose copy fails (Unity then imports them with no Animator / avatar) are switched to
// Humanoid + Create From This Model first (same fix as Infected Biker.fbx for the nurse). Original .meta files are copied to
// _backups/avatars-2026-11-21 before any reimport. Results: Console + "Stage 1 Avatars Log.txt" in the project root.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.EditorTools
{
    public static class FixStage1Avatars
    {
        public const string Folder = "Assets/-Infected/-Stage 1";
        const string Backup = "_backups/avatars-2026-11-21";

        // Menu item removed 2026-11-21 (run by Sean; all 43 Stage 1 prefabs fixed).
        static void Menu()
        {
            if (!EditorUtility.DisplayDialog("Fix Stage 1 Avatars", "Give every Stage 1 infected prefab a valid Humanoid avatar? Models whose avatar copy fails are reimported (can take a while).", "Fix", "Cancel")) return;
            string r = Run();
            Debug.Log("[Stage 1 Avatars] " + r);
            System.IO.File.WriteAllText("Stage 1 Avatars Log.txt", r);
        }

        /// <summary> True when every Stage 1 infected prefab already has a valid Humanoid avatar. </summary>
        public static bool AllDone()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g));
                if (go == null || go.GetComponent<InfectedBehavior>() == null) continue;
                var an = go.GetComponentInChildren<Animator>(true);
                if (an == null || an.avatar == null || !an.avatar.isValid || !an.avatar.isHuman) return false;
            }
            return true;
        }

        static Avatar FbxAvatar(string fbx)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx)) if (o is Avatar a && a.isValid && a.isHuman) return a;
            return null;
        }

        static string ModelOf(GameObject prefab)
        {
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
            {
                var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject);
                if (src == null) continue;
                var p = AssetDatabase.GetAssetPath(src);
                if (p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) return p;
            }
            return null;
        }

        public static string Run()
        {
            var log = new System.Text.StringBuilder();
            var reimported = new HashSet<string>(); int done = 0, ok = 0, failed = 0;
            System.IO.Directory.CreateDirectory(Backup);
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null || go.GetComponent<InfectedBehavior>() == null) continue;
                var an = go.GetComponentInChildren<Animator>(true);
                if (an == null) { log.AppendLine("NO ANIMATOR  " + path); failed++; continue; }
                if (an.avatar != null && an.avatar.isValid && an.avatar.isHuman) { ok++; continue; }
                var fbx = ModelOf(go);
                if (fbx == null) { log.AppendLine("NO MODEL     " + path); failed++; continue; }
                var av = FbxAvatar(fbx);
                if (av == null && !reimported.Contains(fbx) && AssetImporter.GetAtPath(fbx) is ModelImporter mi)
                {
                    log.AppendLine("reimport     " + fbx + "  (was " + mi.animationType + " / " + mi.avatarSetup + ")");
                    System.IO.File.Copy(fbx + ".meta", Backup + "/" + reimported.Count + " " + System.IO.Path.GetFileName(fbx) + ".meta", true);
                    mi.animationType = ModelImporterAnimationType.Human;
                    mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    mi.sourceAvatar = null;
                    mi.SaveAndReimport();
                    reimported.Add(fbx);
                    av = FbxAvatar(fbx);
                }
                if (av == null) { log.AppendLine("AVATAR FAIL  " + path + "  model " + fbx); failed++; continue; }
                var root = PrefabUtility.LoadPrefabContents(path);
                try { root.GetComponentInChildren<Animator>(true).avatar = av; PrefabUtility.SaveAsPrefabAsset(root, path); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                log.AppendLine("avatar set   " + path + "  <- " + av.name);
                done++;
            }
            return "set " + done + ", already fine " + ok + ", failed " + failed + ", models reimported " + reimported.Count + "\n" + log;
        }
    }
}
