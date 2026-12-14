// 2026-12-13 Claude: ported to ParadiZe (same script GUID). Tell logs instead of a HitFeel popup; XPRewards takes Transforms.
// Progression settings + action gates + kill XP (file ProgressionSettings.cs); stat progression + trait / stat gating (2026-10-28 Claude, Team Discussion job 4: "stat level-up points, and hook traits into
// dialogue and action gating"). Builds on CharacterStats (XP, Level, Points Per Level, SpendPoint, Check("...")).
//
//  ProgressionSettings (ScriptableObject, Assets/-Data/Resources/ProgressionSettings.asset - Full Survivor Setup makes it):
//    XP for kills (infected by stage, survivors), AI auto-spend, and the ACTION GATES list: action name -> condition (the same text
//    as CharacterStats.Check / the Ink check(): "Strength >= 3 | trait:Heavy", "!fear:Fear of Heights | Composure >= 4") (stats 1-10 since 2026-10-30) + the line
//    shown when it fails. No asset / no gate for an action = allowed (nothing is ever blocked by a missing setting).
//  ActionGate.Allowed(actor, "Climb Ladder", out why) - used by SurvivorInteract.TryPickUp ("Pick Up Heavy"), SurvivorMovement.EnterLadder
//    ("Climb Ladder") and Vehicle.GetIn ("Drive"). Any other script can ask for its own action name; add the gate in the asset.
//  XPRewards.OnKilled(victim, killer) - CharacterHealth.Die calls it; the killer's CharacterStats gets the XP (levels give points).
//  StatPointsPanel - on survivors (Full Survivor Setup adds it). Player only: Keyboard P or gamepad Start + Y opens it; D-pad / stick
//    up-down picks a stat, A spends a point, B closes. Shows "Level up" and opens by itself when points arrive (Open On Level Up).
//    AI survivors spend their points by themselves (CharacterStats.AutoSpend: leans to the stats their traits raise).
// Dialogue gating is InkDialogue (check / stat / has_trait / lean / nudge / give_xp) - see Assets/-Data/Dialogue/StrangerTest.ink.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ItsNotSoBad
{
    [CreateAssetMenu(fileName = "ProgressionSettings", menuName = "Honestly/Data/Progression Settings")]
    public class ProgressionSettings : ScriptableObject
    {
        [Serializable]
        public class Gate
        {
            [Tooltip("Action name the code asks for (\"Pick Up Heavy\", \"Climb Ladder\", \"Drive\"...).")]
            public string action = "";
            [Tooltip("CharacterStats.Check text: \"Strength >= 3\", \"trait:Heavy\", \"!fear:Fear of Heights | Composure >= 8\", \"Bold > 0.3\", \"level >= 2\". Empty = always.")]
            public string condition = "";
            [Tooltip("Shown above the survivor when the gate says no (empty = a default line).")]
            public string failMessage = "";
        }

        [Header("XP")]
        [Tooltip("XP for killing an infected, per its stage (1, 2, 3...); higher stages use the last value.")]
        public float[] xpPerInfectedKill = { 10f, 25f, 50f };
        [Tooltip("XP for killing a hostile survivor.")]
        [Min(0f)] public float xpPerSurvivorKill = 20f;
        [Tooltip("Kills by a squad member also give the player this share (0 = none).")]
        [Range(0f, 1f)] public float squadShareToPlayer = 0f;

        [Header("Points")]
        [Tooltip("AI survivors spend new points by themselves (leaning to the stats their traits raise).")]
        public bool autoSpendAI = true;

        [Header("World arrows (2026-10-28 b, embedded arrows)")]
        [Tooltip("Most arrows / bolts left in the world (walls, wood, shields, the ground, loose ones). Past it the oldest falls out (or sinks into the ground). Arrows in characters never count.")]
        [Min(0)] public int maxWorldArrows = 20;
        [Tooltip("A falling (over-the-cap) arrow is destroyed on its first ground contact, or after this long (s) if it never lands.")]
        [Min(0.5f)] public float arrowFallSafetySeconds = 5f;
        [Tooltip("An over-the-cap arrow stuck in the ground sinks in and fades over this long (s).")]
        [Min(0.1f)] public float arrowSinkSeconds = 2f;
        [Tooltip("On scene unload, at most this many of its world arrows are saved and put back next time (walls / props first, ground ones fill the rest).")]
        [Min(0)] public int persistArrowsMax = 5;
        [Tooltip("The share of a scene's world arrows that is saved (then capped by Persist Arrows Max).")]
        [Range(0f, 1f)] public float persistFraction = 0.3f;

        [Header("Action gates (stats / traits)")]
        public List<Gate> gates = new List<Gate>();

        private static ProgressionSettings cached; private static bool looked;
        /// <summary> The settings asset in a Resources folder, or null (then defaults: XP 10 / 20, no gates). </summary>
        public static ProgressionSettings Instance
        {
            get
            {
                if (cached == null && !looked) { looked = true; cached = Resources.Load<ProgressionSettings>("ProgressionSettings"); }
                return cached;
            }
        }

        public Gate Find(string action)
        {
            if (gates == null || string.IsNullOrEmpty(action)) return null;
            foreach (var g in gates) if (g != null && string.Equals(g.action, action, StringComparison.OrdinalIgnoreCase)) return g;
            return null;
        }

        /// <summary> Sensible starter gates (used by Full Survivor Setup when the list is empty). Average survivors pass all of them. </summary>
        public static List<Gate> DefaultGates() => new List<Gate>
        {
            new Gate { action = "Pick Up Heavy", condition = "Strength >= 3 | trait:Heavy", failMessage = "Too weak to lift that." },
            new Gate { action = "Climb Ladder", condition = "!fear:Fear of Heights | Composure >= 5 | Resolve >= 6", failMessage = "Freezes at the ladder." },
            new Gate { action = "Drive", condition = "Dexterity >= 2 | trait:Mechanic Mind", failMessage = "Doesn't know how to drive this." },
            new Gate { action = "Repair", condition = "!trait:Tech Illiterate | Book Smarts >= 6 | trait:Mechanic Mind", failMessage = "Can't make sense of it." },
            new Gate { action = "Craft", condition = "Dexterity >= 3 | trait:Crafty Hands", failMessage = "Fumbles it." },
            new Gate { action = "Lead Squad", condition = "Influence >= 4 | trait:Leader | trait:Leader Material", failMessage = "Nobody listens." },
        };
    }

    /// <summary> Stat / trait gates for actions (see ProgressionSettings). </summary>
    public static class ActionGate
    {
        /// <summary> True when the actor may do it: no settings, no gate for the action, no CharacterStats, or the condition passes. </summary>
        public static bool Allowed(Component actor, string action, out string why)
        {
            why = null;
            var set = ProgressionSettings.Instance;
            var g = set != null ? set.Find(action) : null;
            if (g == null || string.IsNullOrWhiteSpace(g.condition) || actor == null) return true;
            var st = CharacterParts.Get<CharacterStats>(actor);
            if (st == null) return true;
            if (st.Check(g.condition)) return true;
            why = string.IsNullOrEmpty(g.failMessage) ? "Can't do that (" + action + ")." : g.failMessage;
            return false;
        }

        public static bool Allowed(Component actor, string action) => Allowed(actor, action, out _);

        /// <summary> Says why (player only, so the AI does not spam). ParadiZe has no popup text yet: logs it. </summary>
        public static void Tell(Component actor, string why)
        {
            if (actor == null || string.IsNullOrEmpty(why)) return;
            var p = ParadiZe.CameraSystem.PlayerFocus.Player();
            if (p != null && CharacterParts.IsSameCharacter(p.transform, actor)) Debug.Log("[Gate] " + why);
        }
    }

    /// <summary> XP for kills (see ProgressionSettings). Not wired to ParadiZe deaths yet (2026-12-13): call it from a death hook. </summary>
    public static class XPRewards
    {
        /// <summary> The killer (or the character owning it) gets the XP. Null-safe. Infected = Xp Per Infected Kill[0] (no stages yet). </summary>
        public static void OnKilled(Transform victim, Transform killer)
        {
            if (victim == null || killer == null) return;
            var st = CharacterParts.Get<CharacterStats>(killer);
            if (st == null || CharacterParts.IsSameCharacter(victim, st)) return;
            var set = ProgressionSettings.Instance;
            float xp;
            if (victim.GetComponentInParent<InfectedBehavior>() != null)
            {
                var table = set != null && set.xpPerInfectedKill != null && set.xpPerInfectedKill.Length > 0 ? set.xpPerInfectedKill : new[] { 10f };
                xp = table[0];
            }
            else xp = set != null ? set.xpPerSurvivorKill : 20f;
            if (xp > 0f) st.AddXP(xp);
        }
    }
}
