#if UNITY_EDITOR
// One-off tool (Claude 2026-11-24, for Sean): for every "<name>_Material.mat" under Assets/-Actors
// (the materials created for texture-only folders), set each FBX in the same folder to use that
// material for all of its material slots (material remap). Writes a Library marker when it finishes.
// Menu: ParadiZe > Actors > Attach Actor Materials (one-off; remove the menu item once it has run).
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.EditorTools
{
    public static class AttachActorMaterials
    {
        public const string MarkerPath = "Library/AttachActorMaterialsDone.txt";
        const string Root = "Assets/-Actors";

        [MenuItem("ParadiZe/Actors/Attach Actor Materials")]
        public static void Run()
        {
            var sb = new StringBuilder();
            int folders = 0, fbxMapped = 0, skipped = 0;

            var matPaths = AssetDatabase.FindAssets("t:Material", new[] { Root })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith("_Material.mat") && !p.Contains("pending deletion"))
                .ToList();

            foreach (var mp in matPaths)
            {
                string dir = Path.GetDirectoryName(mp).Replace('\\', '/');
                var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (mat == null) { skipped++; continue; }

                var fbxPaths = AssetDatabase.FindAssets("t:Model", new[] { dir })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)
                                && Path.GetDirectoryName(p).Replace('\\', '/') == dir)
                    .ToList();
                if (fbxPaths.Count == 0) { skipped++; sb.AppendLine("no fbx: " + dir); continue; }

                foreach (var ap in fbxPaths)
                {
                    var imp = AssetImporter.GetAtPath(ap) as ModelImporter;
                    if (imp == null) { skipped++; continue; }
                    if (imp.materialLocation != ModelImporterMaterialLocation.InPrefab)
                    {
                        imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
                        imp.SaveAndReimport();
                    }
                    var srcMats = AssetDatabase.LoadAllAssetsAtPath(ap).OfType<Material>().ToList();
                    if (srcMats.Count == 0) { skipped++; sb.AppendLine("no material slots: " + ap); continue; }

                    foreach (var sm in srcMats)
                        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), sm.name), mat);
                    imp.SaveAndReimport();
                    fbxMapped++;
                    sb.AppendLine(ap + " -> " + mp);
                }
                folders++;
            }

            File.WriteAllText(MarkerPath, "folders=" + folders + " fbx=" + fbxMapped + " skipped=" + skipped + "\n" + sb);
            Debug.Log("[AttachActorMaterials] folders=" + folders + " fbx=" + fbxMapped + " skipped=" + skipped);
        }
    }
}
#endif
