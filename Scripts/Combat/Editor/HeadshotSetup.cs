using System.Linq;
using System.Text;
using MalbersAnimations;
using MalbersAnimations.Controller;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ParadiZe.Combat.EditorTools
{
    /// <summary>
    /// (Claude 2026-11-19, Sean) Survivor rifle headshot knockdowns. WireAnimator: "Headshot" sub-state machine in AC Human v6
    /// Modes (Full Body) with Headshot Front Rifle / Back Rifle / Crouch Front Rifle (Mode 121001-121003, Any State, no self
    /// transition, back to Empty at the end). AddTo: Headshot mode (ID 121, copied from Katana's mode with its input cleared)
    /// on the character's MAnimal + SurvivorHeadshot. Character Setup (Survivor) calls AddTo. Safe to run again.
    /// </summary>
    public static class HeadshotSetup
    {
        const string ModeIdPath = WeaponSubstateSetup.IdFolder + "/Headshot.asset";
        const string ModesLayer = "Modes (Full Body)";
        const string Folder = "Assets/-Animations/-Damage and Injuries/-Use/";

        public static readonly (int ability, string state, string fbx)[] States =
        {
            (SurvivorHeadshot.AbilityFront, "Headshot Front Rifle", Folder + "Headshot Front Rifle.fbx"),
            (SurvivorHeadshot.AbilityBack, "Headshot Back Rifle", Folder + "Headshot Back Rifle.fbx"),
            (SurvivorHeadshot.AbilityCrouchFront, "Headshot Crouch Front Rifle", Folder + "Headshot Crouch Front Rifle.fbx"),
        };

        public static ModeID GetOrCreateModeID(StringBuilder log)
        {
            var id = AssetDatabase.LoadAssetAtPath<ModeID>(ModeIdPath);
            if (id != null) return id;
            id = ScriptableObject.CreateInstance<ModeID>();
            id.name = "Headshot"; id.DisplayName = "Headshot"; id.ID = SurvivorHeadshot.ModeNumber;
            AssetDatabase.CreateAsset(id, ModeIdPath);
            log.AppendLine($"+ ModeID {ModeIdPath} = {SurvivorHeadshot.ModeNumber}");
            return id;
        }

        public static string WireAnimator()
        {
            var log = new StringBuilder("Headshot - Wire Animator\n");
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(WeaponSubstateSetup.ControllerPath);
            var layer = c != null ? c.layers.FirstOrDefault(l => l.name == ModesLayer) : null;
            if (layer == null) return log.Append("! controller / layer not found").ToString();
            var root = layer.stateMachine;
            var katana = root.stateMachines.Select(x => x.stateMachine).FirstOrDefault(x => x.name == "Katana");
            var tpl = katana?.states.Select(s => s.state).FirstOrDefault(s => s.name == "LightAttk1");
            var empty = root.states.Select(s => s.state).FirstOrDefault(s => s.name == "Empty");
            if (tpl == null || empty == null) return log.Append("! Katana/LightAttk1 or Empty not found").ToString();
            var id = GetOrCreateModeID(log);

            var sm = root.stateMachines.Select(x => x.stateMachine).FirstOrDefault(x => x.name == "Headshot");
            if (sm == null) { sm = root.AddStateMachine("Headshot", new Vector3(250, 680, 0)); log.AppendLine("+ sub-state machine Headshot"); }
            int row = 0;
            foreach (var h in States)
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath(h.fbx).OfType<AnimationClip>().FirstOrDefault(x => !x.name.StartsWith("__preview"));
                if (clip == null) { log.AppendLine("! no clip in " + h.fbx); continue; }
                var st = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == h.state);
                if (st == null)
                {
                    st = sm.AddState(h.state, new Vector3(300, 60 * row, 0));
                    var back = st.AddTransition(empty);
                    back.hasExitTime = true; back.exitTime = 0.92f; back.hasFixedDuration = true; back.duration = 0.3f;
                    var tb = tpl.behaviours.OfType<ModeBehaviour>().FirstOrDefault();
                    if (tb != null) { var nb = st.AddStateMachineBehaviour<ModeBehaviour>(); EditorUtility.CopySerialized(tb, nb); }
                    log.AppendLine($"+ state {h.state} ({clip.name})");
                }
                st.motion = clip; st.tag = tpl.tag;
                foreach (var b in st.behaviours.OfType<ModeBehaviour>()) { b.ModeID = id; b.ExitTime = 0.92f; EditorUtility.SetDirty(b); }
                int modeValue = SurvivorHeadshot.ModeNumber * 1000 + h.ability;
                if (!root.anyStateTransitions.Any(t => t.conditions.Any(x => x.parameter == "Mode" && x.mode == AnimatorConditionMode.Equals && Mathf.Approximately(x.threshold, modeValue))))
                {
                    var any = root.AddAnyStateTransition(st);
                    any.hasExitTime = false; any.duration = 0.1f; any.hasFixedDuration = true; any.canTransitionToSelf = false;
                    any.AddCondition(AnimatorConditionMode.If, 0, "ModeOn");
                    any.AddCondition(AnimatorConditionMode.Equals, modeValue, "Mode");
                    log.AppendLine($"+ Any State -> {h.state} (Mode {modeValue})");
                }
                row++;
            }
            EditorUtility.SetDirty(c); AssetDatabase.SaveAssets();
            return log.Append("Saved ").Append(WeaponSubstateSetup.ControllerPath).ToString();
        }

        /// <summary> Headshot mode on the MAnimal + SurvivorHeadshot on the root (works on prefab contents or scene objects). </summary>
        public static void AddTo(GameObject go, StringBuilder log)
        {
            var id = GetOrCreateModeID(log);
            var animal = go.GetComponentInChildren<MAnimal>(true);
            if (animal == null) { log.AppendLine("! Headshot: no MAnimal"); return; }
            var katanaID = AssetDatabase.LoadAssetAtPath<ModeID>(WeaponSubstateSetup.IdFolder + "/Katana.asset");
            var so = new SerializedObject(animal);
            var modes = so.FindProperty("modes");
            int tplIdx = -1; bool has = false;
            for (int i = 0; i < modes.arraySize; i++)
            {
                var mid = modes.GetArrayElementAtIndex(i).FindPropertyRelative("ID").objectReferenceValue;
                if (mid == katanaID) tplIdx = i;
                if (mid == id) has = true;
            }
            if (has) log.AppendLine("~ Headshot mode already there");
            else if (tplIdx < 0) log.AppendLine("! Headshot: no Katana mode to copy");
            else
            {
                modes.InsertArrayElementAtIndex(tplIdx);
                modes.MoveArrayElement(tplIdx + 1, modes.arraySize - 1);
                var m = modes.GetArrayElementAtIndex(modes.arraySize - 1);
                m.FindPropertyRelative("ID").objectReferenceValue = id;
                var act = m.FindPropertyRelative("active"); if (act != null) act.boolValue = true;
                ClearInput(m.FindPropertyRelative("Input"));
                var abil = m.FindPropertyRelative("Abilities");
                while (abil.arraySize > States.Length) abil.DeleteArrayElementAtIndex(abil.arraySize - 1);
                for (int a = 0; a < States.Length; a++)
                {
                    if (a >= abil.arraySize) abil.InsertArrayElementAtIndex(abil.arraySize - 1);
                    var ab = abil.GetArrayElementAtIndex(a);
                    ab.FindPropertyRelative("Name").stringValue = States[a].state;
                    var idx = ab.FindPropertyRelative("Index");
                    idx.FindPropertyRelative("UseConstant").boolValue = true;
                    idx.FindPropertyRelative("ConstantValue").intValue = States[a].ability;
                    ClearInput(ab.FindPropertyRelative("Input"));
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                log.AppendLine("+ Headshot mode (121: Front / Back / Crouch Front Rifle)");
            }
            if (go.GetComponent<SurvivorHeadshot>() == null) { go.AddComponent<SurvivorHeadshot>(); log.AppendLine("+ SurvivorHeadshot (rifle headshot knockdown)"); }
            else log.AppendLine("~ SurvivorHeadshot already there");
        }

        static void ClearInput(SerializedProperty input)
        {
            if (input == null) return;
            var uc = input.FindPropertyRelative("UseConstant"); var cv = input.FindPropertyRelative("ConstantValue");
            if (uc != null) uc.boolValue = true;
            if (cv != null) cv.stringValue = string.Empty;
        }
    }
}
