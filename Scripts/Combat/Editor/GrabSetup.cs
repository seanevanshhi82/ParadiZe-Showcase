using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ParadiZe.Combat.EditorTools
{
    /// <summary> (Claude 2026-11-20) Paired infected grabs / bites. Idempotent, called by Character Setup (no menu item).
    /// Infected controller: bool "Grabbing" (was "Paired") + float "GrabSpeed" on every Paired-tagged state.
    /// Survivor controller: bool "Grabbed", float "GrabSpeed", top override layer "Grabbed" with one state per victim clip
    /// (names = InfectedBehavior.PairedVariant.VictimStates). Start clips run into their Loop, End / Kill / PushOff clips
    /// exit to Empty at their end, and every state leaves to Empty when Grabbed goes false. No Any State transitions. </summary>
    public static class GrabSetup
    {
        public const string InfectedControllerPath = "Assets/-Scripts/-Infected/InfectedController.controller";
        const string ClipFolder = "Assets/-Infected/Animation";

        public static void AddTo(GameObject go, StringBuilder log)
        {
            if (go.GetComponent<GrabStats>() == null) { go.AddComponent<GrabStats>(); log.AppendLine("+ Grab Stats (Break Away / Grab Strength)"); }
            else log.AppendLine("~ Grab Stats already there");
            var anim = go.GetComponentInChildren<Animator>();
            var ac = anim != null ? anim.runtimeAnimatorController as AnimatorController : null;
            if (go.GetComponent<InfectedBehavior>() != null)
            {
                if (ac != null) log.AppendLine("~ " + WireInfected(ac));
                return;
            }
            if (go.GetComponent<SurvivorGrabbed>() == null) { go.AddComponent<SurvivorGrabbed>(); log.AppendLine("+ Survivor Grabbed (victim side of infected grabs / bites)"); }
            else log.AppendLine("~ Survivor Grabbed already there");
            if (ac != null) log.AppendLine("~ " + WireVictim(ac));
            else log.AppendLine("! Grabs: no AnimatorController on the character");
        }

        public static string WireInfected(AnimatorController ac)
        {
            var sb = new StringBuilder();
            bool hasOld = ac.parameters.Any(p => p.name == "Paired");
            if (!ac.parameters.Any(p => p.name == "Grabbing")) ac.AddParameter("Grabbing", AnimatorControllerParameterType.Bool);
            int moved = 0;
            if (hasOld)
            {
                foreach (var t in AllTransitions(ac))
                {
                    var c = t.conditions; bool ch = false;
                    for (int i = 0; i < c.Length; i++) if (c[i].parameter == "Paired") { c[i].parameter = "Grabbing"; ch = true; moved++; }
                    if (ch) { t.conditions = c; EditorUtility.SetDirty(t); }
                }
                var ps = ac.parameters.ToList(); ps.RemoveAll(p => p.name == "Paired"); ac.parameters = ps.ToArray();
            }
            EnsureFloat(ac, "GrabSpeed", 1f);
            int sp = 0;
            foreach (var l in ac.layers) foreach (var s in AllStates(l.stateMachine))
                if (s.tag == "Paired" && (!s.speedParameterActive || s.speedParameter != "GrabSpeed")) { s.speedParameterActive = true; s.speedParameter = "GrabSpeed"; EditorUtility.SetDirty(s); sp++; }
            EditorUtility.SetDirty(ac); AssetDatabase.SaveAssets();
            sb.Append($"{ac.name}: Paired -> Grabbing ({moved} conditions), GrabSpeed on {sp} new states");
            return sb.ToString();
        }

        public static string WireVictim(AnimatorController ac)
        {
            if (!ac.parameters.Any(p => p.name == "Grabbed")) ac.AddParameter("Grabbed", AnimatorControllerParameterType.Bool);
            EnsureFloat(ac, "GrabSpeed", 1f);
            var layers = ac.layers;
            int li = System.Array.FindIndex(layers, l => l.name == "Grabbed");
            if (li < 0)
            {
                var sm = new AnimatorStateMachine { name = "Grabbed", hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(sm, ac);
                var empty = sm.AddState("Empty", new Vector3(300, 0));
                sm.defaultState = empty;
                ac.AddLayer(new AnimatorControllerLayer { name = "Grabbed", stateMachine = sm, defaultWeight = 0f, blendingMode = AnimatorLayerBlendingMode.Override, iKPass = true });
                layers = ac.layers; li = layers.Length - 1;
            }
            var root = layers[li].stateMachine;
            var emptyState = root.states.Select(s => s.state).FirstOrDefault(s => s.name == "Empty");
            var clips = FindClips();
            int added = 0, missing = 0; var miss = new List<string>();
            var variants = InfectedBehavior.DefaultPairedVariants();
            int row = 0;
            foreach (var v in variants)
            {
                if (v.VictimStates == null) continue;
                for (int i = 0; i < v.VictimStates.Length; i++)
                {
                    string n = v.VictimStates[i];
                    if (root.states.Any(s => s.state.name == n)) continue;
                    if (!clips.TryGetValue(n, out var clip)) { missing++; miss.Add(n); continue; }
                    var st = root.AddState(n, new Vector3(650 + 260 * i, 80 * row));
                    st.motion = clip; st.tag = "Grabbed"; st.speedParameterActive = true; st.speedParameter = "GrabSpeed";
                    added++;
                }
                row++;
            }
            // transitions (rebuilt for states that have none yet)
            foreach (var v in variants)
            {
                if (v.VictimStates == null) continue;
                for (int i = 0; i < v.VictimStates.Length; i++)
                {
                    var st = root.states.Select(s => s.state).FirstOrDefault(s => s.name == v.VictimStates[i]);
                    if (st == null || st.transitions.Length > 0) continue;
                    var off = st.AddTransition(emptyState);                       // let go -> back to normal
                    off.hasExitTime = false; off.duration = 0.25f; off.AddCondition(AnimatorConditionMode.IfNot, 0, "Grabbed");
                    var clip = st.motion as AnimationClip;
                    bool loops = clip != null && clip.isLooping;
                    if (i == 0 && v.VictimStates.Length > 1)
                    {
                        var loop = root.states.Select(s => s.state).FirstOrDefault(s => s.name == v.VictimStates[1]);
                        if (loop != null) { var t = st.AddTransition(loop); t.hasExitTime = true; t.exitTime = 0.95f; t.duration = 0.05f; }
                    }
                    else if (i >= 2 && !loops) { var t = st.AddTransition(emptyState); t.hasExitTime = true; t.exitTime = 0.95f; t.duration = 0.2f; }
                }
            }
            EditorUtility.SetDirty(ac); AssetDatabase.SaveAssets();
            return $"{ac.name}: Grabbed layer +{added} victim states" + (missing > 0 ? $", {missing} clips not found ({string.Join(", ", miss)})" : "");
        }

        static void EnsureFloat(AnimatorController ac, string n, float def)
        {
            if (ac.parameters.Any(p => p.name == n)) return;
            ac.AddParameter(new AnimatorControllerParameter { name = n, type = AnimatorControllerParameterType.Float, defaultFloat = def });
        }

        static Dictionary<string, AnimationClip> FindClips()
        {
            var d = new Dictionary<string, AnimationClip>();
            foreach (var g in AssetDatabase.FindAssets("t:AnimationClip", new[] { ClipFolder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (!p.ToLower().Contains("paired") && !p.Contains("ZombieFemale")) continue;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview") && !d.ContainsKey(c.name)) d[c.name] = c;
            }
            return d;
        }

        static IEnumerable<AnimatorState> AllStates(AnimatorStateMachine sm)
        {
            foreach (var s in sm.states) yield return s.state;
            foreach (var c in sm.stateMachines) foreach (var s in AllStates(c.stateMachine)) yield return s;
        }

        static IEnumerable<AnimatorTransitionBase> AllTransitions(AnimatorController ac)
        {
            foreach (var l in ac.layers) foreach (var t in Walk(l.stateMachine)) yield return t;
            static IEnumerable<AnimatorTransitionBase> Walk(AnimatorStateMachine sm)
            {
                foreach (var t in sm.anyStateTransitions) yield return t;
                foreach (var t in sm.entryTransitions) yield return t;
                foreach (var s in sm.states) foreach (var t in s.state.transitions) yield return t;
                foreach (var c in sm.stateMachines)
                {
                    foreach (var t in sm.GetStateMachineTransitions(c.stateMachine)) yield return t;
                    foreach (var t in Walk(c.stateMachine)) yield return t;
                }
            }
        }
    }
}
