using System.Collections.Generic;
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
    /// Sets up the melee weapon sub-state machines of AC Human v6 (Modes (Full Body) layer) the same way Katana is set up,
    /// and adds the matching Malbers modes + combos to a character.
    ///
    /// Katana (the template):
    ///  - Weapon ID "Katana" = 110. Animator int WeaponType = 110 while it is drawn.
    ///  - Empty -> Katana sub-state when WeaponType == 110. Idle / Guard states exit when WeaponType != 110.
    ///  - Any State -> attack state when ModeOn and Mode == 110000 + ability (1..12, list below).
    ///  - Each attack state has a ModeBehaviour (ModeID = Katana) + AttackTriggerBehaviour.
    ///  - MAnimal has a "Katana" mode (abilities 1..12), ComboManager has a "Katana" combo
    ///    (RT branch 0 = Strong 4-5-6, RB branch 1 = Light 1-2-3), the weapon's MMelee uses Weapon Type + Ground Combo = Katana.
    ///  - MeleeSpecialAttacks on the weapon picks Jump 7/8, Run 9/10, Roll 11/12.
    ///
    /// Both menus only add things and are safe to run again.
    /// </summary>
    public static class WeaponSubstateSetup
    {
        public const string ControllerPath = "Assets/Malbers Animations/Common/Human Anims/AC Human v6.controller";
        public const string IdFolder = "Assets/-Scripts/-Combat/IDs";
        const string TemplateSM = "Katana";
        const int TemplateID = 110;
        const string ModesLayer = "Modes (Full Body)";

        /// <summary>Sub-state machine name, Weapon ID asset name, Weapon ID number.</summary>
        public static readonly (string sm, string id, int num)[] Weapons =
        {
            ("Twin Daggers", "Twin Daggers", 111),
            ("Duel Swords", "Duel Swords", 112),
            ("Two Handed Weapons", "Two Handed Weapons", 113),
            ("Two Axes", "Two Axes", 114),
            ("Greatsword", "Greatsword", 115),
            ("Reverse Duel Blades", "Reverse Duel Blades", 116),
        };

        /// <summary>Attack state names, in ability order (index 0 = ability 1).</summary>
        public static readonly string[] AttackStates =
        {
            "LightAttk1", "LightAttk2", "LightAttk3",
            "StrongAttk1", "StrongAttk2", "StrongAttk3",
            "Light Jump Attack", "Strong Jump Attack",
            "Light Run Attack", "Strong Run Attack",
            "Light Roll attack", "Strong Roll Attack",
        };

        const string IdleState = "No Guard Idle Walk Run";

        // ------------------------------------------------------------------ Weapon IDs

        public static WeaponID GetOrCreateID(string name, int num, StringBuilder log)
        {
            string path = IdFolder + "/" + name + ".asset";
            var id = AssetDatabase.LoadAssetAtPath<WeaponID>(path);
            if (id != null)
            {
                if (id.ID != num) log.AppendLine($"  ! {path} has ID {id.ID}, expected {num} - left as is, using {id.ID}");
                return id;
            }
            id = ScriptableObject.CreateInstance<WeaponID>();
            id.name = name;
            id.DisplayName = name;
            id.ID = num;
            AssetDatabase.CreateAsset(id, path);
            log.AppendLine($"  + Weapon ID {path} = {num}");
            return id;
        }

        // ------------------------------------------------------------------ Animator

        // Menu "ParadiZe/Combat/Weapon Substates/Wire Animator (AC Human v6)" removed 2026-11-19 (already run); method kept.
        public static void WireAnimatorMenu()
        {
            string r = WireAnimator();
            Debug.Log(r);
            EditorUtility.DisplayDialog("Weapon Substates", r.Length > 1500 ? r.Substring(0, 1500) + "\n... (full log in Console)" : r, "OK");
        }

        public static string WireAnimator()
        {
            var log = new StringBuilder("Weapon Substates - Wire Animator\n");
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (c == null) return log.Append("! Controller not found: " + ControllerPath).ToString();
            var layer = c.layers.FirstOrDefault(l => l.name == ModesLayer);
            if (layer == null) return log.Append("! Layer not found: " + ModesLayer).ToString();
            var root = layer.stateMachine;

            var katana = Child(root, TemplateSM);
            if (katana == null) return log.Append("! Template sub-state Katana not found").ToString();
            var empty = root.states.Select(s => s.state).FirstOrDefault(s => s.name == "Empty");
            if (empty == null) return log.Append("! Root state Empty not found").ToString();
            var katanaEntry = empty.transitions.FirstOrDefault(t => t.destinationStateMachine == katana);
            var katanaBehaviours = new HashSet<StateMachineBehaviour>(AllStates(katana).SelectMany(s => s.behaviours));

            Undo.RegisterCompleteObjectUndo(c, "Wire weapon substates");

            foreach (var w in Weapons)
            {
                log.AppendLine($"[{w.sm}] = {w.num}");
                var sm = Child(root, w.sm);
                if (sm == null) { log.AppendLine("  ! sub-state machine not found, skipped"); continue; }
                var id = GetOrCreateID(w.id, w.num, log);
                int num = id.ID;

                // 1. Idle / Guard exits: WeaponType NotEqual 110 -> num
                foreach (var cs in sm.states)
                    foreach (var t in cs.state.transitions)
                    {
                        var conds = t.conditions;
                        bool changed = false;
                        for (int i = 0; i < conds.Length; i++)
                            if (conds[i].parameter == "WeaponType" && conds[i].mode == AnimatorConditionMode.NotEqual && Mathf.Approximately(conds[i].threshold, TemplateID))
                            { conds[i].threshold = num; changed = true; }
                        if (changed) { t.conditions = conds; log.AppendLine($"  ~ {cs.state.name} exit: WeaponType != {num}"); }
                    }

                var idle = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == IdleState) ?? sm.defaultState;

                // 2. Attack states
                for (int a = 0; a < AttackStates.Length; a++)
                {
                    int ability = a + 1;
                    var tplState = FindState(katana, AttackStates[a]);
                    var st = FindState(sm, AttackStates[a]);
                    if (st == null)
                    {
                        st = sm.AddState(AttackStates[a], new Vector3(900, 40 * a, 0));
                        log.AppendLine($"  + state {st.name} (empty slot, no clip)");
                        if (idle != null)
                        {
                            var back = st.AddTransition(idle);
                            CopyTransition(tplState?.transitions.FirstOrDefault(), back);
                        }
                    }

                    // behaviours: copy from Katana if the state has no ModeBehaviour
                    if (!st.behaviours.Any(b => b is ModeBehaviour) && tplState != null)
                    {
                        foreach (var tb in tplState.behaviours)
                        {
                            var nb = st.AddStateMachineBehaviour(tb.GetType());
                            EditorUtility.CopySerialized(tb, nb);
                        }
                        log.AppendLine($"  + {st.name}: behaviours copied from Katana");
                    }

                    foreach (var b in st.behaviours.OfType<ModeBehaviour>())
                    {
                        if (katanaBehaviours.Contains(b)) { log.AppendLine($"  ! {st.name}: ModeBehaviour is shared with Katana, skipped"); continue; }
                        if (b.ModeID != id) { b.ModeID = id; EditorUtility.SetDirty(b); log.AppendLine($"  ~ {st.name}: ModeID -> {id.name}"); }
                    }

                    // Any State -> attack
                    int modeValue = num * 1000 + ability;
                    var any = root.anyStateTransitions.FirstOrDefault(t => t.conditions.Any(x => x.parameter == "Mode" && x.mode == AnimatorConditionMode.Equals && Mathf.Approximately(x.threshold, modeValue)));
                    if (any == null)
                    {
                        var tplAny = tplState == null ? null : root.anyStateTransitions.FirstOrDefault(t => t.destinationState == tplState);
                        any = root.AddAnyStateTransition(st);
                        CopyTransition(tplAny, any);
                        any.conditions = new AnimatorCondition[0];
                        any.AddCondition(AnimatorConditionMode.If, 0, "ModeOn");
                        any.AddCondition(AnimatorConditionMode.Equals, modeValue, "Mode");
                        log.AppendLine($"  + Any State -> {st.name} (Mode {modeValue})");
                    }
                    else if (any.destinationState != st)
                        log.AppendLine($"  ! Mode {modeValue} already goes to {any.destinationState?.name}, left as is");
                }

                // 3. Empty -> sub-state when WeaponType == num
                if (!empty.transitions.Any(t => t.destinationStateMachine == sm))
                {
                    var t = empty.AddTransition(sm);
                    CopyTransition(katanaEntry, t);
                    t.conditions = new AnimatorCondition[0];
                    t.AddCondition(AnimatorConditionMode.Equals, num, "WeaponType");
                    log.AppendLine($"  + Empty -> {w.sm} (WeaponType == {num})");
                }

                // 4. Any State -> Empty must not fire while this weapon is out
                foreach (var t in root.anyStateTransitions.Where(t => t.destinationState == empty))
                {
                    if (!t.conditions.Any(x => x.parameter == "WeaponType" && x.mode == AnimatorConditionMode.NotEqual && Mathf.Approximately(x.threshold, TemplateID))) continue;
                    if (t.conditions.Any(x => x.parameter == "WeaponType" && x.mode == AnimatorConditionMode.NotEqual && Mathf.Approximately(x.threshold, num))) continue;
                    t.AddCondition(AnimatorConditionMode.NotEqual, num, "WeaponType");
                    log.AppendLine($"  + Any State -> Empty: WeaponType != {num}");
                }

                // 5. Multi-part Strong Jump Attack (Start -> Loop -> End) = ONE attack (Sean 2026-11-18):
                //    mode enters on Start, stays on through Loop, exits on End; the hit happens on End (way down).
                var end = FindState(sm, "Strong Jump Attack End");
                if (end != null && idle != null && end.transitions.Length == 0)
                {
                    var t = end.AddTransition(idle);
                    t.hasExitTime = true; t.exitTime = 0.8f; t.hasFixedDuration = true; t.duration = 0.2f;
                    log.AppendLine("  + Strong Jump Attack End -> " + idle.name + " (exit time 0.8)");
                }
                var start = FindState(sm, "Strong Jump Attack");
                var loop = FindState(sm, "Strong Jump Attack Loop");
                if (end != null && start != null) WireJumpChain(start, loop, end, id, log);
            }

            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssetIfDirty(c);
            AssetDatabase.SaveAssets();
            log.AppendLine("Saved " + ControllerPath);
            return log.ToString();
        }

        static void WireJumpChain(AnimatorState start, AnimatorState loop, AnimatorState end, WeaponID id, StringBuilder log)
        {
            ModeBehaviour Mode(AnimatorState s)
            {
                var m = s.behaviours.OfType<ModeBehaviour>().FirstOrDefault();
                if (m == null) { m = s.AddStateMachineBehaviour<ModeBehaviour>(); m.ExitTime = 0.8f; log.AppendLine($"  + {s.name}: ModeBehaviour"); }
                m.ModeID = id;
                return m;
            }

            var ms = Mode(start);
            if (ms.ExitMode) { ms.ExitMode = false; log.AppendLine($"  ~ {start.name}: ModeBehaviour Exit off (mode stays on into Loop)"); }
            ms.EnterMode = true;
            EditorUtility.SetDirty(ms);

            if (loop != null)
            {
                var ml = Mode(loop);
                ml.EnterMode = false; ml.ExitMode = false;
                EditorUtility.SetDirty(ml);
            }

            var me = Mode(end);
            if (me.EnterMode || !me.ExitMode) log.AppendLine($"  ~ {end.name}: ModeBehaviour Enter off, Exit on (mode ends here)");
            me.EnterMode = false; me.ExitMode = true;
            EditorUtility.SetDirty(me);

            // hit window moves from Start to End
            var atStart = start.behaviours.FirstOrDefault(b => b.GetType().Name == "AttackTriggerBehaviour");
            bool endHas = end.behaviours.Any(b => b.GetType().Name == "AttackTriggerBehaviour");
            if (atStart != null && !endHas)
            {
                var nb = end.AddStateMachineBehaviour(atStart.GetType());
                EditorUtility.CopySerialized(atStart, nb);
                var so = new SerializedObject(nb);
                var min = so.FindProperty("AttackActivation.minValue"); var max = so.FindProperty("AttackActivation.maxValue");
                if (min != null) min.floatValue = 0.1f;
                if (max != null) max.floatValue = 0.35f;
                so.ApplyModifiedPropertiesWithoutUndo();
                var list = start.behaviours.ToList(); list.Remove(atStart); start.behaviours = list.ToArray();
                Object.DestroyImmediate(atStart, true);
                log.AppendLine($"  ~ hit moved from {start.name} to {end.name} (window 0.1-0.35)");
            }
        }

        static AnimatorStateMachine Child(AnimatorStateMachine parent, string name) =>
            parent.stateMachines.Select(x => x.stateMachine).FirstOrDefault(x => x.name == name);

        static IEnumerable<AnimatorState> AllStates(AnimatorStateMachine sm) =>
            sm.states.Select(s => s.state).Concat(sm.stateMachines.SelectMany(x => AllStates(x.stateMachine)));

        /// <summary>Top-level state of the sub-state machine (not inside Crouching).</summary>
        static AnimatorState FindState(AnimatorStateMachine sm, string name) =>
            sm.states.Select(s => s.state).FirstOrDefault(s => s.name == name);

        static void CopyTransition(AnimatorStateTransition from, AnimatorStateTransition to)
        {
            if (from == null) { to.hasExitTime = false; to.duration = 0.1f; to.hasFixedDuration = true; to.canTransitionToSelf = true; return; }
            to.hasExitTime = from.hasExitTime;
            to.exitTime = from.exitTime;
            to.duration = from.duration;
            to.hasFixedDuration = from.hasFixedDuration;
            to.offset = from.offset;
            to.interruptionSource = from.interruptionSource;
            to.orderedInterruption = from.orderedInterruption;
            to.canTransitionToSelf = from.canTransitionToSelf;
            to.conditions = from.conditions;
        }

        // ------------------------------------------------------------------ Character (MAnimal modes + ComboManager combos)

        [MenuItem("ParadiZe/Combat/Weapon Substates/Add Modes + Combos To Selected Character")]
        public static void AddModesMenu()
        {
            var go = Selection.activeGameObject;
            if (go == null) { EditorUtility.DisplayDialog("Weapon Substates", "Select a character (scene object, open prefab or prefab asset) that has the Katana mode.", "OK"); return; }
            string r;
            string assetPath = AssetDatabase.GetAssetPath(go);
            if (!string.IsNullOrEmpty(assetPath) && assetPath.EndsWith(".prefab"))
            {
                var contents = PrefabUtility.LoadPrefabContents(assetPath);
                try { r = AddModes(contents); PrefabUtility.SaveAsPrefabAsset(contents, assetPath); r += "Saved " + assetPath + "\n"; }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            else r = AddModes(go);
            Debug.Log(r);
            EditorUtility.DisplayDialog("Weapon Substates", r.Length > 1500 ? r.Substring(0, 1500) + "\n... (full log in Console)" : r, "OK");
        }

        public static string AddModes(GameObject character)
        {
            var log = new StringBuilder($"Weapon Substates - modes + combos on {character.name}\n");
            var animal = character.GetComponentInChildren<MAnimal>(true);
            if (animal == null) return log.Append("! No MAnimal found").ToString();
            var katanaID = AssetDatabase.LoadAssetAtPath<WeaponID>(IdFolder + "/Katana.asset");

            // MAnimal modes
            var so = new SerializedObject(animal);
            var modes = so.FindProperty("modes");
            int tpl = -1;
            for (int i = 0; i < modes.arraySize; i++)
                if (modes.GetArrayElementAtIndex(i).FindPropertyRelative("ID").objectReferenceValue == katanaID) tpl = i;
            if (tpl < 0) return log.Append("! MAnimal has no Katana mode to copy").ToString();

            foreach (var w in Weapons)
            {
                var id = GetOrCreateID(w.id, w.num, log);
                bool has = false;
                for (int i = 0; i < modes.arraySize; i++)
                    if (modes.GetArrayElementAtIndex(i).FindPropertyRelative("ID").objectReferenceValue == id) has = true;
                if (has) { log.AppendLine($"  = mode {id.name} already there"); continue; }

                modes.InsertArrayElementAtIndex(tpl); // duplicates the Katana mode at tpl+1
                // move the copy to the end so existing mode indices don't shift
                modes.MoveArrayElement(tpl + 1, modes.arraySize - 1);
                var m = modes.GetArrayElementAtIndex(modes.arraySize - 1);
                m.FindPropertyRelative("ID").objectReferenceValue = id;
                var abil = m.FindPropertyRelative("Abilities");
                for (int a = 0; a < abil.arraySize; a++)
                {
                    var n = abil.GetArrayElementAtIndex(a).FindPropertyRelative("Name");
                    if (n.stringValue.StartsWith("Katana")) n.stringValue = w.id + n.stringValue.Substring("Katana".Length);
                }
                log.AppendLine($"  + mode {id.name} ({abil.arraySize} abilities, copy of Katana)");
            }
            so.ApplyModifiedProperties();

            // ComboManager combos
            var cm = character.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(x => x != null && x.GetType().Name == "ComboManager");
            if (cm == null) { log.AppendLine("  ! No ComboManager, combos skipped"); return log.ToString(); }
            var cso = new SerializedObject(cm);
            var combos = cso.FindProperty("combos");
            int ctpl = -1;
            for (int i = 0; i < combos.arraySize; i++)
                if (combos.GetArrayElementAtIndex(i).FindPropertyRelative("Mode").objectReferenceValue == katanaID) ctpl = i;
            if (ctpl < 0) { log.AppendLine("  ! ComboManager has no Katana combo to copy"); return log.ToString(); }

            foreach (var w in Weapons)
            {
                var id = AssetDatabase.LoadAssetAtPath<WeaponID>(IdFolder + "/" + w.id + ".asset");
                bool has = false;
                for (int i = 0; i < combos.arraySize; i++)
                    if (combos.GetArrayElementAtIndex(i).FindPropertyRelative("Mode").objectReferenceValue == id) has = true;
                if (has) { log.AppendLine($"  = combo {w.id} already there"); continue; }
                combos.InsertArrayElementAtIndex(ctpl);
                combos.MoveArrayElement(ctpl + 1, combos.arraySize - 1);
                var cmb = combos.GetArrayElementAtIndex(combos.arraySize - 1);
                cmb.FindPropertyRelative("Mode").objectReferenceValue = id;
                cmb.FindPropertyRelative("Name").stringValue = w.id;
                log.AppendLine($"  + combo {w.id} (copy of Katana: RT Strong 4-5-6, RB Light 1-2-3)");
            }
            cso.ApplyModifiedProperties();
            EditorUtility.SetDirty(animal);
            EditorUtility.SetDirty(cm);
            return log.ToString();
        }
    }
}
