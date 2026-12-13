#if UNITY_EDITOR
// ParadiZe > Combat > Momentum menu (Claude 2026-11-19).
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ParadiZe.Combat.Advantage.EditorTools
{
    public static class MomentumSetup
    {
        public const string AssetPath = "Assets/-Scripts/-Combat/Momentum/Resources/Momentum Balance.asset";

        [MenuItem("ParadiZe/Combat/Momentum/Select Balance Asset")]
        public static void SelectBalance()
        {
            var a = AssetDatabase.LoadAssetAtPath<MomentumBalance>(AssetPath);
            if (a == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
                a = ScriptableObject.CreateInstance<MomentumBalance>();
                AssetDatabase.CreateAsset(a, AssetPath);
                AssetDatabase.SaveAssets();
            }
            Selection.activeObject = a; EditorGUIUtility.PingObject(a);
        }

        // Menu "ParadiZe/Combat/Momentum/Add Momentum To Selected" removed 2026-11-19 (already run / covered by Character Setup); method kept.
        public static void AddToSelected()
        {
            int n = 0;
            foreach (var go in Selection.gameObjects)
            {
                if (go.GetComponent<Momentum>() != null) continue;
                var m = Undo.AddComponent<Momentum>(go); SetStageFromPath(m); EditorUtility.SetDirty(go); n++;
            }
            Debug.Log($"[Momentum] added to {n} object(s).");
        }

        // Menu "ParadiZe/Combat/Momentum/Create Starter Traits" removed 2026-11-19 (already run / covered by Character Setup); method kept.
        public static void CreateStarterTraits()
        {
            const string dir = "Assets/-Scripts/-Combat/Momentum/Traits";
            Directory.CreateDirectory(dir);
            Make(dir, "Loner", "Fights best alone: allies help less, small bonus with nobody close.", t => { t.supportReceivedMultiplier = 0.5f; t.soloScoreBonus = 10f; });
            Make(dir, "Born Leader", "Allies near them fight harder.", t => { t.supportGivenMultiplier = 1.5f; });
            Make(dir, "Team Player", "Gives and gets more from close support.", t => { t.supportGivenMultiplier = 1.25f; t.supportReceivedMultiplier = 1.25f; });
            Make(dir, "Opportunist", "More crit and status-effect chance fighting alongside a buddy.", t => { t.critChanceWithBuddy = 0.1f; t.statusChanceWithBuddy = 0.1f; });
            AssetDatabase.SaveAssets();
        }

        static void Make(string dir, string n, string desc, System.Action<MomentumTrait> set)
        {
            string p = dir + "/" + n + ".asset";
            if (AssetDatabase.LoadAssetAtPath<MomentumTrait>(p) != null) return;   // never overwrite Sean's edits
            var t = ScriptableObject.CreateInstance<MomentumTrait>();
            t.displayName = n; t.description = desc; set(t);
            AssetDatabase.CreateAsset(t, p);
        }

        /// <summary> Infected stage from the prefab's folder ("-Stage 2" etc.). </summary>
        public static void SetStageFromPath(Momentum m)
        {
            if (m == null) return;
            string p = AssetDatabase.GetAssetPath(m.gameObject);
            if (string.IsNullOrEmpty(p)) p = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(m.gameObject);
            if (string.IsNullOrEmpty(p)) return;
            var match = System.Text.RegularExpressions.Regex.Match(p, @"Stage\s*(\d)");
            if (match.Success) m.infectedStage = Mathf.Clamp(int.Parse(match.Groups[1].Value), 1, 3);
        }
    }
}
#endif
