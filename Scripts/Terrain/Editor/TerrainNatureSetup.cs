using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.LevelTools
{
    /// Registers the project's nature prefabs as Terrain paint options:
    /// tree prefabs -> Paint Trees, grass/flower prefabs + grass card textures -> Paint Details.
    /// Keeps existing prototypes (nothing painted is lost), skips duplicates. Does not place anything.
    /// Multi-part prefabs get terrain-ready copies in -Nature/_TerrainReady (tree: LODGroup root, detail: one combined mesh).
    public static class TerrainNatureSetup
    {
        const string NatureRoot = "Assets/-Level Building/-Nature";
        const string ReadyFolder = NatureRoot + "/_TerrainReady";
        static readonly string[] GrassTextures =
        {
            NatureRoot + "/060 - Grass pack (lowpoly, game-ready)/textures/Grass_cards_RGBA.png",
            NatureRoot + "/060 - Grass pack (lowpoly, game-ready)/textures/Grass_tall_card_RGBA.png",
        };
        static readonly string[] SkipPath = { "/_Demo", "/Demo", "/_Misc", "/_Particles", "Generated Textured Prefabs", "/textures/", "/source/", "_DynamicClouds", "_TerrainReady" };
        static readonly string[] DetailWords = { "grass", "flower", "rose", "lily", "marigold", "carnation", "campion", "sunflower", "fern", "weed", "clover" };
        static readonly string[] CropWords = { "carrot", "onion", "peas", "potato", "pumpkin", "tomato", "wheat", "corn", "beet", "cotton", "grape", "cacao", "bed_", "bed ", "stick", "bark", "garden_", "branch", "stairs", "vase" };

        [MenuItem("ParadiZe/Level/Terrain/Add Trees, Grass + Flowers To Selected Terrains")]
        static void MenuSelected()
        {
            var terrains = Selection.gameObjects.Select(g => g.GetComponent<Terrain>()).Where(t => t && t.terrainData).ToList();
            if (terrains.Count == 0) { EditorUtility.DisplayDialog("Terrain Nature", "Select one or more Terrain objects first.", "OK"); return; }
            Debug.Log(Apply(terrains.Select(t => t.terrainData).Distinct()));
        }

        [MenuItem("ParadiZe/Level/Terrain/Add Trees, Grass + Flowers To All Game Terrains")]
        static void MenuAll() => Debug.Log(ApplyToGameTerrains());

        public static string ApplyToGameTerrains()
        {
            var datas = new List<TerrainData>();
            foreach (var g in AssetDatabase.FindAssets("t:TerrainData", new[] { "Assets/-Scenes 1" }))
                datas.Add(AssetDatabase.LoadAssetAtPath<TerrainData>(AssetDatabase.GUIDToAssetPath(g)));
            var nt = AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/New Terrain.asset");
            if (nt) datas.Add(nt);
            foreach (var t in Object.FindObjectsByType<Terrain>()) if (t.terrainData) datas.Add(t.terrainData);
            return Apply(datas.Where(d => d).Distinct());
        }

        static bool Has(string s, string[] words) { s = s.ToLowerInvariant(); return words.Any(s.Contains); }

        public static void Collect(List<GameObject> trees, List<GameObject> details, StringBuilder log)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { NatureRoot }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (SkipPath.Any(path.Contains)) continue;
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (Has(name, CropWords)) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!go) continue;
                bool rootMesh = go.GetComponent<MeshFilter>() && go.GetComponent<MeshRenderer>();
                if (Has(name, DetailWords))
                {
                    var d = rootMesh ? go : MakeDetailReady(go);
                    if (d) details.Add(d); else log?.AppendLine("skip detail (no mesh): " + path);
                    continue;
                }
                var t = go.GetComponent<LODGroup>() || rootMesh ? go : MakeTreeReady(go);
                if (t) trees.Add(t); else log?.AppendLine("skip tree (no renderers): " + path);
            }
        }

        static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(ReadyFolder)) AssetDatabase.CreateFolder(NatureRoot, "_TerrainReady");
        }

        // Tree with meshes only on children: prefab variant with a 1-level LODGroup on the root (Terrain accepts that).
        static GameObject MakeTreeReady(GameObject src)
        {
            if (src.GetComponentsInChildren<MeshRenderer>(true).Length == 0) return null;
            EnsureFolder();
            var outPath = ReadyFolder + "/" + src.name + "_Tree.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(outPath);
            if (existing) return existing;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            var lg = inst.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(0.01f, inst.GetComponentsInChildren<MeshRenderer>(true)) });
            lg.RecalculateBounds();
            var res = PrefabUtility.SaveAsPrefabAsset(inst, outPath);
            Object.DestroyImmediate(inst);
            return res;
        }

        // Detail with meshes on children: combine into one root mesh (Terrain details need MeshFilter+MeshRenderer on the root).
        static GameObject MakeDetailReady(GameObject src)
        {
            var mfs = src.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh && m.GetComponent<MeshRenderer>()).ToArray();
            if (mfs.Length == 0) return null;
            EnsureFolder();
            var outPath = ReadyFolder + "/" + src.name + "_Detail.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(outPath);
            if (existing) return existing;
            var cis = new List<CombineInstance>(); var mats = new List<Material>();
            var rootInv = src.transform.worldToLocalMatrix;
            foreach (var mf in mfs)
            {
                var mr = mf.GetComponent<MeshRenderer>();
                for (int i = 0; i < mf.sharedMesh.subMeshCount; i++)
                {
                    cis.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = i, transform = rootInv * mf.transform.localToWorldMatrix });
                    mats.Add(mr.sharedMaterials.Length > i ? mr.sharedMaterials[i] : mr.sharedMaterial);
                }
            }
            var mesh = new Mesh { name = src.name + "_Detail", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(cis.ToArray(), false, true);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, ReadyFolder + "/" + src.name + "_Detail.asset");
            var go = new GameObject(src.name + "_Detail");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            var res = PrefabUtility.SaveAsPrefabAsset(go, outPath);
            Object.DestroyImmediate(go);
            return res;
        }

        public static string Apply(IEnumerable<TerrainData> datas)
        {
            var log = new StringBuilder();
            var trees = new List<GameObject>(); var details = new List<GameObject>();
            Collect(trees, details, log);
            var texs = GrassTextures.Select(AssetDatabase.LoadAssetAtPath<Texture2D>).Where(t => t).ToList();
            log.Insert(0, $"Nature found: {trees.Count} trees, {details.Count} detail meshes, {texs.Count} grass textures\n");

            foreach (var td in datas)
            {
                Undo.RecordObject(td, "Add terrain nature");
                var tp = td.treePrototypes.ToList();
                int t0 = tp.Count;
                foreach (var go in trees)
                    if (!tp.Any(p => p.prefab == go)) tp.Add(new TreePrototype { prefab = go, bendFactor = 0f });
                td.treePrototypes = tp.ToArray();

                var dp = td.detailPrototypes.ToList();
                int d0 = dp.Count;
                foreach (var go in details)
                    if (!dp.Any(p => p.prototype == go))
                        dp.Add(new DetailPrototype
                        {
                            usePrototypeMesh = true, prototype = go, renderMode = DetailRenderMode.VertexLit, useInstancing = true,
                            minWidth = 0.8f, maxWidth = 1.2f, minHeight = 0.8f, maxHeight = 1.2f, noiseSpread = 0.3f,
                            healthyColor = Color.white, dryColor = new Color(0.85f, 0.85f, 0.75f)
                        });
                foreach (var tex in texs)
                    if (!dp.Any(p => p.prototypeTexture == tex))
                        dp.Add(new DetailPrototype
                        {
                            usePrototypeMesh = false, prototypeTexture = tex, renderMode = DetailRenderMode.GrassBillboard, useInstancing = false,
                            minWidth = 0.6f, maxWidth = 1.2f, minHeight = 0.5f, maxHeight = 1.0f, noiseSpread = 0.4f,
                            healthyColor = new Color(0.75f, 0.85f, 0.6f), dryColor = new Color(0.8f, 0.75f, 0.5f)
                        });
                td.detailPrototypes = dp.ToArray();
                td.RefreshPrototypes();
                EditorUtility.SetDirty(td);
                log.AppendLine($"{AssetDatabase.GetAssetPath(td)}: trees {t0}->{tp.Count}, details {d0}->{dp.Count}");
            }
            AssetDatabase.SaveAssets();
            return log.ToString();
        }
    }
}
