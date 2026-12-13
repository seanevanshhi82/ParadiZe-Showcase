#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.EditorTools
{
    /// <summary>
    /// ParadiZe > Models > Untick "Search Textures Globally" ... (Claude 2026-12-06, Sean).
    ///
    /// Unity 6.6 shows the old "External (Legacy)" material location as the "Search Textures Globally" box on a model's
    /// Materials tab, and every import of such a model logs "MaterialLocation.External is obsolete". This tool switches
    /// those models to Use Embedded Materials (box unticked) - and keeps their look:
    ///  1. Before the switch it records which material each renderer slot shows.
    ///  2. Switches materialLocation to InPrefab (= the box unticked). Unity reimports the model.
    ///  3. Any slot that now shows the FBX's built-in material instead of the .mat it had before is remapped back to that
    ///     .mat (Materials tab > On Demand Remap), so characters keep their materials.
    /// Every changed .meta is backed up first (_backups\material-location\time\). Works in batches; Cancel stops after
    /// the current batch and running again carries on (already-fixed models are skipped). The dry run only counts.
    /// </summary>
    public static class ModelMaterialLocationFix
    {
        const int BatchSize = 150;

        [MenuItem("ParadiZe/Models/Untick Search Textures Globally - Dry Run (Whole Project)")]
        static void DryRunAll() => Run(AllModels(), false);

        [MenuItem("ParadiZe/Models/Untick Search Textures Globally (Selection)")]
        static void FixSelection() => Run(SelectedModels(), true);

        [MenuItem("ParadiZe/Models/Untick Search Textures Globally (Whole Project)")]
        static void FixAll()
        {
            var list = AllModels();
            if (!EditorUtility.DisplayDialog("Untick Search Textures Globally",
                    $"{list.Count} models have the box ticked. Each one is reimported, which can take a long time " +
                    "(the animation FBXs are most of them).\n\nYou can Cancel between batches and run it again later to continue.",
                    "Start", "Cancel")) return;
            Run(list, true);
        }

        // ---------- which models ----------
        static bool IsLegacy(ModelImporter mi) => (int)mi.materialLocation == 0; // 0 = External (obsolete)

        static List<string> Filter(IEnumerable<string> paths) => paths
            .Where(p => p.StartsWith("Assets/") && AssetImporter.GetAtPath(p) is ModelImporter mi && IsLegacy(mi))
            .Distinct().OrderBy(p => p).ToList();

        static List<string> AllModels() =>
            Filter(AssetDatabase.FindAssets("t:Model", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath));

        static List<string> SelectedModels()
        {
            var paths = new List<string>();
            foreach (var o in Selection.objects)
            {
                string p = AssetDatabase.GetAssetPath(o);
                if (string.IsNullOrEmpty(p)) continue;
                if (AssetDatabase.IsValidFolder(p)) paths.AddRange(AssetDatabase.FindAssets("t:Model", new[] { p }).Select(AssetDatabase.GUIDToAssetPath));
                else paths.Add(p);
            }
            return Filter(paths);
        }

        // ---------- run ----------
        static void Run(List<string> models, bool apply)
        {
            if (models.Count == 0) { Debug.Log("Untick Search Textures Globally: no models with the box ticked in that selection."); return; }

            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
            string root = Path.Combine(Directory.GetCurrentDirectory(), "_backups", "material-location");
            Directory.CreateDirectory(root);
            var report = new StringBuilder();

            if (!apply)
            {
                report.AppendLine($"DRY RUN {stamp}: {models.Count} models have Search Textures Globally ticked (MaterialLocation External).");
                foreach (var g in models.GroupBy(p => string.Join("/", p.Split('/').Take(3))).OrderByDescending(g => g.Count()))
                    report.AppendLine($"  {g.Count(),6}  {g.Key}");
                report.AppendLine();
                foreach (var p in models) report.AppendLine(p);
                string dry = Path.Combine(root, $"dryrun_{stamp}.txt");
                File.WriteAllText(dry, report.ToString());
                Debug.Log($"Untick Search Textures Globally (dry run): {models.Count} models would be switched. List: {dry}");
                return;
            }

            string backupDir = Path.Combine(root, stamp);
            int done = 0, relinked = 0, failed = 0;
            bool cancelled = false;
            report.AppendLine($"APPLY {stamp}: {models.Count} models");

            for (int start = 0; start < models.Count && !cancelled; start += BatchSize)
            {
                var batch = models.Skip(start).Take(BatchSize).ToList();
                if (EditorUtility.DisplayCancelableProgressBar("Untick Search Textures Globally",
                        $"Batch {start / BatchSize + 1}/{(models.Count + BatchSize - 1) / BatchSize}: {batch[0]}", (float)start / models.Count))
                { cancelled = true; break; }

                // 1. record what each renderer slot shows now
                var before = new Dictionary<string, Dictionary<string, Material>>();
                foreach (var p in batch) before[p] = SlotMaterials(p);

                // 2. switch, all imports of the batch together
                try
                {
                    AssetDatabase.StartAssetEditing();
                    foreach (var p in batch)
                    {
                        try
                        {
                            BackupMeta(p, backupDir);
                            var mi = (ModelImporter)AssetImporter.GetAtPath(p);
                            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                            mi.SaveAndReimport();
                        }
                        catch (Exception e) { failed++; report.AppendLine($"  FAILED {p}: {e.Message}"); }
                    }
                }
                finally { AssetDatabase.StopAssetEditing(); }

                // 3. slots that lost their .mat -> remap the embedded source material back to it
                var toReimport = new List<string>();
                foreach (var p in batch)
                {
                    var was = before[p];
                    if (was.Count == 0) { done++; continue; }
                    var now = SlotMaterials(p);
                    var mi = (ModelImporter)AssetImporter.GetAtPath(p);
                    bool changed = false;
                    foreach (var kv in now)
                    {
                        if (!was.TryGetValue(kv.Key, out var old) || old == null || kv.Value == old) continue;
                        bool nowEmbedded = kv.Value != null && AssetDatabase.GetAssetPath(kv.Value) == p;
                        bool oldIsFile = AssetDatabase.GetAssetPath(old).EndsWith(".mat", StringComparison.OrdinalIgnoreCase);
                        if (nowEmbedded && oldIsFile)
                        {
                            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Value.name), old);
                            changed = true;
                        }
                        else report.AppendLine($"  CHECK {p}  slot {kv.Key}: was {Describe(old)}, now {Describe(kv.Value)}");
                    }
                    if (changed) { toReimport.Add(p); relinked++; report.AppendLine($"  relinked materials: {p}"); }
                    done++;
                }
                if (toReimport.Count > 0)
                {
                    try
                    {
                        AssetDatabase.StartAssetEditing();
                        foreach (var p in toReimport) ((ModelImporter)AssetImporter.GetAtPath(p)).SaveAndReimport();
                    }
                    finally { AssetDatabase.StopAssetEditing(); }
                }
                EditorUtility.UnloadUnusedAssetsImmediate(); // keep memory flat over thousands of models
            }
            EditorUtility.ClearProgressBar();

            report.AppendLine();
            report.AppendLine($"Switched {done}/{models.Count}{(cancelled ? " (cancelled - run again to continue)" : "")}. " +
                              $"Materials re-linked on {relinked}. Failed {failed}. Lines marked CHECK need a look.");
            string path = Path.Combine(root, $"report_{stamp}.txt");
            File.WriteAllText(path, report.ToString());
            Debug.Log($"Untick Search Textures Globally: switched {done}/{models.Count} models, re-linked materials on {relinked}, " +
                      $"failed {failed}{(cancelled ? ", cancelled" : "")}. Report: {path}. .meta backups: {backupDir}");
        }

        // renderer hierarchy path + slot index -> material it shows
        static Dictionary<string, Material> SlotMaterials(string modelPath)
        {
            var result = new Dictionary<string, Material>();
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (go == null) return result;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                string path = r.transform == go.transform ? r.name : AnimationUtility.CalculateTransformPath(r.transform, go.transform);
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) result[$"{path}#{i}"] = mats[i];
            }
            return result;
        }

        static string Describe(Material m) => m == null ? "none" : $"{m.name} ({AssetDatabase.GetAssetPath(m)})";

        static void BackupMeta(string assetPath, string backupDir)
        {
            string meta = assetPath + ".meta";
            if (!File.Exists(meta)) return;
            string dst = Path.Combine(backupDir, meta.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(meta, dst, true);
        }
    }
}
#endif
