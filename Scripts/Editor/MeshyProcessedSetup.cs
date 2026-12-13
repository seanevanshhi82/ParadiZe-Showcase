#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.EditorTools
{
    /// <summary>
    /// ParadiZe > Meshy > Set Up Selected Folders (Claude 2026-12-06, Sean).
    ///
    /// For folders made by the Blender Meshy pipeline (MeshyProcessed\Name\: Name.fbx, Name_BaseColor.png,
    /// Name_Normal.png, Name_MetallicSmoothness.png; plus Name_Rigged.fbx from Mixamo / AccuRIG, which gets the same
    /// material) once they have been dragged into Assets:
    ///  1. Texture import settings: Normal -> Normal map; MetallicSmoothness -> linear (sRGB off), alpha kept;
    ///     all capped at 2048.
    ///  2. Creates (or updates) a URP Lit material Name_Mat.mat in the folder: base, normal, metallic map with
    ///     smoothness from the metallic map's alpha.
    ///  3. Remaps the FBX's material to Name_Mat.
    /// Select one or more folders in the Project window (or files inside them), then run it. Safe to run again.
    /// </summary>
    public static class MeshyProcessedSetup
    {
        [MenuItem("ParadiZe/Meshy/Set Up Selected Folders")]
        static void Run()
        {
            var folders = Selection.objects
                .Select(AssetDatabase.GetAssetPath)
                .Where(p => !string.IsNullOrEmpty(p))
                .Select(p => AssetDatabase.IsValidFolder(p) ? p : Path.GetDirectoryName(p).Replace('\\', '/'))
                .Distinct().ToList();
            if (folders.Count == 0) { Debug.LogWarning("Meshy setup: select one or more folders in the Project window."); return; }

            // a selected parent folder (e.g. MeshyProcessed) means: every subfolder that holds a pipeline FBX
            var targets = folders.SelectMany(f => AssetDatabase.FindAssets("t:Model", new[] { f })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => File.Exists(Stem(p) + "_BaseColor.png")))
                .Distinct().ToList();
            if (targets.Count == 0) { Debug.LogWarning("Meshy setup: no Name.fbx + Name_BaseColor.png pairs found in the selection."); return; }

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) { Debug.LogError("Meshy setup: URP Lit shader not found."); return; }

            int done = 0;
            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (var fbx in targets) SetTextureImporters(fbx);
            }
            finally { AssetDatabase.StopAssetEditing(); }

            foreach (var fbx in targets)
            {
                if (SetUpOne(fbx, lit)) done++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Meshy setup: {done}/{targets.Count} models set up.");
        }

        // Name.fbx and the rigged Name_Rigged.fbx (Mixamo / AccuRIG export) share Name_BaseColor.png etc.
        static string Stem(string fbx)
        {
            string s = Path.ChangeExtension(fbx, null).Replace('\\', '/');
            return s.EndsWith("_Rigged") ? s.Substring(0, s.Length - "_Rigged".Length) : s;
        }

        static void SetTextureImporters(string fbx)
        {
            void Set(string path, System.Action<TextureImporter> edit)
            {
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    ti.maxTextureSize = 2048;
                    edit(ti);
                    ti.SaveAndReimport();
                }
            }
            Set(Stem(fbx) + "_BaseColor.png", ti => { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.alphaSource = TextureImporterAlphaSource.None; });
            Set(Stem(fbx) + "_Normal.png", ti => { ti.textureType = TextureImporterType.NormalMap; });
            Set(Stem(fbx) + "_MetallicSmoothness.png", ti =>
            {
                ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false;
            });
        }

        static bool SetUpOne(string fbx, Shader lit)
        {
            string stem = Stem(fbx), name = Path.GetFileName(stem);
            var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(stem + "_BaseColor.png");
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(stem + "_Normal.png");
            var ms = AssetDatabase.LoadAssetAtPath<Texture2D>(stem + "_MetallicSmoothness.png");
            if (baseTex == null) { Debug.LogWarning($"Meshy setup: {name}: no base color texture, skipped."); return false; }

            string matPath = stem + "_Mat.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(lit) { name = name + "_Mat" }; AssetDatabase.CreateAsset(mat, matPath); }
            else mat.shader = lit;

            mat.SetTexture("_BaseMap", baseTex);
            mat.SetColor("_BaseColor", Color.white);
            if (nrm != null) { mat.SetTexture("_BumpMap", nrm); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP"); }
            if (ms != null)
            {
                mat.SetTexture("_MetallicGlossMap", ms);
                mat.SetFloat("_Smoothness", 1f);                // multiplier on the map's alpha
                mat.SetFloat("_SmoothnessTextureChannel", 0f);  // 0 = Metallic Alpha
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            EditorUtility.SetDirty(mat);

            if (AssetImporter.GetAtPath(fbx) is ModelImporter mi)
            {
                foreach (var src in AssetDatabase.LoadAllAssetRepresentationsAtPath(fbx).OfType<Material>())
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name), mat);
                // materials embedded in the FBX are the Blender ones; the remap above replaces them
                foreach (var kv in mi.GetExternalObjectMap().Where(kv => kv.Key.type == typeof(Material)))
                    mi.AddRemap(kv.Key, mat);
                mi.SaveAndReimport();
            }
            return true;
        }
    }
}
#endif
