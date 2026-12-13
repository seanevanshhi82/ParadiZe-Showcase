using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ParadiZe.Combat.EditorTools
{
    /// <summary>
    /// (Claude 2026-11-30, Sean) AC Human v6, Modes (Full Body):
    ///  - Wire Special Attacks: every "Special Attack..." state / sub-state machine directly under a weapon sub-state machine
    ///    gets an Any State transition: Bow = ArrowRain trigger (Arrow Rain Skill), others = SpecialAttack trigger
    ///    (Weapon Special Attack Input, RB + LB), plus that weapon's own RangedWeaponType / WeaponType condition.
    ///  - Wire Crossbow + Cover: Crossbow = RangedWeaponType 8 (equip, aim / no aim, quick / aimed / charged shots, crouch,
    ///    Reload1, unequip) and the cover states (copied from Crossbow) in Shotgun and Rifle.
    ///    Parameters: Cover (bool), CoverSide (int, 0 right / 1 left), RangedCharged (bool), SpecialAttack (trigger).
    ///  - Cover shot clips get ReleaseProjectileFromAnimation at frame 18, the crouch shot at frame 1.
    /// All menus only add or complete transitions and are safe to run again.
    /// </summary>
    public static class RangedCoverCrossbowSetup
    {
        const string AC = "Assets/Malbers Animations/Common/Human Anims/AC Human v6.controller";
        const string Layer = "Modes (Full Body)";
        const int CrossbowType = 8;
        static StringBuilder log;

        static readonly string[] CoverStates =
        {
            "Crouch Enter Cover Idle", "Crouch Cover Idle", "Crouch Cover to Idle Stand No cover",
            "Crouch Cover Shoot Left", "Crouch Cover Shoot Right", "Crouch Shoot Left Return to Cover", "Crouch Shoot Right Return to Cover",
            "Stand Enter Cover Idle", "Stand Cover Idle",
            "Stand Cover Shoot Left", "Stand Cover Shoot Right", "Stand Shoot Left Return to Cover", "Stand Shoot Right Return to Cover",
        };

        // ------------------------------------------------------------------ menus

        [MenuItem("ParadiZe/Combat/Wire Special Attacks (RB + LB)")]
        public static void WireSpecialAttacksMenu() => Debug.Log(WireSpecialAttacks());

        [MenuItem("ParadiZe/Combat/Wire Crossbow + Cover States")]
        public static void WireCrossbowCoverMenu() => Debug.Log(WireCrossbowAndCover());

        public static string WireSpecialAttacks()
        {
            log = new StringBuilder("Special Attacks\n");
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(AC);
            Param(ac, "SpecialAttack", AnimatorControllerParameterType.Trigger);
            var root = ac.layers.First(l => l.name == Layer).stateMachine;
            var empty = root.states.First(s => s.state.name == "Empty").state;
            foreach (var child in root.stateMachines)
            {
                var sm = child.stateMachine;
                var targets = new List<AnimatorState>();
                foreach (var s in sm.states) if (s.state.name.Trim().StartsWith("Special Attack")) targets.Add(s.state);
                foreach (var c in sm.stateMachines)
                    if (c.stateMachine.name.Trim().StartsWith("Special Attack"))
                    {
                        var d = c.stateMachine.defaultState ?? c.stateMachine.states.Select(x => x.state).FirstOrDefault(x => x.name.Contains("Start")) ?? c.stateMachine.states.Select(x => x.state).FirstOrDefault();
                        if (d != null) targets.Add(d);
                    }
                if (targets.Count == 0) continue;
                // the weapon's own condition(s): from Empty -> this sub-state machine
                var weaponConds = empty.transitions.Where(t => t.destinationStateMachine == sm)
                    .Select(t => t.conditions.Where(c => c.parameter == "RangedWeaponType" || c.parameter == "WeaponType").ToArray())
                    .Where(c => c.Length > 0).ToList();
                if (weaponConds.Count == 0) { log.AppendLine($"  ! {sm.name}: no Empty -> {sm.name} weapon condition, skipped"); continue; }
                bool bow = sm.name == "Bow";
                foreach (var target in targets)
                    foreach (var wc in weaponConds)
                    {
                        var conds = new List<AnimatorCondition> { new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = bow ? "ArrowRain" : "SpecialAttack" } };
                        conds.AddRange(wc);
                        if (root.anyStateTransitions.Any(t => t.destinationState == target && Same(t.conditions, conds.ToArray()))) { log.AppendLine($"  = {sm.name}/{target.name} already wired"); continue; }
                        var a = root.AddAnyStateTransition(target);
                        a.hasExitTime = false; a.duration = 0.1f; a.hasFixedDuration = true; a.canTransitionToSelf = false;
                        a.conditions = conds.ToArray();
                        log.AppendLine($"  + Any State -> {sm.name}/{target.name} [{Desc(a)}]");
                    }
            }
            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        public static string WireCrossbowAndCover()
        {
            log = new StringBuilder("Crossbow + Cover\n");
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(AC);
            Param(ac, "Cover", AnimatorControllerParameterType.Bool);
            Param(ac, "CoverSide", AnimatorControllerParameterType.Int);
            Param(ac, "RangedCharged", AnimatorControllerParameterType.Bool);
            var root = ac.layers.First(l => l.name == Layer).stateMachine;
            var empty = root.states.First(s => s.state.name == "Empty").state;
            AnimatorStateMachine SM(string n) => root.stateMachines.First(c => c.stateMachine.name == n).stateMachine;
            var xb = SM("Crossbow"); var rifle = SM("Rifle"); var shotgun = SM("Shotgun");

            // --- reference timings from the Rifle
            var rEquip = Find(rifle, "EquipRifle"); var rHolster = Find(rifle, "HolsterRifle"); var rIdle = Find(rifle, "Rifle Idle/Walk?Run No Aim");
            var refEmptyIn = empty.transitions.First(t => t.destinationStateMachine == rifle);
            var refEquipOut = rEquip.transitions.First(t => t.destinationState == rIdle);
            var refToHolster = rIdle.transitions.First(t => t.destinationState == rHolster);
            var refHolsterExit = rHolster.transitions.First(t => t.isExit);

            // --- Crossbow
            var equip = Find(xb, "Equip"); var unequip = Find(xb, "Unequip");
            var noAim = Find(xb, "Idle/Walk/Run No Aim"); var aimed = Starts(xb, "Aimed Move");
            var crouch = Starts(xb, "Crouch Aimed"); var crouchShot = Find(xb, "ShootCrouchingShotgun");
            var quick = Find(xb, "Quick Unaimed Ranged Attack"); var aimShot = Find(xb, "Aim Ranged Attack"); var charged = Find(xb, "Charged Ranged Attack");
            var reload = Find(xb, "Reload1");

            if (!empty.transitions.Any(t => t.destinationStateMachine == xb))
            {
                var t = empty.AddTransition(xb); CopyTiming(refEmptyIn, t);
                t.conditions = new[] { C("RangedDrawn", true), Eq("RangedWeaponType", CrossbowType) };
                log.AppendLine($"  + Empty -> Crossbow [{Desc(t)}]");
            }
            if (xb.defaultState != noAim) { xb.defaultState = noAim; log.AppendLine("  ~ Crossbow default state = Idle/Walk/Run No Aim"); }
            Entry(xb, equip, C("RangedEquip", true));
            Entry(xb, crouch, Eq("Stance", 7));

            Tr(equip, unequip, refToHolster, C("RangedDrawn", false));
            Tr(equip, unequip, refToHolster, Ne("RangedWeaponType", CrossbowType));
            Tr(equip, crouch, refEquipOut, Eq("Stance", 7));
            Tr(equip, aimed, refEquipOut, C("Aim", true));
            Tr(equip, noAim, refEquipOut);
            TrExit(unequip, refHolsterExit);

            foreach (var s in new[] { noAim, aimed, crouch, reload })
            {
                Tr(s, unequip, refToHolster, C("RangedDrawn", false));
                Tr(s, unequip, refToHolster, Ne("RangedWeaponType", CrossbowType));
            }
            // aim / no aim
            Fix(noAim, aimed, C("Aim", true));
            Fix(aimed, noAim, C("Aim", false));
            // shots
            Fix(noAim, quick, C("RangedFire", true), C("Aim", false));
            Fix(aimed, aimShot, C("RangedFire", true), C("RangedCharged", false));
            Fix(aimed, charged, C("RangedFire", true), C("RangedCharged", true));
            TrT(quick, noAim, 0.8f, 0.2f);
            foreach (var shot in new[] { aimShot, charged })
            {
                TrT(shot, aimed, 0.8f, 0.2f, C("Aim", true));
                TrT(shot, noAim, 0.8f, 0.2f);
            }
            // crouch (always aimed: no other crouch clips)
            Tr(noAim, crouch, null, Eq("Stance", 7));
            Tr(aimed, crouch, null, Eq("Stance", 7));
            Tr(crouch, aimed, null, Ne("Stance", 7), C("Aim", true));
            Tr(crouch, noAim, null, Ne("Stance", 7), C("Aim", false));
            Fix(crouch, crouchShot, C("RangedFire", true));
            // reload
            foreach (var s in new[] { noAim, aimed, crouch }) Tr(s, reload, null, C("RangedReload", true));
            TrT(reload, crouch, 0.9f, 0.2f, Eq("Stance", 7));
            TrT(reload, aimed, 0.9f, 0.2f, C("Aim", true));
            TrT(reload, noAim, 0.9f, 0.2f);

            WireCover(xb, xb, new[] { noAim, aimed }, new[] { crouch }, aimed, noAim, unequip, refToHolster, new[] { Ne("RangedWeaponType", CrossbowType) });

            // --- Shotgun and Rifle: copy the cover states from the Crossbow
            WireCover(shotgun, xb,
                new[] { Find(shotgun, "Aim Shotgun Movement"), Find(shotgun, "Rifle Idle/Walk?Run No Aim"), Find(shotgun, "Shotgun Idle") },
                new[] { Find(shotgun, "Shotgun Crouch Aim"), Find(shotgun, "Shotgun Crouch No Aim") },
                Find(shotgun, "Aim Shotgun Movement"), Find(shotgun, "Rifle Idle/Walk?Run No Aim"), Find(shotgun, "DisarmShotgun"),
                refToHolster, new[] { Ne("RangedWeaponType", 3) });
            WireCover(rifle, xb,
                new[] { Find(rifle, "Aim Rifle Movement"), Find(rifle, "Rifle Idle/Walk?Run No Aim"), Find(rifle, "Rifle_Idle_GunDown2Idle") },
                new[] { Find(rifle, "Rifle Crouch Aim"), Find(rifle, "Rifle Crouch No Aim") },
                Find(rifle, "Aim Rifle Movement"), Find(rifle, "Rifle Idle/Walk?Run No Aim"), rHolster,
                refToHolster, new[] { Ne("RangedWeaponType", 4), Ne("RangedWeaponType", 5) });

            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            AddClipEvents();
            return log.ToString();
        }

        // ------------------------------------------------------------------ cover

        static void WireCover(AnimatorStateMachine sm, AnimatorStateMachine template, AnimatorState[] stand, AnimatorState[] crouch,
            AnimatorState standAim, AnimatorState standNoAim, AnimatorState unequip, AnimatorStateTransition refToHolster, AnimatorCondition[] typeOff)
        {
            log.AppendLine($" {sm.name} cover");
            if (stand.Any(s => s == null) || crouch.Any(s => s == null) || unequip == null) { log.AppendLine("  ! missing states, skipped"); return; }
            var cs = new Dictionary<string, AnimatorState>();
            int i = 0;
            foreach (var n in CoverStates)
            {
                var s = Find(sm, n);
                if (s == null)
                {
                    var tpl = Find(template, n);
                    s = sm.AddState(n, new Vector3(1100 + (i % 2) * 260, 40 + (i / 2) * 60, 0));
                    s.motion = tpl.motion; s.speed = tpl.speed; s.mirror = tpl.mirror; s.iKOnFeet = tpl.iKOnFeet; s.writeDefaultValues = tpl.writeDefaultValues;
                    log.AppendLine($"  + state {n} ({(s.motion ? s.motion.name : "-")})");
                }
                cs[n] = s; i++;
            }
            // flow inside cover (exit times from Sean's Crossbow states)
            foreach (var n in CoverStates)
            {
                var tpl = Find(template, n);
                foreach (var t in tpl.transitions)
                {
                    if (t.conditions.Length > 0 || !t.hasExitTime || t.destinationState == null || !CoverStates.Contains(t.destinationState.name.Trim())) continue;
                    if (t.destinationState.name.Contains("Cover Idle") && n.Contains("Cover Idle")) continue;   // idle -> shot needs input (wired below)
                    TrT(cs[n], cs[t.destinationState.name.Trim()], t.exitTime, t.duration);
                }
            }
            // enter
            foreach (var s in stand) Fix(s, cs["Stand Enter Cover Idle"], C("Cover", true), Ne("Stance", 7));
            foreach (var s in crouch) Fix(s, cs["Crouch Enter Cover Idle"], C("Cover", true));
            // shoot from cover
            foreach (var p in new[] { "Stand", "Crouch" })
            {
                Fix(cs[p + " Cover Idle"], cs[p + " Cover Shoot Right"], C("RangedFire", true), Eq("CoverSide", 0));
                Fix(cs[p + " Cover Idle"], cs[p + " Cover Shoot Left"], C("RangedFire", true), Eq("CoverSide", 1));
                Tr(cs[p + " Cover Idle"], unequip, refToHolster, C("RangedDrawn", false));
                foreach (var c in typeOff) Tr(cs[p + " Cover Idle"], unequip, refToHolster, c);
            }
            // leave cover
            Fix(cs["Stand Cover Idle"], standAim, C("Cover", false), C("Aim", true));
            Fix(cs["Stand Cover Idle"], standNoAim, C("Cover", false), C("Aim", false));
            Fix(cs["Crouch Cover Idle"], cs["Crouch Cover to Idle Stand No cover"], C("Cover", false));
            TrT(cs["Crouch Cover to Idle Stand No cover"], standAim, 0.9f, 0.2f, C("Aim", true));
            TrT(cs["Crouch Cover to Idle Stand No cover"], standNoAim, 0.9f, 0.2f);
        }

        // ------------------------------------------------------------------ clip events

        static readonly (string file, string clip, int frame)[] EventClips =
        {
            ("GoOutOfCoverLeftCrouchingShotgun_RM", null, 18), ("GoOutOfCoverRightCrouchingShotgun_RM", null, 18),
            ("GoOutOfCoverLeftStandingShotgun_RM", null, 18), ("GoOutOfCoverRightStandingShotgun_RM", null, 18),
            ("ShootCrouchingShotgun", null, 1),
            ("RangeAttack1", "Crossbow@", 1), ("RangeAttack2", "Crossbow@", 1), ("RangeAttack2-Full-Body", "Crossbow@", 1),
        };

        public static string AddClipEventsOnly() { log = new StringBuilder(); AddClipEvents(); return log.ToString(); }

        static void AddClipEvents()
        {
            const string fn = "ReleaseProjectileFromAnimation";
            foreach (var e in EventClips)
            {
                string fileName = (e.clip ?? "Humanoid@") + e.file;
                var guid = AssetDatabase.FindAssets(e.file).Select(AssetDatabase.GUIDToAssetPath)
                    .FirstOrDefault(p => System.IO.Path.GetFileNameWithoutExtension(p).Equals(fileName, System.StringComparison.OrdinalIgnoreCase));
                if (guid == null) { log.AppendLine($"  ! clip file {fileName} not found"); continue; }
                var imp = AssetImporter.GetAtPath(guid) as ModelImporter;
                if (imp == null) continue;
                var clips = imp.clipAnimations;
                if (clips == null || clips.Length == 0) clips = imp.defaultClipAnimations;
                bool changed = false;
                for (int k = 0; k < clips.Length; k++)
                {
                    var src = AssetDatabase.LoadAllAssetsAtPath(guid).OfType<AnimationClip>().FirstOrDefault(c => c.name == clips[k].name);
                    float fps = src != null ? src.frameRate : 30f;
                    float len = (clips[k].lastFrame - clips[k].firstFrame) / fps;
                    if (len <= 0f) len = src != null ? src.length : 1f;
                    float norm = Mathf.Clamp01(e.frame / fps / len);
                    var evs = clips[k].events != null ? clips[k].events.ToList() : new List<AnimationEvent>();
                    if (evs.Any(x => x.functionName == fn)) continue;
                    evs.Add(new AnimationEvent { functionName = fn, time = norm });
                    clips[k].events = evs.ToArray();
                    changed = true;
                    log.AppendLine($"  + {clips[k].name}: {fn} at frame {e.frame}");
                }
                if (changed) { imp.clipAnimations = clips; imp.SaveAndReimport(); }
            }
        }

        // ------------------------------------------------------------------ helpers

        static void Param(AnimatorController ac, string n, AnimatorControllerParameterType t)
        {
            if (ac.parameters.Any(p => p.name == n)) return;
            ac.AddParameter(n, t);
            log.AppendLine($"  + parameter {n} ({t})");
        }

        static AnimatorState Find(AnimatorStateMachine sm, string n)
        {
            foreach (var s in sm.states) if (s.state.name.Trim() == n.Trim()) return s.state;
            foreach (var c in sm.stateMachines) { var r = Find(c.stateMachine, n); if (r != null) return r; }
            return null;
        }

        static AnimatorState Starts(AnimatorStateMachine sm, string n) => sm.states.Select(s => s.state).FirstOrDefault(s => s.name.Trim().StartsWith(n));

        static AnimatorCondition C(string p, bool on) => new AnimatorCondition { parameter = p, mode = on ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot };
        static AnimatorCondition Eq(string p, int v) => new AnimatorCondition { parameter = p, mode = AnimatorConditionMode.Equals, threshold = v };
        static AnimatorCondition Ne(string p, int v) => new AnimatorCondition { parameter = p, mode = AnimatorConditionMode.NotEqual, threshold = v };

        static bool Same(AnimatorCondition[] a, AnimatorCondition[] b) =>
            a.Length == b.Length && a.All(x => b.Any(y => y.parameter == x.parameter && y.mode == x.mode && Mathf.Approximately(y.threshold, x.threshold)));

        static string Desc(AnimatorTransitionBase t) => string.Join(", ", t.conditions.Select(c => c.parameter + " " + c.mode + (c.mode == AnimatorConditionMode.If || c.mode == AnimatorConditionMode.IfNot ? "" : " " + c.threshold)));

        static void CopyTiming(AnimatorStateTransition f, AnimatorStateTransition t)
        {
            if (f == null) { t.hasExitTime = false; t.duration = 0.2f; t.hasFixedDuration = true; return; }
            t.hasExitTime = f.hasExitTime; t.exitTime = f.exitTime; t.duration = f.duration; t.hasFixedDuration = f.hasFixedDuration;
            t.offset = f.offset; t.interruptionSource = f.interruptionSource; t.orderedInterruption = f.orderedInterruption;
        }

        static void Entry(AnimatorStateMachine sm, AnimatorState to, params AnimatorCondition[] c)
        {
            if (sm.entryTransitions.Any(t => t.destinationState == to && Same(t.conditions, c))) return;
            var t2 = sm.AddEntryTransition(to); t2.conditions = c;
            log.AppendLine($"  + {sm.name} Entry -> {to.name} [{Desc(t2)}]");
        }

        /// <summary>Condition transition (timing copied from ref, or no exit time / 0.2 s).</summary>
        static void Tr(AnimatorState from, AnimatorState to, AnimatorStateTransition timing, params AnimatorCondition[] c)
        {
            if (from == null || to == null || from == to) return;
            if (from.transitions.Any(t => t.destinationState == to && Same(t.conditions, c))) return;
            var t2 = from.AddTransition(to); CopyTiming(timing, t2); t2.conditions = c;
            log.AppendLine($"  + {from.name} -> {to.name} [{Desc(t2)}]{(t2.hasExitTime ? $" exit {t2.exitTime:0.##}" : "")}");
        }

        /// <summary>Exit-time transition.</summary>
        static void TrT(AnimatorState from, AnimatorState to, float exit, float dur, params AnimatorCondition[] c)
        {
            if (from == null || to == null) return;
            if (from.transitions.Any(t => t.destinationState == to && Same(t.conditions, c))) return;
            var t2 = from.AddTransition(to); t2.hasExitTime = true; t2.exitTime = exit; t2.duration = dur; t2.hasFixedDuration = true; t2.conditions = c;
            log.AppendLine($"  + {from.name} -> {to.name} [{Desc(t2)}] exit {exit:0.##}");
        }

        static void TrExit(AnimatorState from, AnimatorStateTransition timing)
        {
            if (from.transitions.Any(t => t.isExit)) return;
            var t2 = from.AddExitTransition(); CopyTiming(timing, t2);
            log.AppendLine($"  + {from.name} -> Exit (exit {t2.exitTime:0.##})");
        }

        /// <summary>Sean's transition from -> to (made with exit time only) becomes input driven: these conditions, no exit time.
        /// Made if missing.</summary>
        static void Fix(AnimatorState from, AnimatorState to, params AnimatorCondition[] c)
        {
            if (from == null || to == null) return;
            if (from.transitions.Any(t => t.destinationState == to && Same(t.conditions, c) && !t.hasExitTime)) return;
            var t2 = from.transitions.FirstOrDefault(t => t.destinationState == to && (t.conditions.Length == 0 || c.All(x => t.conditions.Any(y => y.parameter == x.parameter)) || t.conditions.All(y => c.Any(x => x.parameter == y.parameter))));
            bool made = t2 == null;
            if (made) { t2 = from.AddTransition(to); t2.duration = 0.2f; t2.hasFixedDuration = true; }
            t2.hasExitTime = false;
            t2.conditions = c;
            log.AppendLine($"  {(made ? "+" : "~")} {from.name} -> {to.name} [{Desc(t2)}] (no exit time)");
        }
    }
}
