// 2026-12-10 Claude: wires the restored farm event (Assets/-Data/Events/Farm) into the open Hills Farm scene.
// ParadiZe > Events > Set Up Farm Event In Open Scene. Safe to re-run: it reuses "Farm Event Runner", the named sacks and Sally.
//   Runner under "-- Farm Event": start node F01, cast by scene name (Sab (URP), Lucy Young, Fran as Bex, Kay Hill, Ed Hill as Mr Hill,
//   Farm Event Bird, Shotgun5), speaker profiles, the "[Marker] X" objects (+ Treeline), Farm Event Audio's AudioSource.
//   Adds Sack Sab / Sack Lucy / Sack Bex (copies of a burlap sack at the Supplies marker) and Sally (Infected Girl, AI off, at the House marker).
// The scene is marked dirty, not saved.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ItsNotSoBad.EditorTools
{
    public static class FarmEventSetup
    {
        const string NodeDir = "Assets/-Data/Events/Farm";
        const string SpeakerDir = "Assets/-Data/Events/Speakers";
        const string SallyPrefab = "Assets/-Infected/-Stage 1/Children/Infected Girl.prefab";

        static readonly Dictionary<string, string> CastObjects = new Dictionary<string, string>
        {
            { "Sab", "Sab (URP)" }, { "Lucy", "Lucy Young" }, { "Bex", "Fran" }, { "Kay", "Kay Hill" }, { "MrHill", "Ed Hill" },
            { "Bird", "Farm Event Bird" }, { "Shotgun", "Shotgun5" },
        };
        static readonly Dictionary<string, string> Speakers = new Dictionary<string, string>
        {
            { "Sab", "Sab" }, { "Lucy", "Lucy" }, { "Bex", "Bex (Fran stands in)" }, { "Kay", "Kay" }, { "MrHill", "Mr Hill (Ed)" }, { "Sally", "Sally" },
        };

        [MenuItem("ParadiZe/Events/Set Up Farm Event In Open Scene")]
        static void Menu() { Debug.Log(Run()); }

        public static string Run()
        {
            var sb = new StringBuilder();
            var scene = EditorSceneManager.GetActiveScene();
            var all = Resources.FindObjectsOfTypeAll<Transform>().Where(t => t.gameObject.scene == scene).ToList();
            Transform Find(string n) => all.FirstOrDefault(t => t.name == n);

            var root = Find("-- Farm Event");
            if (root == null) { root = new GameObject("-- Farm Event").transform; all.Add(root); sb.AppendLine("made -- Farm Event"); }

            var runnerT = Find("Farm Event Runner");
            if (runnerT == null) { runnerT = new GameObject("Farm Event Runner").transform; runnerT.SetParent(root, false); Undo.RegisterCreatedObjectUndo(runnerT.gameObject, "Farm Event"); }
            var runner = runnerT.GetComponent<HistoryEventRunner>() ?? Undo.AddComponent<HistoryEventRunner>(runnerT.gameObject);
            Undo.RecordObject(runner, "Farm Event");

            runner.startNode = AssetDatabase.FindAssets("t:HistoryEventNode", new[] { NodeDir })
                .Select(g => AssetDatabase.LoadAssetAtPath<HistoryEventNode>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(n => n != null && n.name.StartsWith("F01"));
            sb.AppendLine("start node: " + (runner.startNode != null ? runner.startNode.name : "MISSING"));

            // named sacks
            var sackSrc = all.FirstOrDefault(t => t.name.StartsWith("burlap_sack"));
            var supplies = Find("[Marker] Supplies");
            string[] sackNames = { "Sack Sab", "Sack Lucy", "Sack Bex" };
            for (int i = 0; i < sackNames.Length; i++)
            {
                if (Find(sackNames[i]) != null || sackSrc == null) continue;
                var s = Object.Instantiate(sackSrc.gameObject, sackSrc.parent);
                s.name = sackNames[i];
                if (supplies != null) s.transform.position = supplies.position + supplies.right * (i - 1) * 0.7f;
                Undo.RegisterCreatedObjectUndo(s, "Farm Event"); all.Add(s.transform);
                sb.AppendLine("made " + s.name);
            }

            // Sally
            var sally = Find("Sally");
            if (sally == null)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(SallyPrefab);
                if (pf != null)
                {
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
                    g.name = "Sally";
                    var hills = Find("The Hills"); if (hills != null) g.transform.SetParent(hills, true);
                    var house = Find("[Marker] House"); if (house != null) g.transform.position = house.position;
                    // scripted by the event: her own infected AI is off so she doesn't hunt the squad before the reveal
                    foreach (var b in g.GetComponentsInChildren<Behaviour>(true))
                        if (b != null && (b.GetType().Name == "InfectedBehavior" || b.GetType().Name.Contains("AIControl"))) b.enabled = false;
                    Undo.RegisterCreatedObjectUndo(g, "Farm Event"); sally = g.transform; all.Add(sally);
                    sb.AppendLine("made Sally (Infected Girl, AI off)");
                }
                else sb.AppendLine("Sally prefab MISSING: " + SallyPrefab);
            }

            // cast
            foreach (var c in runner.cast)
            {
                if (c == null) continue;
                string objName = CastObjects.TryGetValue(c.role, out var n) ? n : c.role == "Sally" ? "Sally" : c.role;
                var t = Find(objName);
                c.obj = t != null ? t.gameObject : null;
                if (Speakers.TryGetValue(c.role, out var sp)) c.profile = AssetDatabase.LoadAssetAtPath<SpeakerProfile>(SpeakerDir + "/" + sp + ".asset");
                sb.AppendLine("cast " + c.role + " -> " + (t != null ? t.name : "MISSING") + (c.profile != null ? " (speaker " + c.profile.name + ")" : ""));
            }

            // markers
            foreach (var m in runner.markers)
            {
                if (m == null) continue;
                var t = Find("[Marker] " + m.name) ?? Find(m.name);
                m.point = t;
                if (t == null) sb.AppendLine("marker " + m.name + " MISSING");
            }
            sb.AppendLine("markers: " + runner.markers.Count(m => m != null && m.point != null) + "/" + runner.markers.Count);

            var audio = Find("Farm Event Audio");
            if (audio != null) runner.audioSource = audio.GetComponent<AudioSource>() ?? Undo.AddComponent<AudioSource>(audio.gameObject);
            sb.AppendLine("audio source: " + (runner.audioSource != null));

            if (Object.FindFirstObjectByType<HistoryManager>() == null) { Undo.AddComponent<HistoryManager>(root.gameObject); sb.AppendLine("added HistoryManager"); }

            EditorUtility.SetDirty(runner);
            EditorSceneManager.MarkSceneDirty(scene);
            return sb.ToString();
        }
    }
}
