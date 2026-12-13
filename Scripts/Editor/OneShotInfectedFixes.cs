#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ParadiZe.EditorTools;
using UnityEditor;
using UnityEngine;

// One-off helper (Claude 2026-11-26, Sean). Fixes the leftover infected issues from the Character Setup run, then deletes itself.
[InitializeOnLoad]
static class OneShotInfectedFixes
{
    const string Marker = "Library/OneShotInfectedFixes.done";
    const string LogPath = "Logs/infected-fixes.log";
    const string Female = "Assets/-Infected/-Stage 1/Female/Blonde Bloody.prefab";
    const string Hollow = "Assets/-Infected/-Stage 1/Male/Hollow_Hunger_d5ca_Rigged.prefab";
    const string LittleMan = "Assets/-Infected/-Stage 1/Male/LittleMan.prefab";
    const string TPoseDash = "Assets/-Infected/-Stage 1/-  Freshly_Infected_Redh_1119044546_texture_obj/-T-Pose.prefab";
    const string TPose = "Assets/-Infected/-Stage 1/-  Freshly_Infected_Redh_1119044546_texture_obj/T-Pose.prefab";

    static OneShotInfectedFixes()
    {
        if (File.Exists(Marker)) return;
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;
        File.WriteAllText(Marker, "started " + DateTime.Now);
        var sb = new StringBuilder();
        try
        {
            // 1. Blonde Bloody: rig to Humanoid, then Character Setup (Basic Infected)
            var bb = AssetDatabase.LoadAssetAtPath<GameObject>(Female);
            if (bb == null) sb.AppendLine("! Blonde Bloody prefab not found");
            else
            {
                var src = PrefabUtility.GetCorrespondingObjectFromSource(bb);
                string modelPath = src != null ? AssetDatabase.GetAssetPath(src) : null;
                var mi = string.IsNullOrEmpty(modelPath) ? null : AssetImporter.GetAtPath(modelPath) as ModelImporter;
                if (mi == null) sb.AppendLine("! Blonde Bloody: model importer not found (source: " + modelPath + ")");
                else
                {
                    if (mi.animationType != ModelImporterAnimationType.Human)
                    {
                        mi.animationType = ModelImporterAnimationType.Human;
                        mi.SaveAndReimport();
                        sb.AppendLine("~ Blonde Bloody model rig set to Humanoid: " + modelPath);
                    }
                    else sb.AppendLine("= Blonde Bloody model already Humanoid: " + modelPath);
                    var type = CharacterSetupWindow.Types.First(t => t.Name == "Basic Infected");
                    sb.Append(CharacterSetupWindow.Run(AssetDatabase.LoadAssetAtPath<GameObject>(Female), type));
                    sb.AppendLine();
                }
            }

            // 2. Infected Ragdoll Setup on Hollow_Hunger, LittleMan, -T-Pose (same steps as the tool's Set up button, no dialog)
            var w = ScriptableObject.CreateInstance<InfectedRagdollSetupWindow>();
            var f = typeof(InfectedRagdollSetupWindow);
            var bf = BindingFlags.NonPublic | BindingFlags.Instance;
            object Get(string n) => f.GetField(n, bf).GetValue(w);
            var process = f.GetMethod("ProcessPrefab", bf);

            var ragLog = new StringBuilder("Infected Ragdoll Setup (one-shot)\n");
            string bdir = RagdollToolShared.MakeBackupFolder((string)Get("backupRoot"), "ragdoll");
            RagdollToolShared.Backup(bdir, "ProjectSettings/TagManager.asset");
            RagdollToolShared.Backup(bdir, "ProjectSettings/DynamicsManager.asset");
            int layer = RagdollToolShared.EnsureLayer((string)Get("layerName"), (bool)Get("createLayer"), ragLog);
            if ((bool)Get("setMatrix") && layer >= 0)
                RagdollToolShared.IgnoreCollisions(layer, ((string)Get("matrixLayers")).Split(','), ragLog);
            var healthId = RagdollToolShared.FindHealthStat();
            ragLog.AppendLine("Backup: " + bdir);
            if (layer >= 0 && healthId != null)
            {
                foreach (var p in new[] { Hollow, LittleMan, TPoseDash })
                {
                    try { process.Invoke(w, new object[] { p, layer, healthId, false, bdir, ragLog }); }
                    catch (Exception e) { ragLog.AppendLine("  ERROR " + p + ": " + (e.InnerException ?? e).Message); }
                }
                AssetDatabase.SaveAssets();
            }
            else ragLog.AppendLine("ERROR: layer or Health stat missing, nothing done");
            sb.Append(ragLog.ToString());
            UnityEngine.Object.DestroyImmediate(w);

            // 3. Review the new T-Pose.prefab (read only)
            sb.AppendLine("--- Review: " + TPose);
            var tp = AssetDatabase.LoadAssetAtPath<GameObject>(TPose);
            if (tp == null) sb.AppendLine("! not found");
            else
            {
                int playerLayer = LayerMask.NameToLayer("Player");
                sb.AppendLine("root tag: " + tp.tag + ", layer: " + LayerMask.LayerToName(tp.layer));
                sb.AppendLine("root components: " + string.Join(", ", tp.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name)));
                int bones = tp.GetComponentsInChildren<Rigidbody>(true).Length;
                int mdam = tp.GetComponentsInChildren<MonoBehaviour>(true).Count(c => c != null && c.GetType().Name == "MDamageable");
                sb.AppendLine("rigidbodies: " + bones + ", MDamageable: " + mdam);
                var animator = tp.GetComponent<Animator>();
                sb.AppendLine("animator: " + (animator != null ? (animator.avatar != null ? "avatar ok (" + (animator.avatar.isHuman ? "humanoid" : "generic") + ")" : "no avatar") : "none"));
                int flagged = tp.GetComponentsInChildren<Transform>(true).Count(t => t.CompareTag("Player") || (playerLayer >= 0 && t.gameObject.layer == playerLayer));
                sb.AppendLine("Player tag/layer flagged objects: " + flagged);
            }
        }
        catch (Exception e)
        {
            sb.AppendLine("EXCEPTION " + e);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        Directory.CreateDirectory("Logs");
        File.WriteAllText(LogPath, sb.ToString());
        AssetDatabase.SaveAssets();
        Debug.Log("OneShotInfectedFixes done, see " + LogPath);
    }
}
#endif
