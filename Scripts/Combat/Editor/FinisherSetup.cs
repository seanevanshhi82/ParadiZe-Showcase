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
    /// (Claude 2026-11-19) Downed-enemy finishers. Menu ParadiZe > Combat > Finisher:
    ///  - Wire Animator: Modes (Full Body) layer of AC Human v6 gets a "Finisher" sub-state machine, one state per ability,
    ///    Any State -> state on ModeOn + Mode == 120000 + ability (like Katana), ModeBehaviour (Finisher) copied from Katana
    ///    LightAttk1 (no attack trigger: DownedFinisher deals the damage), back to Empty at exit time 0.85.
    ///  - Add To Fran: MAnimal mode "Finisher" (copy of the Katana mode, inputs cleared, abilities 1..4 kept only where a clip
    ///    exists) + DownedFinisher component (RT / RB).
    /// Only adds things; safe to run again. Ability 1 (unarmed) stays empty until a clip is chosen.
    /// </summary>
    public static class FinisherSetup
    {
        public const int ModeNumber = 120;
        const string ModeIdPath = WeaponSubstateSetup.IdFolder + "/Finisher.asset";
        const string ModesLayer = "Modes (Full Body)";
        const string FranPath = "Assets/-   Hilton Head Island/-   Main/Fran.prefab";
        const string InputsPath = "Assets/Malbers Animations/Common/Scripts/Input System/Malbers Inputs.inputactions";

        /// <summary>ability, state name, clip FBX (null = no clip yet)</summary>
        public static readonly (int ability, string state, string fbx)[] Finishers =
        {
            (1, "Finisher Unarmed", null),
            (2, "Finisher Blade", "Assets/-Animations/-Combat/-Katana/Samurai_Katana/Animations/Action/StabOnFloor.FBX"),
            (3, "Finisher Heavy", "Assets/-Animations/-Combat/-Axe/Mixamo Axes/Standing Melee Attack Downward.fbx"),
            (4, "Finisher Sword", "Assets/-Animations/-Combat/-One Handed/Mixamo Sword & Shield/Sword And Shield Slash - Sword And Shield Downward Slash.fbx"),
        };

        public static ModeID GetOrCreateModeID(StringBuilder log)
        {
            var id = AssetDatabase.LoadAssetAtPath<ModeID>(ModeIdPath);
            if (id != null) return id;
            id = ScriptableObject.CreateInstance<ModeID>();
            id.name = "Finisher"; id.DisplayName = "Finisher"; id.ID = ModeNumber;
            AssetDatabase.CreateAsset(id, ModeIdPath);
            log.AppendLine($"+ ModeID {ModeIdPath} = {ModeNumber}");
            return id;
        }

        static AnimationClip ClipOf(string fbx, StringBuilder log)
        {
            if (string.IsNullOrEmpty(fbx)) return null;
            var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (imp == null) { log.AppendLine($"  ! missing {fbx}"); return null; }
            if (imp.animationType != ModelImporterAnimationType.Human) log.AppendLine($"  ! {System.IO.Path.GetFileName(fbx)} is imported as {imp.animationType}, not Humanoid - it won't play on Fran until it is");
            var clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null) log.AppendLine($"  ! no clip in {fbx}");
            return clip;
        }

        // Menu "Finisher/Wire Animator" removed 2026-11-19 (already run); method kept.
        public static void WireAnimatorMenu() { var r = WireAnimator(); Debug.Log(r); }

        public static string WireAnimator()
        {
            var log = new StringBuilder("Finisher - Wire Animator\n");
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(WeaponSubstateSetup.ControllerPath);
            if (c == null) return log.Append("! controller not found").ToString();
            var layer = c.layers.FirstOrDefault(l => l.name == ModesLayer);
            if (layer == null) return log.Append("! layer not found").ToString();
            var root = layer.stateMachine;
            var katana = root.stateMachines.Select(x => x.stateMachine).FirstOrDefault(x => x.name == "Katana");
            var tpl = katana?.states.Select(s => s.state).FirstOrDefault(s => s.name == "LightAttk1");
            var empty = root.states.Select(s => s.state).FirstOrDefault(s => s.name == "Empty");
            if (tpl == null || empty == null) return log.Append("! Katana/LightAttk1 or Empty not found").ToString();
            var tplAny = root.anyStateTransitions.FirstOrDefault(t => t.destinationState == tpl);
            var id = GetOrCreateModeID(log);

            Undo.RegisterCompleteObjectUndo(c, "Wire finishers");
            var sm = root.stateMachines.Select(x => x.stateMachine).FirstOrDefault(x => x.name == "Finisher");
            if (sm == null) { sm = root.AddStateMachine("Finisher", new Vector3(250, 600, 0)); log.AppendLine("+ sub-state machine Finisher"); }

            int row = 0;
            foreach (var f in Finishers)
            {
                var clip = ClipOf(f.fbx, log);
                if (clip == null) { log.AppendLine($"  - {f.state}: no clip yet, skipped"); continue; }
                var st = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == f.state);
                if (st == null)
                {
                    st = sm.AddState(f.state, new Vector3(300, 60 * row, 0));
                    log.AppendLine($"+ state {f.state} ({clip.name})");
                    var back = st.AddTransition(empty);
                    back.hasExitTime = true; back.exitTime = 0.85f; back.hasFixedDuration = true; back.duration = 0.2f;
                    foreach (var tb in tpl.behaviours)
                    {
                        if (tb.GetType().Name == "AttackTriggerBehaviour") continue;      // DownedFinisher deals the damage
                        var nb = st.AddStateMachineBehaviour(tb.GetType());
                        EditorUtility.CopySerialized(tb, nb);
                    }
                }
                st.motion = clip;
                st.tag = tpl.tag;
                foreach (var b in st.behaviours.OfType<ModeBehaviour>()) { b.ModeID = id; EditorUtility.SetDirty(b); }

                int modeValue = ModeNumber * 1000 + f.ability;
                if (!root.anyStateTransitions.Any(t => t.conditions.Any(x => x.parameter == "Mode" && x.mode == AnimatorConditionMode.Equals && Mathf.Approximately(x.threshold, modeValue))))
                {
                    var any = root.AddAnyStateTransition(st);
                    if (tplAny != null)
                    {
                        any.hasExitTime = tplAny.hasExitTime; any.duration = tplAny.duration; any.hasFixedDuration = tplAny.hasFixedDuration;
                        any.interruptionSource = tplAny.interruptionSource; any.canTransitionToSelf = false;
                    }
                    else { any.hasExitTime = false; any.duration = 0.15f; any.hasFixedDuration = true; any.canTransitionToSelf = false; }
                    any.conditions = new AnimatorCondition[0];
                    any.AddCondition(AnimatorConditionMode.If, 0, "ModeOn");
                    any.AddCondition(AnimatorConditionMode.Equals, modeValue, "Mode");
                    log.AppendLine($"+ Any State -> {f.state} (Mode {modeValue})");
                }
                row++;
            }
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssetIfDirty(c);
            AssetDatabase.SaveAssets();
            return log.Append("Saved ").Append(WeaponSubstateSetup.ControllerPath).ToString();
        }

        // Menu "Finisher/Add To Fran" removed 2026-11-19 (already run); method kept.
        public static void AddToFranMenu() { var r = AddToFran(); Debug.Log(r); }

        public static string AddToFran()
        {
            var log = new StringBuilder("Finisher - Fran\n");
            var id = GetOrCreateModeID(log);
            var contents = PrefabUtility.LoadPrefabContents(FranPath);
            try
            {
                var animal = contents.GetComponentInChildren<MAnimal>(true);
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
                if (!has)
                {
                    if (tplIdx < 0) return log.Append("! no Katana mode to copy").ToString();
                    modes.InsertArrayElementAtIndex(tplIdx);
                    modes.MoveArrayElement(tplIdx + 1, modes.arraySize - 1);
                    var m = modes.GetArrayElementAtIndex(modes.arraySize - 1);
                    m.FindPropertyRelative("ID").objectReferenceValue = id;
                    var act = m.FindPropertyRelative("active"); if (act != null) act.boolValue = true;
                    ClearInput(m.FindPropertyRelative("Input"));
                    var abil = m.FindPropertyRelative("Abilities");
                    var wanted = Finishers.Where(f => f.fbx != null).ToArray();
                    while (abil.arraySize > wanted.Length) abil.DeleteArrayElementAtIndex(abil.arraySize - 1);
                    for (int a = 0; a < wanted.Length; a++)
                    {
                        if (a >= abil.arraySize) abil.InsertArrayElementAtIndex(abil.arraySize - 1);
                        var ab = abil.GetArrayElementAtIndex(a);
                        ab.FindPropertyRelative("Name").stringValue = wanted[a].state;
                        var idx = ab.FindPropertyRelative("Index");
                        idx.FindPropertyRelative("UseConstant").boolValue = true;
                        idx.FindPropertyRelative("ConstantValue").intValue = wanted[a].ability;
                        ClearInput(ab.FindPropertyRelative("Input"));
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    log.AppendLine($"+ MAnimal mode Finisher ({wanted.Length} abilities: {string.Join(", ", wanted.Select(w => w.ability + " " + w.state))})");
                }
                else log.AppendLine("= Finisher mode already there");

                var df = contents.GetComponent<DownedFinisher>();
                if (df == null)
                {
                    df = contents.AddComponent<DownedFinisher>();
                    var refs = AssetDatabase.LoadAllAssetsAtPath(InputsPath).OfType<UnityEngine.InputSystem.InputActionReference>().ToArray();
                    var rt = refs.FirstOrDefault(r => r.action != null && r.action.name == "Action1" && r.action.actionMap.name == "Gameplay");
                    var rb = refs.FirstOrDefault(r => r.action != null && r.action.name == "Action4" && r.action.actionMap.name == "Gameplay");
                    df.attackActions = new[] { rt, rb }.Where(r => r != null).ToArray();
                    log.AppendLine($"+ DownedFinisher (inputs: {string.Join(", ", df.attackActions.Select(r => r.name))})");
                }
                else log.AppendLine("= DownedFinisher already there");
                PrefabUtility.SaveAsPrefabAsset(contents, FranPath);
                log.AppendLine("Saved " + FranPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            return log.ToString();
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
