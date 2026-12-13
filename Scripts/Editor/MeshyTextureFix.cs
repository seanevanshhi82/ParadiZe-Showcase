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
    /// ParadiZe > Meshy > Fix Textures In Selection (Claude 2026-12-06, Sean).
    ///
    /// Meshy characters already in Assets were set up with only their base color: Meshy's normal, metallic and roughness
    /// maps sit unused next to it. For every URP Lit material in the selection whose _BaseMap has Meshy maps beside it:
    ///  1. Normal: the *_normal texture is set to Normal map import and put in _BumpMap (+ _NORMALMAP). Only when _BumpMap
    ///     is empty or wrongly holds the base color itself; a different normal map already there is left alone.
    ///  2. Metallic/Smoothness: URP reads smoothness from the metallic map's ALPHA, and Meshy gives roughness instead. A new
    ///     <stem>_MetallicSmoothness.png is written next to the maps: metallic in RGB, alpha = 1 - roughness. Works with the
    ///     separate *_metallic + *_roughness files and with the packed *_metallic_roughness (glTF: G = roughness,
    ///     B = metallic). Imported linear with alpha, put in _MetallicGlossMap (+ _METALLICSPECGLOSSMAP, smoothness from
    ///     metallic alpha, _Smoothness 1). Only when _MetallicGlossMap is empty or already ours.
    ///     Many remeshed Meshy exports carry a flat placeholder metallic map of 1.0 everywhere (would turn the character to
    ///     chrome); a metallic map that is fully metal everywhere is treated as 0 and reported.
    ///  3. Maps are matched by name (base "X.png" -> "X_normal.png" ...). If the names differ (renamed base color), a map
    ///     is still used when it is the ONLY one of its kind in that folder; otherwise it is reported as ambiguous.
    /// Select folders, materials, prefabs or models in the Project window. The Dry Run entry changes nothing and writes a
    /// report of what it would do. Changed .mat files are backed up first (_backups\meshy-texture-fix\). Nothing is
    /// deleted. Materials embedded inside an FBX are read-only and only reported. Safe to run again.
    /// </summary>
    public static class MeshyTextureFix
    {
        const string LitShader = "Universal Render Pipeline/Lit";
        static readonly string[] Exts = { ".png", ".jpg", ".jpeg", ".tga" };
        static readonly string[] BaseSuffixes = { "_basecolor", "_base_color", "_albedo", "_diffuse", "_color" };

        [MenuItem("ParadiZe/Meshy/Fix Textures In Selection (Dry Run)")]
        static void DryRun() => Run(false);

        [MenuItem("ParadiZe/Meshy/Fix Textures In Selection")]
        static void Apply()
        {
            if (!EditorUtility.DisplayDialog("Meshy texture fix",
                    "Hook up Meshy normal / metallic / roughness maps on the URP Lit materials in the selection?\n\n" +
                    "Changed materials are backed up to _backups/meshy-texture-fix. Run the Dry Run first to see the list.",
                    "Fix", "Cancel")) return;
            Run(true);
        }

        enum Kind { Normal, Rough, Metal, Packed }

        class Maps
        {
            public string Normal, Rough, Metal, Packed;
            public readonly List<string> Notes = new List<string>();
        }

        static void Run(bool apply)
        {
            var lit = Shader.Find(LitShader);
            if (lit == null) { Debug.LogError("Meshy texture fix: URP Lit shader not found."); return; }

            var mats = CollectMaterials();
            if (mats.Count == 0) { Debug.LogWarning("Meshy texture fix: select folders, materials, prefabs or models in the Project window first."); return; }

            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
            string backupRoot = Path.Combine(Directory.GetCurrentDirectory(), "_backups", "meshy-texture-fix", stamp);
            var report = new StringBuilder();
            report.AppendLine($"Meshy texture fix {(apply ? "APPLY" : "DRY RUN")} {stamp}, {mats.Count} materials in selection");
            int fixedCount = 0, embedded = 0, untouched = 0;
            var msCache = new Dictionary<string, string>(); // input set -> generated MetallicSmoothness path

            try
            {
                // .mat files, plus the materials embedded in model files (those are only reported)
                var work = new List<(string path, Material mat)>();
                foreach (var p in mats)
                {
                    if (p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) work.Add((p, AssetDatabase.LoadAssetAtPath<Material>(p)));
                    else foreach (var em in AssetDatabase.LoadAllAssetRepresentationsAtPath(p).OfType<Material>()) work.Add((p + " > " + em.name, em));
                }

                for (int i = 0; i < work.Count; i++)
                {
                    string matPath = work[i].path;
                    var mat = work[i].mat;
                    if (EditorUtility.DisplayCancelableProgressBar("Meshy texture fix", matPath, (float)i / work.Count)) break;

                    if (mat == null || mat.shader != lit) continue;
                    var baseTex = mat.GetTexture("_BaseMap") as Texture2D;
                    if (baseTex == null) continue;
                    string basePath = AssetDatabase.GetAssetPath(baseTex);
                    if (string.IsNullOrEmpty(basePath) || !File.Exists(basePath)) continue;

                    var maps = FindMaps(basePath);
                    if (maps.Normal == null && maps.Rough == null && maps.Metal == null && maps.Packed == null) continue; // not a Meshy set

                    bool isEmbedded = !AssetDatabase.GetAssetPath(mat).EndsWith(".mat", StringComparison.OrdinalIgnoreCase);
                    var lines = new List<string>();
                    foreach (var n in maps.Notes) lines.Add("  note: " + n);

                    // ---- what would change ----
                    var curBump = mat.GetTexture("_BumpMap");
                    bool bumpIsBase = curBump != null && curBump == baseTex;
                    bool setNormal = maps.Normal != null && (curBump == null || bumpIsBase);
                    bool clearBump = maps.Normal == null && bumpIsBase;
                    if (curBump != null && !bumpIsBase && maps.Normal != null && AssetDatabase.GetAssetPath(curBump) != maps.Normal)
                        lines.Add($"  normal: kept existing {AssetDatabase.GetAssetPath(curBump)}");

                    string roughSrc = maps.Rough ?? maps.Packed;
                    var curMG = mat.GetTexture("_MetallicGlossMap");
                    bool mgIsOurs = curMG != null && AssetDatabase.GetAssetPath(curMG).EndsWith("_MetallicSmoothness.png", StringComparison.OrdinalIgnoreCase);
                    bool setMS = roughSrc != null && curMG == null;   // already ours -> nothing to do (safe re-run)
                    if (roughSrc != null && curMG != null && !mgIsOurs)
                        lines.Add($"  metallic: kept existing {AssetDatabase.GetAssetPath(curMG)}");
                    if (mat.HasProperty("_WorkflowMode") && mat.GetFloat("_WorkflowMode") < 0.5f)
                        lines.Add("  WARNING: material uses the Specular workflow, metallic map has no effect");

                    if (!setNormal && !clearBump && !setMS)
                    {
                        untouched++;
                        if (lines.Count > 0) { report.AppendLine($"[no change] {matPath}"); foreach (var l in lines) report.AppendLine(l); }
                        continue;
                    }
                    if (isEmbedded)
                    {
                        embedded++;
                        report.AppendLine($"[embedded in FBX, read-only - extract materials first] {matPath}");
                        continue;
                    }

                    report.AppendLine($"[{(apply ? "fixed" : "would fix")}] {matPath}");
                    report.AppendLine($"  base: {basePath}");
                    if (setNormal) report.AppendLine($"  normal: {maps.Normal}{(bumpIsBase ? "  (replaces base color wrongly used as normal)" : "")}");
                    if (clearBump) report.AppendLine("  normal: cleared (it was the base color; no normal map found)");
                    if (setMS) report.AppendLine($"  metallic/smoothness from: {(maps.Rough != null ? $"{maps.Metal ?? "(no metallic: 0)"} + {maps.Rough}" : maps.Packed + " (packed)")}");
                    foreach (var l in lines) report.AppendLine(l);

                    if (!apply) { fixedCount++; continue; }

                    // ---- apply ----
                    Backup(matPath, backupRoot);

                    if (setNormal)
                    {
                        if (AssetImporter.GetAtPath(maps.Normal) is TextureImporter ni && ni.textureType != TextureImporterType.NormalMap)
                        { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }
                        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(maps.Normal));
                        mat.SetFloat("_BumpScale", 1f);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                    if (clearBump) { mat.SetTexture("_BumpMap", null); mat.DisableKeyword("_NORMALMAP"); }

                    if (setMS)
                    {
                        string key = $"{maps.Metal}|{maps.Rough}|{maps.Packed}";
                        if (!msCache.TryGetValue(key, out var msPath))
                        {
                            msPath = WriteMetallicSmoothness(maps, out string note);
                            if (note != null) report.AppendLine("  " + note);
                            msCache[key] = msPath;
                        }
                        if (msPath != null)
                        {
                            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(msPath));
                            mat.SetFloat("_Smoothness", 1f);                // multiplier on the map's alpha
                            mat.SetFloat("_SmoothnessTextureChannel", 0f);  // 0 = Metallic Alpha
                            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                            mat.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                            report.AppendLine($"  wrote/used {msPath}");
                        }
                    }
                    EditorUtility.SetDirty(mat);
                    fixedCount++;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (apply) AssetDatabase.SaveAssets();
            }

            report.AppendLine();
            report.AppendLine($"{(apply ? "Fixed" : "Would fix")}: {fixedCount}. Already fine / nothing to add: {untouched}. Embedded in FBX (not changed): {embedded}.");

            string reportDir = Path.Combine(Directory.GetCurrentDirectory(), "_backups", "meshy-texture-fix");
            Directory.CreateDirectory(reportDir);
            string reportPath = Path.Combine(reportDir, $"{(apply ? "report" : "dryrun")}_{stamp}.txt");
            File.WriteAllText(reportPath, report.ToString());
            Debug.Log($"Meshy texture fix {(apply ? "done" : "dry run")}: {(apply ? "fixed" : "would fix")} {fixedCount} materials, " +
                      $"{untouched} already fine, {embedded} embedded in FBX. Full report: {reportPath}\n\n{Truncate(report.ToString(), 12000)}");
        }

        // ---------- selection -> material asset paths ----------
        static List<string> CollectMaterials()
        {
            var result = new HashSet<string>();
            foreach (var obj in Selection.objects)
            {
                string p = AssetDatabase.GetAssetPath(obj);
                if (string.IsNullOrEmpty(p)) continue;
                if (AssetDatabase.IsValidFolder(p))
                {
                    foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { p })) result.Add(AssetDatabase.GUIDToAssetPath(g));
                    // prefabs / models in the folder may use materials stored elsewhere (or embedded in an FBX)
                    foreach (var g in AssetDatabase.FindAssets("t:Prefab t:Model", new[] { p })) AddDeps(AssetDatabase.GUIDToAssetPath(g), result);
                }
                else if (obj is Material) result.Add(p);
                else AddDeps(p, result);
            }
            return result.Where(x => !x.StartsWith("Packages/")).OrderBy(x => x).ToList();
        }

        static void AddDeps(string path, HashSet<string> into)
        {
            foreach (var d in AssetDatabase.GetDependencies(path, true))
                if (d.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) into.Add(d);
            // materials living inside a model file (not extracted): the model path stands for them (reported, read-only)
            foreach (var d in AssetDatabase.GetDependencies(path, true).Append(path))
                if (AssetImporter.GetAtPath(d) is ModelImporter && AssetDatabase.LoadAllAssetRepresentationsAtPath(d).OfType<Material>().Any())
                    into.Add(d);
        }

        // ---------- find Meshy maps next to a base color ----------
        static Maps FindMaps(string basePath)
        {
            var maps = new Maps();
            string dir = Path.GetDirectoryName(basePath);
            string baseStem = Path.GetFileNameWithoutExtension(basePath).ToLowerInvariant();
            foreach (var s in BaseSuffixes)
                if (baseStem.EndsWith(s)) { baseStem = baseStem.Substring(0, baseStem.Length - s.Length); break; }

            var files = Directory.GetFiles(dir)
                .Where(f => Exts.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .Select(f => f.Replace('\\', '/'))
                .ToList();

            maps.Normal = Pick(files, Kind.Normal, baseStem, maps.Notes);
            maps.Packed = Pick(files, Kind.Packed, baseStem, maps.Notes);
            maps.Rough = Pick(files, Kind.Rough, baseStem, maps.Notes);
            maps.Metal = Pick(files, Kind.Metal, baseStem, maps.Notes);
            return maps;
        }

        static bool IsKind(string stemLower, Kind k)
        {
            if (stemLower.EndsWith("_metallicsmoothness")) return false;
            switch (k)
            {
                case Kind.Normal: return stemLower.EndsWith("_normal") || stemLower == "normal";
                case Kind.Packed: return stemLower.EndsWith("_metallic_roughness");
                case Kind.Rough: return stemLower.EndsWith("_roughness") && !stemLower.EndsWith("_metallic_roughness");
                case Kind.Metal: return stemLower.EndsWith("_metallic");
            }
            return false;
        }

        static string Suffix(Kind k) => k == Kind.Normal ? "_normal" : k == Kind.Packed ? "_metallic_roughness" : k == Kind.Rough ? "_roughness" : "_metallic";

        static string Pick(List<string> files, Kind k, string baseStem, List<string> notes)
        {
            var ofKind = files.Where(f => IsKind(Path.GetFileNameWithoutExtension(f).ToLowerInvariant(), k)).ToList();
            if (ofKind.Count == 0) return null;
            var byName = ofKind.FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).ToLowerInvariant() == baseStem + Suffix(k));
            if (byName != null) return byName;
            if (ofKind.Count == 1) { notes.Add($"{k} matched by folder (name differs from base): {Path.GetFileName(ofKind[0])}"); return ofKind[0]; }
            notes.Add($"{k}: {ofKind.Count} candidates in folder, none named after the base color - not used");
            return null;
        }

        // ---------- build <stem>_MetallicSmoothness.png ----------
        static string WriteMetallicSmoothness(Maps maps, out string note)
        {
            note = null;
            string roughFile = maps.Rough ?? maps.Packed;
            string stem = Path.GetFileNameWithoutExtension(roughFile);
            stem = stem.Substring(0, stem.Length - (maps.Rough != null ? "_roughness" : "_metallic_roughness").Length);
            string outPath = Path.Combine(Path.GetDirectoryName(roughFile), stem + "_MetallicSmoothness.png").Replace('\\', '/');

            var inputs = new[] { maps.Rough, maps.Metal, maps.Packed }.Where(x => x != null).ToList();
            DateTime newestInput = inputs.Max(f => File.GetLastWriteTimeUtc(f));
            bool upToDate = File.Exists(outPath) && File.GetLastWriteTimeUtc(outPath) >= newestInput;

            if (!upToDate)
            {
                Texture2D rTex = null, mTex = null;
                try
                {
                    rTex = Load(roughFile);
                    int w = rTex.width, h = rTex.height;
                    var rPx = rTex.GetPixels32();
                    bool packed = maps.Rough == null;
                    byte[] rough = new byte[w * h], metal = new byte[w * h];
                    for (int i = 0; i < rPx.Length; i++) rough[i] = packed ? rPx[i].g : rPx[i].r;

                    if (packed) for (int i = 0; i < rPx.Length; i++) metal[i] = rPx[i].b;
                    else if (maps.Metal != null || maps.Packed != null)
                    {
                        // separate metallic (R), or the packed file's B when only the packed one exists
                        bool fromPacked = maps.Metal == null;
                        mTex = Load(fromPacked ? maps.Packed : maps.Metal);
                        var mPx = mTex.GetPixels32();
                        int mw = mTex.width, mh = mTex.height;
                        for (int y = 0; y < h; y++)
                        {
                            int my = mh == h ? y : y * mh / h;
                            for (int x = 0; x < w; x++)
                            {
                                int mx = mw == w ? x : x * mw / w;
                                var c = mPx[my * mw + mx];
                                metal[y * w + x] = fromPacked ? c.b : c.r;
                            }
                        }
                    }

                    if (metal.All(v => v >= 250))
                    {
                        Array.Clear(metal, 0, metal.Length);
                        note = "metallic map is 1.0 everywhere (Meshy placeholder) - treated as non-metal";
                    }

                    var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                    var px = new Color32[w * h];
                    for (int i = 0; i < px.Length; i++) { byte m = metal[i]; px[i] = new Color32(m, m, m, (byte)(255 - rough[i])); }
                    outTex.SetPixels32(px);
                    File.WriteAllBytes(outPath, outTex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(outTex);
                }
                catch (Exception e)
                {
                    note = $"could not build {outPath}: {e.Message}";
                    return null;
                }
                finally
                {
                    if (rTex != null) UnityEngine.Object.DestroyImmediate(rTex);
                    if (mTex != null) UnityEngine.Object.DestroyImmediate(mTex);
                }
                AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            }

            if (AssetImporter.GetAtPath(outPath) is TextureImporter ti &&
                (ti.sRGBTexture || ti.alphaSource != TextureImporterAlphaSource.FromInput || ti.alphaIsTransparency || ti.textureType != TextureImporterType.Default))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
                ti.SaveAndReimport();
            }
            return outPath;
        }

        // read the image file itself (no importer change, no Read/Write flag needed)
        static Texture2D Load(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!t.LoadImage(File.ReadAllBytes(path)))
            {
                UnityEngine.Object.DestroyImmediate(t);
                throw new Exception("unreadable image " + path);
            }
            return t;
        }

        static void Backup(string assetPath, string backupRoot)
        {
            string dst = Path.Combine(backupRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(assetPath, dst, true);
            if (File.Exists(assetPath + ".meta")) File.Copy(assetPath + ".meta", dst + ".meta", true);
        }

        static string Truncate(string s, int max) => s.Length <= max ? s : s.Substring(0, max) + "\n... (see the report file)";
    }
}
#endif
