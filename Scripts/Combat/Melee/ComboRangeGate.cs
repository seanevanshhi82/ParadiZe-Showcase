// ParadiZe Combo Range Gate (Claude 2026-11-19, Sean's idea). Put it on a character with a Malbers Combo Manager (Combat Feel
// Auto Attach adds it at runtime). Right before a queued follow-up swing plays (the combo's Activation Time), it checks the
// current target: still within this weapon's reach and roughly in front. If not, the combo ends there and the character
// recovers instead of swinging at air (e.g. the target backed off). Openers (first swing) are never checked.
// Needs the small CustomPatch in Malbers ComboManager.cs (ContinueCheck); without it this component does nothing.
using MalbersAnimations;
using MalbersAnimations.Controller;
using MalbersAnimations.Weapons;
using ParadiZe.Combat.Feel;
using UnityEngine;

namespace ParadiZe.Combat
{
    [DisallowMultipleComponent]
    [AddComponentMenu("ParadiZe/Combat/Combo Range Gate")]
    public class ComboRangeGate : MonoBehaviour
    {
        public ComboManager comboManager;
        [Tooltip("Where the target comes from (Fran's lock-on). Empty = found on this character.")]
        public DirectionalTargetSelector targetSelector;
        [Tooltip("No target selected = keep the combo going (free swinging into a crowd). Off = stop follow-ups without a target.")]
        public bool continueWithoutTarget = true;

        [Header("Reach (flat distance from this character to the target's edge)")]
        [Tooltip("Fists / kicks.")]
        [Min(0.2f)] public float unarmedReach = 1.3f;
        [Tooltip("With a melee weapon: this + the weapon's length (grip to tip).")]
        [Min(0f)] public float weaponBaseReach = 0.8f;
        [Tooltip("Extra slack so a target at the very edge still counts.")]
        [Min(0f)] public float margin = 0.35f;

        [Header("Facing")]
        [Tooltip("Target must be within this angle of where the character faces.")]
        [Range(10f, 180f)] public float maxAngle = 60f;

        public bool debugLog;

        /// <summary> Follow-ups stopped so far (tests / debug). </summary>
        public int Stopped { get; private set; }
        public string LastReason { get; private set; }
        MWeaponManager wm;

        void Awake()
        {
            if (comboManager == null) comboManager = GetComponent<ComboManager>();
            if (comboManager == null) comboManager = GetComponentInChildren<ComboManager>();
            if (targetSelector == null) targetSelector = GetComponentInChildren<DirectionalTargetSelector>();
            if (targetSelector == null) targetSelector = GetComponentInParent<DirectionalTargetSelector>();
            wm = GetComponentInChildren<MWeaponManager>();
        }

        void OnEnable() { if (comboManager != null) comboManager.ContinueCheck = Check; }
        void OnDisable() { if (comboManager != null && comboManager.ContinueCheck == (System.Func<ComboManager, ComboSequence, bool>)Check) comboManager.ContinueCheck = null; }

        /// <summary> Current reach for the weapon in hand. </summary>
        public float Reach()
        {
            var w = wm != null ? wm.Weapon : null;
            if (w is MMelee m)
            {
                var feel = m.GetComponent<MeleeFeel>();
                float len = feel != null && feel.trailTip != null ? Vector3.Distance(m.transform.position, feel.trailTip.position) : 0.8f;
                return weaponBaseReach + len;
            }
            return unarmedReach;
        }

        bool Check(ComboManager cm, ComboSequence seq)
        {
            var target = targetSelector != null ? targetSelector.CurrentTarget : null;
            if (target == null) { LastReason = "no target"; return Log(continueWithoutTarget, seq); }

            Vector3 to = target.position - transform.position; to.y = 0f;
            float radius = 0.3f;
            var col = target.GetComponentInParent<Collider>();
            if (col is CapsuleCollider cap) radius = cap.radius * Mathf.Max(cap.transform.lossyScale.x, cap.transform.lossyScale.z);
            float dist = Mathf.Max(0f, to.magnitude - radius);
            float reach = Reach() + margin;
            if (dist > reach) { LastReason = $"out of reach ({dist:0.00} > {reach:0.00} m)"; return Log(false, seq); }

            float ang = to.sqrMagnitude > 0.0001f ? Vector3.Angle(CombatFeel.Flat(transform.forward), to) : 0f;
            if (ang > maxAngle) { LastReason = $"not facing ({ang:0} > {maxAngle:0} deg)"; return Log(false, seq); }

            LastReason = "ok"; return true;
        }

        bool Log(bool ok, ComboSequence seq)
        {
            if (!ok) Stopped++;
            if (debugLog) Debug.Log($"[ComboRangeGate] {name} follow-up {seq.Ability}: {(ok ? "continue" : "STOP")} - {LastReason}", this);
            return ok;
        }
    }
}
