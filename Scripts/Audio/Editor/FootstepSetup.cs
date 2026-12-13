// Builds the Footstep Library from the SK footstep pack and adds Footsteps to characters (Claude 2026-12-01, Sean).
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.Audio.EditorTools
{
    public static class FootstepSetup
    {
        public const string LibraryPath = "Assets/-Data/Footstep Library.asset";
        const string Pack = "Assets/-SFX/Essential_Footsteps_SFX_SK";

        [MenuItem("ParadiZe/Audio/Build Footstep Library")]
        public static void BuildMenu() { var l = Library(true); Selection.activeObject = l; Debug.Log("Footstep Library: " + l.banks.Length + " surfaces"); }

        /// <summary> Loads the library, building / refreshing it from the SK pack when missing (or rebuild = true). </summary>
        public static FootstepLibrary Library(bool rebuild = false)
        {
            var lib = AssetDatabase.LoadAssetAtPath<FootstepLibrary>(LibraryPath);
            if (lib != null && !rebuild) return lib;
            bool fresh = lib == null;
            if (fresh) { lib = ScriptableObject.CreateInstance<FootstepLibrary>(); if (!AssetDatabase.IsValidFolder("Assets/-Data")) AssetDatabase.CreateFolder("Assets", "-Data"); }
            var old = lib.banks ?? new FootstepLibrary.SurfaceBank[0];
            lib.banks = System.Enum.GetValues(typeof(SurfaceKind)).Cast<SurfaceKind>().Where(k => k != SurfaceKind.Default)
                .Select(k =>
                {
                    var clips = AssetDatabase.FindAssets("t:AudioClip", new[] { Pack + "/" + k }).Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).Where(c => c != null).OrderBy(c => c.name).ToArray();
                    var prev = old.FirstOrDefault(b => b != null && b.surface == k);
                    return new FootstepLibrary.SurfaceBank
                    {
                        surface = k,
                        noiseMultiplier = prev != null ? prev.noiseMultiplier : DefaultNoise(k),
                        walk = clips.Where(c => c.name.Contains("_Walk_") && !c.name.Contains("Stop")).ToArray(),
                        stop = clips.Where(c => c.name.Contains("Walk_Stop")).ToArray(),
                        jump = clips.Where(c => c.name.Contains("_Jump_")).ToArray(),
                        land = clips.Where(c => c.name.Contains("_Land_")).ToArray(),
                    };
                }).Where(b => b.walk.Length > 0).ToArray();
            lib.fallbackSurface = SurfaceKind.Dirt;
            if (fresh) AssetDatabase.CreateAsset(lib, LibraryPath); else EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return lib;
        }

        static float DefaultNoise(SurfaceKind k) => k switch
        {
            SurfaceKind.Glass => 1.6f, SurfaceKind.Metal => 1.4f, SurfaceKind.Gravel => 1.3f, SurfaceKind.Leaves => 1.2f, SurfaceKind.Wood => 1.1f,
            SurfaceKind.Sand => 0.7f, SurfaceKind.Snow => 0.7f, SurfaceKind.Dirt => 0.85f, _ => 1f,
        };

        /// <summary> Character Setup step: footsteps with sounds; survivors make noise the infected hear, infected only play sounds. </summary>
        public static void AddTo(GameObject go, StringBuilder log, bool infected)
        {
            var fs = go.GetComponent<ParadiZeFootsteps>();
            if (fs != null) { if (fs.library == null) fs.library = Library(); log.AppendLine("~ Footsteps already there (Loudness " + fs.loudness + ")"); return; }
            fs = go.AddComponent<ParadiZeFootsteps>();
            fs.library = Library();
            fs.emitNoise = !infected;
            if (infected) fs.soundVolume = 0.45f;
            log.AppendLine(infected ? "+ Footsteps (surface sounds only)" : "+ Footsteps (surface sounds + noise the infected hear; set Loudness per character)");
        }

        [MenuItem("ParadiZe/Audio/Add Footsteps To Selected")]
        static void AddSelected()
        {
            var sb = new StringBuilder();
            foreach (var go in Selection.gameObjects) { Undo.RegisterFullObjectHierarchyUndo(go, "Add Footsteps"); AddTo(go, sb, go.GetComponent<InfectedBehavior>() != null); EditorUtility.SetDirty(go); }
            Debug.Log(sb.ToString());
        }
    }
}
