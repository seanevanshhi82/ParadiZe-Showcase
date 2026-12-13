// ParadiZe Ground Kill setup (Claude 2026-11-19, Sean added "Ground Kills" sub-states to every weapon mode in AC Human v6).
// Menu ParadiZe > Combat > Ground Kill > Wire Everything. Only adds things; safe to run again. Backs up first.
//  1. AC Human v6, layer Modes (Full Body): each weapon sub-state machine's "Ground Kills/Ground Kill" state gets the
//     ModeBehaviour of that weapon (copied from one of its attack states) and an Any State transition
//     ModeOn + Mode == <weapon mode ID> * 1000 + 50. The mode ID per sub-state is read from its existing attack transitions.
//  2. Infected animator controller(s): FaceDown_GetStab / FaceUp_GetStab states added to the base layer (no transitions;
//     Downed Finisher cross-fades into them on the victim when the stab lands).
//  3. Fran.prefab: every weapon mode found in step 1 gets ability 50 "Ground Kill" (a copy of its first ability), and a
//     Downed Finisher component (Use Weapon Modes on, ability 50, instant kill).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MalbersAnimations.Controller;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ParadiZe.Combat.EditorTools
{
    public static class GroundKillSetup
    {
        public const int Ability = 50;
        const string HumanAC = "Assets/Malbers Animations/Common/Human Anims/AC Human v6.controller";
        const string FranPath = "Assets/-   Hilton Head Island/-   Main/Fran.prefab";
        const string Layer = "Modes (Full Body)";

        static string BackupDir => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "_backups", "ground-kill-" + System.DateTime.Now.ToString("yyyy-MM-dd"));
        static void Backup(string assetPath)
        {
            var root = Directory.GetParent(Application.dataPath).FullName;
            var dst = Path.Combine(BackupDir, Path.GetFileName(assetPath));
            Directory.CreateDirectory(BackupDir);
            if (!File.Exists(dst)) File.Copy(Path.Combine(root, assetPath), dst);
        }

        // Menu "ParadiZe/Combat/Ground Kill/Wire Everything" removed 2026-11-19 (already run / covered by Character Setup); method kept.
        public static string WireEverything()
        {
            var log = new StringBuilder();
            var modes = WireHumanAnimator(log);
            WireInfectedAnimators(log);
            AddToFran(modes, log);
            AssetDatabase.SaveAssets();
            Debug.Log("[GroundKillSetup]\n" + log);
            return log.ToString();
        }

        static IEnumerable<AnimatorState> AllStates(AnimatorStateMachine sm)
        {
            foreach (var s in sm.states) yield return s.state;
            foreach (var c in sm.stateMachines) foreach (var s in AllStates(c.stateMachine)) yield return s;
        }

        /// <summary> Returns the weapon mode IDs that now have a wired Ground Kill. </summary>
        static List<int> WireHumanAnimator(StringBuilder log)
        {
            var ids = new List<int>();
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(HumanAC);
            Backup(HumanAC);
            var root = ac.layers.First(l => l.name == Layer).stateMachine;
            foreach (var child in root.stateMachines)
            {
                var sm = child.stateMachine;
                var gkSm = sm.stateMachines.Select(x => x.stateMachine).FirstOrDefault(x => x.name == "Ground Kills");
                var gk = gkSm != null ? gkSm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Ground Kill") : null;
                if (gk == null) continue;
                var mine = new HashSet<AnimatorState>(AllStates(sm));
                // mode ID: from an existing Any State transition into one of this sub-state's attack states
                AnimatorStateTransition sample = root.anyStateTransitions.FirstOrDefault(t => t.destinationState != null && mine.Contains(t.destinationState)
                    && t.conditions.Any(c => c.parameter == "Mode" && c.mode == AnimatorConditionMode.Equals && c.threshold >= 1000f));
                if (sample == null) { log.AppendLine($"! {sm.name}: no attack transition found, skipped"); continue; }
                int modeId = Mathf.FloorToInt(sample.conditions.First(c => c.parameter == "Mode").threshold / 1000f);
                int value = modeId * 1000 + Ability;

                if (!gk.behaviours.Any(b => b is ModeBehaviour))
                    foreach (var b in sample.destinationState.behaviours.Where(b => b is ModeBehaviour))
                    {
                        var nb = gk.AddStateMachineBehaviour(b.GetType());
                        EditorUtility.CopySerialized(b, nb);
                    }
                if (!root.anyStateTransitions.Any(t => t.destinationState == gk))
                {
                    var any = root.AddAnyStateTransition(gk);
                    any.hasExitTime = false; any.duration = 0.1f; any.canTransitionToSelf = false;
                    any.interruptionSource = sample.interruptionSource; any.hasFixedDuration = sample.hasFixedDuration;
                    any.AddCondition(AnimatorConditionMode.If, 0, "ModeOn");
                    any.AddCondition(AnimatorConditionMode.Equals, value, "Mode");
                    log.AppendLine($"+ {sm.name}: Any State -> Ground Kill on Mode {value}");
                }
                else log.AppendLine($"= {sm.name}: already wired (Mode {value})");
                if (!ids.Contains(modeId)) ids.Add(modeId);
            }
            EditorUtility.SetDirty(ac);
            return ids;
        }

        static void WireInfectedAnimators(StringBuilder log)
        {
            var human = AssetDatabase.LoadAssetAtPath<AnimatorController>(HumanAC);
            Motion down = null, up = null;
            foreach (var s in AllStates(human.layers.First(l => l.name == Layer).stateMachine))
            { if (s.name == "FaceDown_GetStab") down = s.motion; if (s.name == "FaceUp_GetStab") up = s.motion; }
            var done = new HashSet<RuntimeAnimatorController>();
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/-Infected" }))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g));
                if (go == null || go.GetComponent<InfectedBehavior>() == null) continue;
                var anim = go.GetComponentInChildren<Animator>(true);
                var ac = anim != null ? anim.runtimeAnimatorController as AnimatorController : null;
                if (ac == null || !done.Add(ac)) continue;
                var path = AssetDatabase.GetAssetPath(ac);
                Backup(path);
                var baseSm = ac.layers[0].stateMachine;
                foreach (var (n, m) in new[] { ("FaceDown_GetStab", down), ("FaceUp_GetStab", up) })
                {
                    if (m == null || AllStates(baseSm).Any(s => s.name == n)) continue;
                    var st = baseSm.AddState(n, new Vector3(-300, 400 + (n.Contains("Up") ? 60 : 0), 0));
                    st.motion = m;
                    log.AppendLine($"+ {Path.GetFileName(path)}: state {n}");
                }
                EditorUtility.SetDirty(ac);
            }
        }

        static void AddToFran(List<int> modeIds, StringBuilder log)
        {
            Backup(FranPath);
            var root = PrefabUtility.LoadPrefabContents(FranPath);
            try
            {
                var animal = root.GetComponentInChildren<MAnimal>(true);
                var so = new SerializedObject(animal);
                var modes = so.FindProperty("modes");
                for (int i = 0; i < modes.arraySize; i++)
                {
                    var m = modes.GetArrayElementAtIndex(i);
                    var id = m.FindPropertyRelative("ID").objectReferenceValue as MalbersAnimations.ModeID;
                    if (id == null || !modeIds.Contains(id.ID)) continue;
                    var abil = m.FindPropertyRelative("Abilities");
                    bool has = false;
                    for (int a = 0; a < abil.arraySize; a++)
                        if (abil.GetArrayElementAtIndex(a).FindPropertyRelative("Index.ConstantValue").intValue == Ability) has = true;
                    if (has || abil.arraySize == 0) { log.AppendLine($"= Fran mode {id.name}: {(has ? "has" : "no abilities to copy, skipped")} Ground Kill"); continue; }
                    abil.InsertArrayElementAtIndex(abil.arraySize - 1);
                    var na = abil.GetArrayElementAtIndex(abil.arraySize - 1);
                    na.FindPropertyRelative("Index.UseConstant").boolValue = true;
                    na.FindPropertyRelative("Index.ConstantValue").intValue = Ability;
                    var nm = na.FindPropertyRelative("Name"); if (nm != null) nm.stringValue = "Ground Kill";
                    log.AppendLine($"+ Fran mode {id.name} ({id.ID}): ability {Ability} Ground Kill");
                }
                so.ApplyModifiedPropertiesWithoutUndo();

                var fin = root.GetComponentInChildren<DownedFinisher>(true);
                if (fin == null) { fin = animal.gameObject.AddComponent<DownedFinisher>(); log.AppendLine("+ Fran: Downed Finisher"); }
                fin.useWeaponModes = true; fin.groundKillAbility = Ability; fin.killChance = 1f;
                PrefabUtility.SaveAsPrefabAsset(root, FranPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}

