using System.IO;
using UnityEditor;
using UnityEngine;

// Sets every texture in Assets/Classic_Zombie_FatMan to max size 2048 with Crunch compression (all platforms).
// Source TGAs are not changed; only import settings. Log: Logs/FatmanTextureShrink.txt
public static class FatmanTextureShrink
{
    [MenuItem("Tools/Claude/Shrink FatMan Zombie Textures")]
    static void Run()
    {
        var log = new System.Text.StringBuilder($"FatMan texture shrink {System.DateTime.Now}\n");
        int n = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Classic_Zombie_FatMan" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.crunchedCompression = true;
                ti.compressionQuality = 50;
                foreach (var plat in new[] { "Standalone", "Android", "iPhone", "WebGL" })
                {
                    var s = ti.GetPlatformTextureSettings(plat);
                    if (s.overridden && s.maxTextureSize > 2048) { s.maxTextureSize = 2048; ti.SetPlatformTextureSettings(s); }
                }
                ti.SaveAndReimport();
                log.AppendLine("  " + p); n++;
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        log.AppendLine($"done: {n} textures");
        File.WriteAllText("Logs/FatmanTextureShrink.txt", log.ToString());
        Debug.Log($"[FatmanTextureShrink] {n} textures set to 2048 + Crunch");
    }
}
